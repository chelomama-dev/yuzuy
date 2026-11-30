/// Spanish (`es_ES`) formatting of the values shown in the UI.
library;

import 'package:intl/intl.dart';

const _locale = 'es_ES';
const missing = '—';

String formatPercent(double? value) => value == null
    ? missing
    : '${NumberFormat('0.##', _locale).format(value)} %';

String formatMs(int? value) => value == null ? missing : '$value ms';

String formatSeconds(int seconds) {
  if (seconds >= 3600 && seconds % 3600 == 0) return '${seconds ~/ 3600} h';
  if (seconds >= 120 && seconds % 60 == 0) return '${seconds ~/ 60} min';
  if (seconds == 60) return '1 min';
  return '$seconds s';
}

String formatRelative(DateTime time, DateTime now) {
  final elapsed = now.difference(time);
  if (elapsed.inMinutes < 1) return 'hace un momento';
  if (elapsed.inHours < 1) return 'hace ${elapsed.inMinutes} min';
  if (elapsed.inDays < 1) return 'hace ${elapsed.inHours} h';
  return elapsed.inDays == 1 ? 'hace 1 día' : 'hace ${elapsed.inDays} días';
}

/// `14 ene 2027`, in the device time zone.
String formatDate(DateTime time) =>
    DateFormat('d MMM y', _locale).format(time.toLocal());

/// `14 ene, 18:05`, in the device time zone.
String formatDateTime(DateTime time) =>
    DateFormat('d MMM, HH:mm', _locale).format(time.toLocal());
