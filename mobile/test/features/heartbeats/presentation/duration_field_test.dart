import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/features/heartbeats/presentation/duration_field.dart';

void main() {
  test('editing never changes a stored value', () {
    for (final (seconds, unit) in [
      (86400, DurationUnit.days),
      (129600, DurationUnit.hours),
      (5400, DurationUnit.minutes),
      (301, DurationUnit.minutes),
    ]) {
      final form = DurationForm(seconds);
      expect(form.unit, unit);
      expect(form.seconds, seconds);
      form.dispose();
    }
  });

  test('accepts a decimal comma and rejects what is not a number', () {
    final form = DurationForm(3600);
    form.amount.text = '1,5';
    expect(form.seconds, 5400);
    for (final text in ['', 'abc', 'NaN', 'Infinity']) {
      form.amount.text = text;
      expect(form.seconds, isNull);
    }
    form.dispose();
  });
}
