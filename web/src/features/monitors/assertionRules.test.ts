import {
  assertionDefaults,
  emptyAssertion,
  operatorsFor,
  saveErrorMessage,
  serverAssertionErrors,
  validateAssertion,
} from './assertionRules';

describe('assertion rules', () => {
  it('starts new rows empty and asks for a type before saving', () => {
    const row = emptyAssertion();

    expect(row.type).toBe('');
    expect(validateAssertion(row)).toEqual({ type: 'Elige un tipo de aserción.' });
  });

  it('resets the row to sensible defaults when the type changes', () => {
    expect(assertionDefaults('maxLatencyMs')).toMatchObject({
      operator: 'lessThanOrEqual',
      expectedValue: '1000',
      target: null,
    });
    expect(assertionDefaults('statusCode')).toMatchObject({ operator: 'equals', expectedValue: '200' });
    expect(validateAssertion(assertionDefaults('maxLatencyMs'))).toEqual({});
    expect(validateAssertion(assertionDefaults('minSslDays'))).toEqual({});
  });

  it('leaves rules without a sensible default empty, so they must be filled in', () => {
    expect(validateAssertion(assertionDefaults('jsonPath'))).toEqual({
      target: 'Escribe la expresión JSONPath.',
      expectedValue: 'Escribe el valor esperado.',
    });
    expect(validateAssertion(assertionDefaults('header'))).toEqual({
      target: 'Escribe el nombre de la cabecera.',
    });
    expect(validateAssertion(assertionDefaults('regex'))).toEqual({
      expectedValue: 'Escribe el valor esperado.',
    });
  });

  it('only offers the operators the API accepts for each type', () => {
    expect(operatorsFor('maxLatencyMs')).toEqual(['lessThanOrEqual']);
    expect(operatorsFor('regex')).toEqual(['matches', 'notEquals']);
    expect(operatorsFor('statusCode')).not.toContain('contains');
  });

  it('rejects a latency rule left with a text operator and value', () => {
    const errors = validateAssertion({
      type: 'maxLatencyMs',
      target: null,
      operator: 'equals',
      expectedValue: 'ok',
      severity: 'down',
    });

    expect(errors.operator).toBe('Esta condición no se aplica a este tipo.');
  });

  it('checks numbers and patterns', () => {
    const latency = { ...assertionDefaults('maxLatencyMs'), expectedValue: 'rápido' };
    const status = { ...assertionDefaults('statusCode'), expectedValue: '42' };
    const regex = { ...assertionDefaults('regex'), expectedValue: '([' };
    const path = { ...assertionDefaults('jsonPath'), target: 'status', expectedValue: 'ok' };

    expect(validateAssertion(latency).expectedValue).toBe('Escribe un número entero.');
    expect(validateAssertion(status).expectedValue).toBe('Escribe un código entre 100 y 599.');
    expect(validateAssertion(regex).expectedValue).toBe('La expresión regular no es válida.');
    expect(validateAssertion(path).target).toBe('La expresión JSONPath debe empezar por «$».');
  });

  it('maps API field errors to Spanish messages on the right row', () => {
    expect(
      serverAssertionErrors({
        'assertions[1].operator': ["The operator 'equals' does not apply to 'maxLatencyMs'."],
        'assertions[1].expectedValue': ['Expected value must be a whole number.'],
        name: ['Monitor name must be between 1 and 120 characters.'],
      }),
    ).toEqual({
      1: {
        operator: 'Esta condición no se aplica a este tipo.',
        expectedValue: 'El valor esperado no es válido.',
      },
    });
  });

  it('explains a failed save in Spanish, never with the API English title', () => {
    expect(saveErrorMessage(400, { 'assertions[0].target': ['x'], url: ['y'] })).toBe(
      'No se pudo guardar. Revisa: aserciones, URL.',
    );
    expect(saveErrorMessage(409, undefined, 'El equipo ha alcanzado el límite de 20 monitores.')).toBe(
      'El equipo ha alcanzado el límite de 20 monitores.',
    );
    expect(saveErrorMessage(500)).toBe('No se pudo guardar el monitor. Inténtalo de nuevo.');
  });
});
