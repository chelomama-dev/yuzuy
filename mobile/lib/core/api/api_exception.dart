import 'package:yuzuy/l10n/app_localizations.dart';

/// A failed API call, with the RFC 9457 `ProblemDetails` data when present.
class ApiException implements Exception {
  const ApiException({this.statusCode, this.detail, this.errors = const {}});

  /// `null` when the server could not be reached.
  final int? statusCode;
  final String? detail;
  final Map<String, List<String>> errors;

  /// Text ready to show in the UI.
  String userMessage(AppLocalizations l10n) => switch (statusCode) {
    null => l10n.errorNoConnection,
    400 when _fieldNames(l10n).isNotEmpty => l10n.errorInvalidFields(
      _fieldNames(l10n).join(', '),
    ),
    400 => l10n.errorInvalidData,
    401 => l10n.errorSessionInvalid,
    403 => l10n.errorForbidden,
    404 => l10n.errorNotFound,
    // The API writes `detail` in the `Accept-Language` language for business
    // rule errors and free-plan rate limits.
    409 => detail ?? l10n.errorConflict,
    429 => detail ?? l10n.errorDailyLimit,
    _ => l10n.errorServer,
  };

  /// UI names of the rejected fields; the API's own messages are English.
  List<String> _fieldNames(AppLocalizations l10n) => {
    for (final key in errors.keys)
      ?_fieldName(l10n, key.split(RegExp(r'[.\[]')).first),
  }.toList();

  static String? _fieldName(AppLocalizations l10n, String field) =>
      switch (field) {
        'name' => l10n.fieldName,
        'url' => 'URL',
        'httpMethod' => l10n.fieldMethod,
        'intervalSeconds' => l10n.fieldInterval,
        'timeoutMs' => 'timeout',
        'headers' => l10n.fieldHeaders,
        'body' => l10n.fieldBody,
        'periodSeconds' => l10n.fieldPeriod,
        'graceSeconds' => l10n.fieldGrace,
        'projectId' => l10n.fieldProject,
        'assertions' => l10n.fieldAssertions,
        'email' => 'email',
        'timeZone' => l10n.fieldTimeZone,
        'language' => l10n.fieldLanguage,
        _ => null,
      };

  @override
  String toString() => 'ApiException($statusCode, $detail)';
}
