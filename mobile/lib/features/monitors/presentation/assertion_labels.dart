import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

String assertionTypeLabel(AppLocalizations l10n, AssertionType type) =>
    switch (type) {
      AssertionType.statusCode => l10n.assertionStatusCode,
      AssertionType.jsonPath => l10n.assertionJsonPath,
      AssertionType.regex => l10n.assertionRegex,
      AssertionType.header => l10n.assertionHeader,
      AssertionType.maxLatencyMs => l10n.assertionMaxLatency,
      AssertionType.minSslDays => l10n.assertionMinSslDays,
    };

String operatorLabel(AppLocalizations l10n, AssertionOperator op) =>
    switch (op) {
      AssertionOperator.equals => l10n.opEquals,
      AssertionOperator.notEquals => l10n.opNotEquals,
      AssertionOperator.contains => l10n.opContains,
      AssertionOperator.matches => l10n.opMatches,
      AssertionOperator.lessThanOrEqual => l10n.opLessThanOrEqual,
      AssertionOperator.greaterThanOrEqual => l10n.opGreaterThanOrEqual,
      AssertionOperator.exists => l10n.opExists,
    };

String severityLabel(AppLocalizations l10n, AssertionSeverity severity) =>
    switch (severity) {
      AssertionSeverity.degraded => l10n.statusDegraded,
      AssertionSeverity.down => l10n.statusDown,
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
String describeAssertion(AppLocalizations l10n, Assertion assertion) {
  final value = assertion.expectedValue ?? '';
  String compare(String subject) => switch (assertion.op) {
    AssertionOperator.exists => l10n.describeExists(subject),
    final op => l10n.describeCompare(subject, operatorLabel(l10n, op), value),
  };

  return switch (assertion.type) {
    AssertionType.statusCode => l10n.describeStatusCode(
      operatorLabel(l10n, assertion.op),
      value,
    ),
    AssertionType.jsonPath => compare(assertion.target ?? ''),
    AssertionType.header => compare(
      l10n.describeHeaderSubject(assertion.target ?? ''),
    ),
    AssertionType.regex => l10n.describeRegex(value),
    AssertionType.maxLatencyMs => l10n.describeMaxLatency(value),
    AssertionType.minSslDays => l10n.describeMinSslDays(value),
  };
}
