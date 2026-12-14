import type { AssertionInput, AssertionOperator, AssertionType } from '../../core/api/types';
import i18n from '../../i18n';

/** An assertion row in the form; `type` is empty until the user picks one. */
export interface AssertionDraft extends Omit<AssertionInput, 'type'> {
  type: AssertionType | '';
}

export type AssertionField = 'type' | 'target' | 'operator' | 'expectedValue';
export type AssertionErrors = Partial<Record<AssertionField, string>>;

/** In the order the form lists them; labels are `assertions.types.<type>`. */
export const ASSERTION_TYPES: AssertionType[] = [
  'statusCode',
  'jsonPath',
  'regex',
  'header',
  'maxLatencyMs',
  'minSslDays',
];

/** Labels are `assertions.operators.<operator>`. */
const ALL_OPERATORS: AssertionOperator[] = [
  'equals',
  'notEquals',
  'contains',
  'matches',
  'lessThanOrEqual',
  'greaterThanOrEqual',
  'exists',
];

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

/** Messages for what the API would reject, so the user sees them before saving. */
export function validateAssertion(a: AssertionDraft): AssertionErrors {
  const t = i18n.t;
  if (a.type === '') return { type: t('assertions.errors.pickType') };

  const errors: AssertionErrors = {};
  const target = (a.target ?? '').trim();
  if (a.type === 'jsonPath') {
    if (!target) errors.target = t('assertions.errors.enterJsonPath');
    else if (!target.startsWith('$')) errors.target = t('assertions.errors.jsonPathDollar');
  } else if (a.type === 'header') {
    if (!target) errors.target = t('assertions.errors.enterHeader');
    else if (!HEADER_NAME.test(target)) errors.target = t('assertions.errors.invalidHeader');
  }

  if (!operatorsFor(a.type).includes(a.operator)) {
    errors.operator = t('assertions.errors.operatorNotAllowed');
    return errors;
  }
  if (a.operator === 'exists') return errors;

  const value = (a.expectedValue ?? '').trim();
  if (!value) {
    errors.expectedValue = t('assertions.errors.enterExpected');
  } else if (value.length > 2048) {
    errors.expectedValue = t('assertions.errors.tooLong');
  } else if (a.type === 'regex' || a.operator === 'matches') {
    if (!isValidRegex(value)) errors.expectedValue = t('assertions.errors.invalidRegex');
  } else if (a.type === 'statusCode') {
    const code = Number(value);
    if (!/^\d+$/.test(value) || code < 100 || code > 599) {
      errors.expectedValue = t('assertions.errors.statusRange');
    }
  } else if (a.type === 'maxLatencyMs' || a.type === 'minSslDays') {
    if (!/^\d+$/.test(value)) errors.expectedValue = t('assertions.errors.wholeNumber');
  } else if (
    (a.operator === 'lessThanOrEqual' || a.operator === 'greaterThanOrEqual') &&
    !Number.isFinite(Number(value))
  ) {
    errors.expectedValue = t('assertions.errors.number');
  }
  return errors;
}

export function hasErrors(errors: AssertionErrors): boolean {
  return Object.keys(errors).length > 0;
}

const SERVER_FIELD_MESSAGES = {
  type: 'assertions.errors.invalidType',
  operator: 'assertions.errors.operatorNotAllowed',
  target: 'assertions.errors.invalidTarget',
  expectedValue: 'assertions.errors.invalidExpected',
} as const satisfies Record<AssertionField, string>;

/**
 * Maps the API's `ProblemDetails.errors` keys (`assertions[2].target`) to translated messages per row.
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
    result[index] = { ...result[index], [field]: i18n.t(SERVER_FIELD_MESSAGES[field]) };
  }
  return result;
}

/** The other fields the API may reject, for the summary above the save button. */
const FIELD_NAMES = {
  name: 'monitorForm.fieldNames.name',
  url: 'monitorForm.fieldNames.url',
  httpMethod: 'monitorForm.fieldNames.httpMethod',
  intervalSeconds: 'monitorForm.fieldNames.intervalSeconds',
  timeoutMs: 'monitorForm.fieldNames.timeoutMs',
  headers: 'monitorForm.fieldNames.headers',
  body: 'monitorForm.fieldNames.body',
  projectId: 'monitorForm.fieldNames.projectId',
  assertions: 'monitorForm.fieldNames.assertions',
} as const;

function fieldName(field: string): string | null {
  return field in FIELD_NAMES ? i18n.t(FIELD_NAMES[field as keyof typeof FIELD_NAMES]) : null;
}

/** One sentence for a failed save, in the UI language; never the API's English title. */
export function saveErrorMessage(status: number | undefined, errors?: Record<string, string[]>, detail?: string): string {
  if (status === 400) {
    const fields = [
      ...new Set(
        Object.keys(errors ?? {}).map((key) => fieldName(key.replace(/\[.*$/, '').split('.')[0])),
      ),
    ].filter(Boolean);
    return fields.length > 0
      ? i18n.t('monitorForm.saveErrors.checkFields', { fields: fields.join(', ') })
      : i18n.t('monitorForm.saveErrors.checkMonitor');
  }
  // 409 and 429 come with a `detail` in the request's Accept-Language by contract.
  if ((status === 409 || status === 429) && detail) return detail;
  if (status === undefined) return i18n.t('monitorForm.saveErrors.offline');
  return i18n.t('monitorForm.saveErrors.generic');
}
