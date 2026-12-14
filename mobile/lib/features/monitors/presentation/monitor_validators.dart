/// Form validation, mirroring the limits of `docs/api.md`.
library;

import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

const maxHeaders = 20;
const maxBodyLength = 65536;

final _headerToken = RegExp(r"^[!#$%&'*+\-.^_`|~0-9A-Za-z]+$");

String? validateMonitorName(AppLocalizations l10n, String? value) {
  final name = (value ?? '').trim();
  if (name.isEmpty) return l10n.nameRequired;
  if (name.length > 120) return l10n.maxChars(120);
  return null;
}

String? validateMonitorUrl(AppLocalizations l10n, String? value) {
  final url = (value ?? '').trim();
  if (url.isEmpty) return l10n.urlRequired;
  if (url.length > 2048) return l10n.maxChars(2048);
  if (!RegExp('^https?://', caseSensitive: false).hasMatch(url)) {
    return l10n.urlScheme;
  }
  final uri = Uri.tryParse(url);
  if (uri == null || uri.host.isEmpty || url.contains(' ')) {
    return l10n.urlInvalid;
  }
  return null;
}

String? validateHeaderName(
  AppLocalizations l10n,
  String? value,
  Iterable<String> otherNames,
) {
  final name = (value ?? '').trim();
  if (name.isEmpty) return l10n.headerNameRequired;
  if (!_headerToken.hasMatch(name)) return l10n.headerNameInvalid;
  final lower = name.toLowerCase();
  if (otherNames.any((other) => other.trim().toLowerCase() == lower)) {
    return l10n.headerDuplicate;
  }
  return null;
}

String? validateBody(AppLocalizations l10n, String? value) =>
    (value ?? '').length > maxBodyLength ? l10n.maxChars(maxBodyLength) : null;

String? validateTarget(
  AppLocalizations l10n,
  AssertionType type,
  String? value,
) {
  final target = (value ?? '').trim();
  if (type == AssertionType.jsonPath) {
    if (target.isEmpty) return l10n.jsonPathRequired;
    if (!target.startsWith(r'$')) return l10n.jsonPathStart;
  }
  if (type == AssertionType.header && target.isEmpty) {
    return l10n.headerRequired;
  }
  return null;
}

String? validateExpected(
  AppLocalizations l10n,
  AssertionType type,
  AssertionOperator op,
  String? value,
) {
  final expected = (value ?? '').trim();
  if (op == AssertionOperator.exists) return null;
  if (expected.isEmpty) return l10n.expectedRequired;

  if (type == AssertionType.statusCode) {
    final code = int.tryParse(expected);
    return code == null || code < 100 || code > 599
        ? l10n.statusCodeRange
        : null;
  }
  if (type == AssertionType.maxLatencyMs || type == AssertionType.minSslDays) {
    final number = int.tryParse(expected);
    return number == null || number < 0 ? l10n.integerRequired : null;
  }
  final comparesNumbers =
      op == AssertionOperator.lessThanOrEqual ||
      op == AssertionOperator.greaterThanOrEqual;
  if (comparesNumbers && num.tryParse(expected) == null) {
    return l10n.numberRequired;
  }
  return null;
}

String? _serverAssertionMessage(AppLocalizations l10n, String? field) =>
    switch (field) {
      'type' => l10n.serverAssertionType,
      'operator' => l10n.serverAssertionOperator,
      'target' => l10n.serverAssertionTarget,
      'expectedValue' => l10n.serverAssertionExpected,
      _ => null,
    };

/// Maps the API's field errors (`assertions[2].target`) to UI messages per
/// assertion index. The API writes English, so only the field is used.
Map<int, Map<String, String>> assertionServerErrors(
  AppLocalizations l10n,
  Map<String, List<String>> errors,
) {
  final pattern = RegExp(r'^assertions\[(\d+)\]\.(\w+)$');
  final result = <int, Map<String, String>>{};
  for (final key in errors.keys) {
    final match = pattern.firstMatch(key);
    final message = _serverAssertionMessage(l10n, match?.group(2));
    if (match == null || message == null) continue;
    (result[int.parse(match.group(1)!)] ??= {})[match.group(2)!] = message;
  }
  return result;
}

/// Headers whose value should not be readable over someone's shoulder.
bool isSensitiveHeader(String name) {
  final lower = name.toLowerCase();
  return lower.contains('authorization') ||
      lower.contains('cookie') ||
      lower.contains('key') ||
      lower.contains('token') ||
      lower.contains('secret') ||
      lower.contains('password');
}
