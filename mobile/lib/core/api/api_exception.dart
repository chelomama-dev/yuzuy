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
    400 when errors.isNotEmpty =>
      'Datos no válidos: ${errors.keys.join(', ')}.',
    400 => 'Datos no válidos.',
    401 => 'Tu sesión no es válida. Vuelve a iniciar sesión.',
    403 => 'No tienes permiso para hacer esto.',
    404 => 'No se ha encontrado. Puede que se haya eliminado.',
    // The contract guarantees a Spanish `detail` for business rule errors
    // and free-plan rate limits.
    409 => detail ?? 'La operación entra en conflicto con otra.',
    429 => detail ?? 'Has alcanzado el límite diario. Inténtalo mañana.',
    _ => 'El servidor ha fallado. Inténtalo de nuevo.',
  };

  @override
  String toString() => 'ApiException($statusCode, $detail)';
}
