import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:yuzuy/core/utils/formatters.dart';

import '../../support/l10n.dart';

void main() {
  setUpAll(initializeDateFormatting);

  test('percentages use a decimal comma and drop useless zeros', () {
    expect(formatPercent(es, 99.9), '99,9 %');
    expect(formatPercent(es, 100), '100 %');
    expect(formatPercent(es, 99.98), '99,98 %');
    expect(formatPercent(es, null), '—');
  });

  test('milliseconds', () {
    expect(formatMs(142), '142 ms');
    expect(formatMs(null), '—');
  });

  test('relative time', () {
    final now = DateTime.utc(2026, 11, 30, 18);
    String ago(Duration d) => formatRelative(es, now.subtract(d), now);

    expect(ago(const Duration(seconds: 10)), 'hace un momento');
    expect(ago(const Duration(minutes: 5)), 'hace 5 min');
    expect(ago(const Duration(hours: 3)), 'hace 3 h');
    expect(ago(const Duration(days: 1)), 'hace 1 día');
    expect(ago(const Duration(days: 4)), 'hace 4 días');
  });

  test('intervals', () {
    expect(formatSeconds(30), '30 s');
    expect(formatSeconds(90), '90 s');
    expect(formatSeconds(300), '5 min');
    expect(formatSeconds(3600), '1 h');
    expect(formatSeconds(86400), '24 h');
  });

  test('dates are shown in Spanish and local time', () {
    final utc = DateTime.utc(2027, 1, 14, 12);

    expect(formatDate(es, utc), '14 ene 2027');
    expect(formatDateTime(es, utc), startsWith('14 ene, '));
  });

  test('English uses its own words, numbers and month names', () {
    final now = DateTime.utc(2026, 11, 30, 18);

    expect(formatPercent(en, 99.9), '99.9 %');
    expect(formatRelative(en, now, now), 'just now');
    expect(
      formatRelative(en, now.subtract(const Duration(days: 1)), now),
      '1 day ago',
    );
    expect(
      formatRelative(en, now.subtract(const Duration(days: 4)), now),
      '4 days ago',
    );
    expect(formatDate(en, DateTime.utc(2027, 1, 14, 12)), '14 Jan 2027');
  });
}
