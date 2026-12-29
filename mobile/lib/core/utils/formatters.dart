/// Formatting of the values shown in the UI, in the app language.
library;

import 'package:intl/intl.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

const missing = '—';

String formatPercent(AppLocalizations l10n, double? value) => value == null
    ? missing
    : '${NumberFormat('0.##', l10n.localeName).format(value)} %';

String formatMs(int? value) => value == null ? missing : '$value ms';

String formatSeconds(int seconds) {
  if (seconds >= 2 * 86400 && seconds % 86400 == 0) {
    return '${seconds ~/ 86400} d';
  }
  if (seconds >= 3600 && seconds % 3600 == 0) return '${seconds ~/ 3600} h';
  if (seconds >= 120 && seconds % 60 == 0) return '${seconds ~/ 60} min';
  if (seconds == 60) return '1 min';
  return '$seconds s';
}

String formatRelative(AppLocalizations l10n, DateTime time, DateTime now) {
  final elapsed = now.difference(time);
  if (elapsed.inMinutes < 1) return l10n.relativeJustNow;
  if (elapsed.inHours < 1) return l10n.relativeMinutes(elapsed.inMinutes);
  if (elapsed.inDays < 1) return l10n.relativeHours(elapsed.inHours);
  return l10n.relativeDays(elapsed.inDays);
}

/// `14 Jan 2027` / `14 ene 2027`, in the device time zone.
String formatDate(AppLocalizations l10n, DateTime time) =>
    DateFormat('d MMM y', l10n.localeName).format(time.toLocal());

/// `14 Jan, 18:05` / `14 ene, 18:05`, in the device time zone.
String formatDateTime(AppLocalizations l10n, DateTime time) =>
    DateFormat('d MMM, HH:mm', l10n.localeName).format(time.toLocal());
