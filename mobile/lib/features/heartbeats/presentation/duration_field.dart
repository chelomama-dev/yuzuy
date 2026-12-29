import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/l10n/l10n.dart';

enum DurationUnit {
  minutes(60),
  hours(3600),
  days(86400);

  const DurationUnit(this.seconds);

  final int seconds;
}

/// State of a duration typed as an amount and a unit.
class DurationForm {
  factory DurationForm(int seconds) {
    // The largest unit that divides it exactly, so editing never changes a
    // stored value.
    final unit = DurationUnit.values.reversed.firstWhere(
      (unit) => seconds % unit.seconds == 0,
      orElse: () => DurationUnit.minutes,
    );
    final amount = seconds / unit.seconds;
    return DurationForm._(
      TextEditingController(
        text: amount == amount.roundToDouble()
            ? '${amount.round()}'
            : '$amount',
      ),
      unit,
    );
  }

  DurationForm._(this.amount, this.unit);

  final TextEditingController amount;
  DurationUnit unit;

  /// `null` while the amount is not a number.
  int? get seconds {
    final value = double.tryParse(amount.text.trim().replaceAll(',', '.'));
    if (value == null || !value.isFinite) return null;
    return (value * unit.seconds).round();
  }

  void dispose() => amount.dispose();
}

class DurationField extends StatelessWidget {
  const DurationField({
    required this.label,
    required this.hint,
    required this.form,
    required this.limits,
    required this.onChanged,
    super.key,
  });

  final String label;
  final String hint;
  final DurationForm form;
  final ({int min, int max}) limits;

  /// Called when the unit changes; the amount notifies the enclosing `Form`.
  final VoidCallback onChanged;

  @override
  Widget build(BuildContext context) {
    final l10n = context.l10n;
    final theme = Theme.of(context);
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          spacing: 8,
          children: [
            Expanded(
              child: TextFormField(
                controller: form.amount,
                keyboardType: const TextInputType.numberWithOptions(
                  decimal: true,
                ),
                decoration: InputDecoration(labelText: label, errorMaxLines: 3),
                validator: (_) {
                  final seconds = form.seconds;
                  if (seconds != null &&
                      seconds >= limits.min &&
                      seconds <= limits.max) {
                    return null;
                  }
                  return l10n.durationRange(
                    formatSeconds(limits.min),
                    formatSeconds(limits.max),
                  );
                },
              ),
            ),
            Expanded(
              child: DropdownButtonFormField<DurationUnit>(
                initialValue: form.unit,
                isExpanded: true,
                decoration: InputDecoration(labelText: l10n.unit),
                items: [
                  for (final unit in DurationUnit.values)
                    DropdownMenuItem(
                      value: unit,
                      child: Text(switch (unit) {
                        DurationUnit.minutes => l10n.unitMinutes,
                        DurationUnit.hours => l10n.unitHours,
                        DurationUnit.days => l10n.unitDays,
                      }),
                    ),
                ],
                onChanged: (unit) {
                  form.unit = unit!;
                  onChanged();
                },
              ),
            ),
          ],
        ),
        const SizedBox(height: 4),
        Text(
          hint,
          style: theme.textTheme.bodySmall?.copyWith(
            color: theme.colorScheme.onSurfaceVariant,
          ),
        ),
      ],
    );
  }
}
