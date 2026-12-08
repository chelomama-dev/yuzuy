import type { AssertionInput, AssertionOperator, AssertionType } from '../../core/api/types';

/** An assertion row in the form; `type` is empty until the user picks one. */
export interface AssertionDraft extends Omit<AssertionInput, 'type'> {
  type: AssertionType | '';
}

export type AssertionField = 'type' | 'target' | 'operator' | 'expectedValue';
export type AssertionErrors = Partial<Record<AssertionField, string>>;

export const ASSERTION_TYPES: Array<{ value: AssertionType; label: string }> = [
  { value: 'statusCode', label: 'Código HTTP' },
  { value: 'jsonPath', label: 'JSONPath' },
  { value: 'regex', label: 'Regex (body)' },
  { value: 'header', label: 'Cabecera respuesta' },
  { value: 'maxLatencyMs', label: 'Latencia máx. (ms)' },
  { value: 'minSslDays', label: 'Días SSL mín.' },
];

export const OPERATOR_LABELS: Record<AssertionOperator, string> = {
  equals: 'Igual a',
  notEquals: 'Distinto de',
  contains: 'Contiene',
  matches: 'Coincide regex',
  lessThanOrEqual: '<=',
  greaterThanOrEqual: '>=',
  exists: 'Existe',
};

const ALL_OPERATORS = Object.keys(OPERATOR_LABELS) as AssertionOperator[];

/** Operators the API accepts for each type (MonitorValidator.IsAllowed). The first one is the default. */
export function operatorsFor(type: AssertionType | ''): AssertionOperator[] {
  switch (type) {
    case 'jsonPath':
    case 'header':
      return ALL_OPERATORS;
    case 'regex':
      return ['matches', 'notEquals'];
    case 'statusCode':
      return ['equals', 'notEquals', 'lessThanOrEqual', 'greaterThanOrEqual', 'matches'];
    case 'maxLatencyMs':
      return ['lessThanOrEqual'];
    case 'minSslDays':
      return ['greaterThanOrEqual'];
    default:
      return [];
  }
}

export function needsTarget(type: AssertionType | ''): boolean {
  return type === 'jsonPath' || type === 'header';
}

export function emptyAssertion(): AssertionDraft {
  return { type: '', target: null, operator: 'equals', expectedValue: '', severity: 'down' };
}

/** A fresh row for [type]: sensible values for rules that have one, empty fields for those that don't. */
export function assertionDefaults(type: AssertionType): AssertionDraft {
  switch (type) {
    case 'statusCode':
      return { type, target: null, operator: 'equals', expectedValue: '200', severity: 'down' };
    case 'maxLatencyMs':
      return { type, target: null, operator: 'lessThanOrEqual', expectedValue: '1000', severity: 'degraded' };
    case 'minSslDays':
      return { type, target: null, operator: 'greaterThanOrEqual', expectedValue: '14', severity: 'degraded' };
    case 'jsonPath':
      return { type, target: '', operator: 'equals', expectedValue: '', severity: 'down' };
    case 'header':
      return { type, target: '', operator: 'exists', expectedValue: null, severity: 'down' };
    case 'regex':
      return { type, target: null, operator: 'matches', expectedValue: '', severity: 'down' };
  }
}

const HEADER_NAME = /^[!#$%&'*+\-.^_`|~0-9A-Za-z]+$/;

function isValidRegex(pattern: string): boolean {
  try {
    new RegExp(pattern);
    return true;
  } catch {
    return false;
  }
}

/** Spanish messages for what the API would reject, so the user sees them before saving. */
export function validateAssertion(a: AssertionDraft): AssertionErrors {
  if (a.type === '') return { type: 'Elige un tipo de aserción.' };

  const errors: AssertionErrors = {};
  const target = (a.target ?? '').trim();
  if (a.type === 'jsonPath') {
    if (!target) errors.target = 'Escribe la expresión JSONPath.';
    else if (!target.startsWith('$')) errors.target = 'La expresión JSONPath debe empezar por «$».';
  } else if (a.type === 'header') {
    if (!target) errors.target = 'Escribe el nombre de la cabecera.';
    else if (!HEADER_NAME.test(target)) errors.target = 'El nombre de la cabecera no es válido.';
  }

  if (!operatorsFor(a.type).includes(a.operator)) {
    errors.operator = 'Esta condición no se aplica a este tipo.';
    return errors;
  }
  if (a.operator === 'exists') return errors;

  const value = (a.expectedValue ?? '').trim();
  if (!value) {
    errors.expectedValue = 'Escribe el valor esperado.';
  } else if (value.length > 2048) {
    errors.expectedValue = 'Máximo 2048 caracteres.';
  } else if (a.type === 'regex' || a.operator === 'matches') {
    if (!isValidRegex(value)) errors.expectedValue = 'La expresión regular no es válida.';
  } else if (a.type === 'statusCode') {
    const code = Number(value);
    if (!/^\d+$/.test(value) || code < 100 || code > 599) {
      errors.expectedValue = 'Escribe un código entre 100 y 599.';
    }
  } else if (a.type === 'maxLatencyMs' || a.type === 'minSslDays') {
    if (!/^\d+$/.test(value)) errors.expectedValue = 'Escribe un número entero.';
  } else if (
    (a.operator === 'lessThanOrEqual' || a.operator === 'greaterThanOrEqual') &&
    !Number.isFinite(Number(value))
  ) {
    errors.expectedValue = 'Escribe un número.';
  }
  return errors;
}

export function hasErrors(errors: AssertionErrors): boolean {
  return Object.keys(errors).length > 0;
}

const SERVER_FIELD_MESSAGES: Record<AssertionField, string> = {
  type: 'Tipo de aserción no válido.',
  operator: 'Esta condición no se aplica a este tipo.',
  target: 'La expresión o el nombre de la cabecera no es válido.',
  expectedValue: 'El valor esperado no es válido.',
};

/**
 * Maps the API's `ProblemDetails.errors` keys (`assertions[2].target`) to Spanish messages per row.
 * The API writes its messages in English, so only the field is taken from it.
 */
export function serverAssertionErrors(
  errors: Record<string, string[]> | undefined,
): Record<number, AssertionErrors> {
  const result: Record<number, AssertionErrors> = {};
  for (const key of Object.keys(errors ?? {})) {
    const match = /^assertions\[(\d+)\](?:\.(\w+))?$/i.exec(key);
    if (!match) continue;
    const index = Number(match[1]);
    const field = (match[2] ?? 'type') as AssertionField;
    if (!(field in SERVER_FIELD_MESSAGES)) continue;
    result[index] = { ...result[index], [field]: SERVER_FIELD_MESSAGES[field] };
  }
  return result;
}

/** Spanish names of the other fields the API may reject, for the summary above the save button. */
const FIELD_NAMES: Record<string, string> = {
  name: 'nombre',
  url: 'URL',
  httpMethod: 'método',
  intervalSeconds: 'intervalo',
  timeoutMs: 'timeout',
  headers: 'cabeceras',
  body: 'cuerpo',
  projectId: 'proyecto',
  assertions: 'aserciones',
};

/** One Spanish sentence for a failed save; never the API's English title. */
export function saveErrorMessage(status: number | undefined, errors?: Record<string, string[]>, detail?: string): string {
  if (status === 400) {
    const fields = [
      ...new Set(
        Object.keys(errors ?? {}).map((key) => FIELD_NAMES[key.replace(/\[.*$/, '').split('.')[0]] ?? null),
      ),
    ].filter(Boolean);
    return fields.length > 0
      ? `No se pudo guardar. Revisa: ${fields.join(', ')}.`
      : 'No se pudo guardar. Revisa los datos del monitor.';
  }
  // 409 and 429 come with a Spanish `detail` by contract.
  if ((status === 409 || status === 429) && detail) return detail;
  if (status === undefined) return 'No se puede conectar con el servidor.';
  return 'No se pudo guardar el monitor. Inténtalo de nuevo.';
}
