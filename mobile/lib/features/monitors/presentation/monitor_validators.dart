/// Form validation, mirroring the limits of `docs/api.md`.
library;

import 'package:yuzuy/features/monitors/data/monitor_models.dart';

const maxHeaders = 20;
const maxBodyLength = 65536;

final _headerToken = RegExp(r"^[!#$%&'*+\-.^_`|~0-9A-Za-z]+$");

String? validateMonitorName(String? value) {
  final name = (value ?? '').trim();
  if (name.isEmpty) return 'Escribe un nombre.';
  if (name.length > 120) return 'Máximo 120 caracteres.';
  return null;
}

String? validateMonitorUrl(String? value) {
  final url = (value ?? '').trim();
  if (url.isEmpty) return 'Escribe una URL.';
  if (url.length > 2048) return 'Máximo 2048 caracteres.';
  if (!RegExp('^https?://', caseSensitive: false).hasMatch(url)) {
    return 'La URL debe empezar por http:// o https://.';
  }
  final uri = Uri.tryParse(url);
  if (uri == null || uri.host.isEmpty || url.contains(' ')) {
    return 'La URL no es válida.';
  }
  return null;
}

String? validateHeaderName(String? value, Iterable<String> otherNames) {
  final name = (value ?? '').trim();
  if (name.isEmpty) return 'Falta el nombre.';
  if (!_headerToken.hasMatch(name)) return 'Nombre no válido.';
  final lower = name.toLowerCase();
  if (otherNames.any((other) => other.trim().toLowerCase() == lower)) {
    return 'Cabecera repetida.';
  }
  return null;
}

String? validateBody(String? value) => (value ?? '').length > maxBodyLength
    ? 'Máximo $maxBodyLength caracteres.'
    : null;

String? validateTarget(AssertionType type, String? value) {
  final target = (value ?? '').trim();
  if (type == AssertionType.jsonPath) {
    if (target.isEmpty) return 'Indica la expresión JSONPath.';
    if (!target.startsWith(r'$')) return r'Debe empezar por «$».';
  }
  if (type == AssertionType.header && target.isEmpty) {
    return 'Indica la cabecera.';
  }
  return null;
}

String? validateExpected(
  AssertionType type,
  AssertionOperator op,
  String? value,
) {
  final expected = (value ?? '').trim();
  if (op == AssertionOperator.exists) return null;
  if (expected.isEmpty) return 'Escribe el valor esperado.';

  if (type == AssertionType.statusCode) {
    final code = int.tryParse(expected);
    return code == null || code < 100 || code > 599
        ? 'Código entre 100 y 599.'
        : null;
  }
  if (type == AssertionType.maxLatencyMs || type == AssertionType.minSslDays) {
    final number = int.tryParse(expected);
    return number == null || number < 0 ? 'Escribe un número entero.' : null;
  }
  final comparesNumbers =
      op == AssertionOperator.lessThanOrEqual ||
      op == AssertionOperator.greaterThanOrEqual;
  if (comparesNumbers && num.tryParse(expected) == null) {
    return 'Escribe un número.';
  }
  return null;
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
