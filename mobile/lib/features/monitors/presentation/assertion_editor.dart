import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/assertion_labels.dart';
import 'package:yuzuy/features/monitors/presentation/monitor_validators.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// The editable state of one assertion in the form.
class AssertionForm {
  AssertionForm(
    this.type, {
    this.assertionId,
    String? target,
    AssertionOperator? op,
    String? expectedValue,
    AssertionSeverity? severity,
  }) : op = op ?? operatorsFor(type).first,
       severity =
           severity ??
           (type == AssertionType.maxLatencyMs ||
                   type == AssertionType.minSslDays
               ? AssertionSeverity.degraded
               : AssertionSeverity.down),
       target = TextEditingController(text: target),
       expected = TextEditingController(text: expectedValue);

  factory AssertionForm.from(Assertion assertion) => AssertionForm(
    assertion.type,
    assertionId: assertion.assertionId,
    target: assertion.target,
    op: assertion.op,
    expectedValue: assertion.expectedValue,
    severity: assertion.severity,
  );

  /// A sensible starting rule for [type].
  factory AssertionForm.suggested(AssertionType type) => AssertionForm(
    type,
    expectedValue: switch (type) {
      AssertionType.statusCode => '200',
      AssertionType.maxLatencyMs => '1000',
      AssertionType.minSslDays => '14',
      _ => null,
    },
  );

  final AssertionType type;
  final String? assertionId;
  final TextEditingController target;
  final TextEditingController expected;
  AssertionOperator op;
  AssertionSeverity severity;

  /// Spanish messages for the fields the API rejected, keyed like
  /// `target`; each one clears as soon as the user edits that field.
  final serverErrors = <String, String>{};

  Assertion toAssertion() => Assertion(
    assertionId: assertionId,
    type: type,
    target: needsTarget(type) ? target.text.trim() : null,
    op: op,
    expectedValue: op == AssertionOperator.exists ? null : expected.text.trim(),
    severity: severity,
  );

  void dispose() {
    target.dispose();
    expected.dispose();
  }
}

class AssertionEditor extends StatelessWidget {
  const AssertionEditor({
    required this.index,
    required this.assertion,
    required this.onChanged,
    required this.onRemove,
    super.key,
  });

  final int index;
  final AssertionForm assertion;

  /// Called after the editor mutates [assertion].
  final VoidCallback onChanged;
  final VoidCallback onRemove;

  void _clearServerError(String field) {
    if (assertion.serverErrors.remove(field) != null) onChanged();
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final l10n = context.l10n;
    final operators = operatorsFor(assertion.type);
    final mono = AppTheme.mono(theme.textTheme.bodyLarge);
    final isNumber =
        assertion.type == AssertionType.statusCode ||
        assertion.type == AssertionType.maxLatencyMs ||
        assertion.type == AssertionType.minSslDays;

    return Card(
      key: Key('assertion-$index'),
      child: Padding(
        padding: const EdgeInsets.fromLTRB(12, 4, 12, 12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          spacing: 12,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    assertionTypeLabel(l10n, assertion.type),
                    style: theme.textTheme.titleSmall,
                  ),
                ),
                IconButton(
                  tooltip: l10n.removeAssertion,
                  onPressed: onRemove,
                  icon: const Icon(Icons.close),
                ),
              ],
            ),
            if (needsTarget(assertion.type))
              TextFormField(
                key: Key('assertion-target-$index'),
                controller: assertion.target,
                autocorrect: false,
                style: mono,
                decoration: InputDecoration(
                  labelText: assertion.type == AssertionType.jsonPath
                      ? l10n.jsonPathExpression
                      : l10n.headerName,
                  hintText: assertion.type == AssertionType.jsonPath
                      ? r'$.status'
                      : 'Content-Type',
                ),
                forceErrorText: assertion.serverErrors['target'],
                onChanged: (_) => _clearServerError('target'),
                validator: (value) =>
                    validateTarget(l10n, assertion.type, value),
              ),
            if (operators.length > 1)
              DropdownButtonFormField<AssertionOperator>(
                initialValue: assertion.op,
                isExpanded: true,
                decoration: InputDecoration(
                  labelText: l10n.condition,
                  errorText: assertion.serverErrors['operator'],
                ),
                items: [
                  for (final op in operators)
                    DropdownMenuItem(
                      value: op,
                      child: Text(operatorLabel(l10n, op)),
                    ),
                ],
                onChanged: (op) {
                  assertion.op = op!;
                  assertion.serverErrors.remove('operator');
                  onChanged();
                },
              ),
            if (assertion.op != AssertionOperator.exists)
              TextFormField(
                key: Key('assertion-value-$index'),
                controller: assertion.expected,
                autocorrect: false,
                style: mono,
                keyboardType: isNumber ? TextInputType.number : null,
                decoration: InputDecoration(
                  labelText: switch (assertion.type) {
                    AssertionType.maxLatencyMs => l10n.maxLatencyMsLabel,
                    AssertionType.minSslDays => l10n.minDaysLabel,
                    AssertionType.regex => l10n.regexPatternLabel,
                    _ => l10n.expectedValueLabel,
                  },
                ),
                forceErrorText: assertion.serverErrors['expectedValue'],
                onChanged: (_) => _clearServerError('expectedValue'),
                validator: (value) =>
                    validateExpected(l10n, assertion.type, assertion.op, value),
              ),
            Wrap(
              spacing: 12,
              runSpacing: 4,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                Text(l10n.ifItFails, style: theme.textTheme.labelLarge),
                SegmentedButton<AssertionSeverity>(
                  showSelectedIcon: false,
                  segments: [
                    for (final severity in AssertionSeverity.values)
                      ButtonSegment(
                        value: severity,
                        label: Text(severityLabel(l10n, severity)),
                      ),
                  ],
                  selected: {assertion.severity},
                  onSelectionChanged: (selection) {
                    assertion.severity = selection.single;
                    onChanged();
                  },
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}
