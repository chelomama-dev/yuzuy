import 'package:yuzuy/features/monitors/data/monitor_models.dart';

String assertionTypeLabel(AssertionType type) => switch (type) {
  AssertionType.statusCode => 'Código de estado',
  AssertionType.jsonPath => 'Valor JSON (JSONPath)',
  AssertionType.regex => 'Expresión regular',
  AssertionType.header => 'Cabecera de respuesta',
  AssertionType.maxLatencyMs => 'Latencia máxima',
  AssertionType.minSslDays => 'Días de certificado SSL',
};

String operatorLabel(AssertionOperator op) => switch (op) {
  AssertionOperator.equals => 'es igual a',
  AssertionOperator.notEquals => 'es distinto de',
  AssertionOperator.contains => 'contiene',
  AssertionOperator.matches => 'coincide con (regex)',
  AssertionOperator.lessThanOrEqual => 'es menor o igual que',
  AssertionOperator.greaterThanOrEqual => 'es mayor o igual que',
  AssertionOperator.exists => 'existe',
};

String severityLabel(AssertionSeverity severity) => switch (severity) {
  AssertionSeverity.degraded => 'Degradado',
  AssertionSeverity.down => 'Caído',
};

/// Operators offered for each type. The first one is the default.
List<AssertionOperator> operatorsFor(AssertionType type) => switch (type) {
  AssertionType.statusCode => const [
    AssertionOperator.equals,
    AssertionOperator.notEquals,
  ],
  AssertionType.jsonPath => const [
    AssertionOperator.equals,
    AssertionOperator.notEquals,
    AssertionOperator.contains,
    AssertionOperator.matches,
    AssertionOperator.lessThanOrEqual,
    AssertionOperator.greaterThanOrEqual,
    AssertionOperator.exists,
  ],
  AssertionType.regex => const [AssertionOperator.matches],
  AssertionType.header => const [
    AssertionOperator.equals,
    AssertionOperator.notEquals,
    AssertionOperator.contains,
    AssertionOperator.matches,
    AssertionOperator.exists,
  ],
  AssertionType.maxLatencyMs => const [AssertionOperator.lessThanOrEqual],
  AssertionType.minSslDays => const [AssertionOperator.greaterThanOrEqual],
};

bool needsTarget(AssertionType type) =>
    type == AssertionType.jsonPath || type == AssertionType.header;

/// A sentence describing a saved assertion.
String describeAssertion(Assertion assertion) {
  final value = assertion.expectedValue ?? '';
  String compare(String subject) => switch (assertion.op) {
    AssertionOperator.exists => '$subject existe',
    final op => '$subject ${operatorLabel(op)} «$value»',
  };

  return switch (assertion.type) {
    AssertionType.statusCode =>
      'El código de estado ${operatorLabel(assertion.op)} $value',
    AssertionType.jsonPath => compare(assertion.target ?? ''),
    AssertionType.header => compare('La cabecera ${assertion.target ?? ''}'),
    AssertionType.regex => 'El cuerpo coincide con /$value/',
    AssertionType.maxLatencyMs => 'Latencia ≤ $value ms',
    AssertionType.minSslDays => 'Certificado válido ≥ $value días',
  };
}
