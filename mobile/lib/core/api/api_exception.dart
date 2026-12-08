/// A failed API call, with the RFC 9457 `ProblemDetails` data when present.
class ApiException implements Exception {
  const ApiException({this.statusCode, this.detail, this.errors = const {}});

  /// `null` when the server could not be reached.
  final int? statusCode;
  final String? detail;
  final Map<String, List<String>> errors;

  /// Spanish text ready to show in the UI.
  String get userMessage => switch (statusCode) {
    null => 'No se puede conectar con el servidor.',
    400 when _fieldNames.isNotEmpty =>
      'Datos no válidos. Revisa: ${_fieldNames.join(', ')}.',
    400 => 'Datos no válidos. Revisa los campos marcados.',
    401 => 'Tu sesión no es válida. Vuelve a iniciar sesión.',
    403 => 'No tienes permiso para hacer esto.',
    404 => 'No se ha encontrado. Puede que se haya eliminado.',
    // The contract guarantees a Spanish `detail` for business rule errors
    // and free-plan rate limits.
    409 => detail ?? 'La operación entra en conflicto con otra.',
    429 => detail ?? 'Has alcanzado el límite diario. Inténtalo mañana.',
    _ => 'El servidor ha fallado. Inténtalo de nuevo.',
  };

  /// Spanish names of the rejected fields; the API's own messages are English.
  List<String> get _fieldNames => {
    for (final key in errors.keys)
      ?_spanishFieldNames[key.split(RegExp(r'[.\[]')).first],
  }.toList();

  static const _spanishFieldNames = {
    'name': 'nombre',
    'url': 'URL',
    'httpMethod': 'método',
    'intervalSeconds': 'intervalo',
    'timeoutMs': 'timeout',
    'headers': 'cabeceras',
    'body': 'cuerpo',
    'projectId': 'proyecto',
    'assertions': 'aserciones',
    'email': 'email',
    'timeZone': 'zona horaria',
  };

  @override
  String toString() => 'ApiException($statusCode, $detail)';
}
