import 'package:dio/dio.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:yuzuy/core/auth/authenticator.dart';

/// Email + password sign-in for the store-review account, which cannot
/// receive the Entra email code (ADR 0005, `POST /api/auth/reviewer`).
abstract interface class ReviewerSignIn {
  Future<void> signInAsReviewer(String email, String password);
}

/// Uses the reviewer token while one is stored and otherwise delegates every
/// call to [primary] (Entra, or the development headers).
class ReviewerAwareAuthenticator implements Authenticator, ReviewerSignIn {
  ReviewerAwareAuthenticator({
    required this.primary,
    required this.dio,
    FlutterSecureStorage? storage,
    DateTime Function()? clock,
  }) : _storage = storage ?? const FlutterSecureStorage(),
       _clock = clock ?? DateTime.now;

  static const _tokenKey = 'yuzuy.reviewer.access_token';
  static const _expiresAtKey = 'yuzuy.reviewer.expires_at';

  /// Used whenever there is no reviewer session.
  final Authenticator primary;

  /// Bare client for the sign-in call; it must not add auth headers.
  final Dio dio;
  final FlutterSecureStorage _storage;
  final DateTime Function() _clock;

  @override
  Future<bool> isSignedIn() async =>
      await _reviewerToken() != null || await primary.isSignedIn();

  @override
  Future<void> signIn() => primary.signIn();

  @override
  Future<void> signInAsReviewer(String email, String password) async {
    final Response<Object?> response;
    try {
      response = await dio.post<Object?>(
        '/api/auth/reviewer',
        data: {'email': email.trim(), 'password': password},
      );
    } on DioException catch (e) {
      throw AuthException(switch (e.response?.statusCode) {
        null => 'No se puede conectar con el servidor.',
        401 => 'Correo o contraseña incorrectos.',
        404 => 'El acceso para revisores no está activo.',
        429 => 'Demasiados intentos. Espera un minuto y vuelve a probar.',
        _ => 'No se pudo iniciar sesión. Inténtalo de nuevo.',
      });
    }

    final data = response.data;
    final token = data is Map ? data['accessToken'] : null;
    final expiresAt = data is Map
        ? DateTime.tryParse('${data['expiresAt']}')
        : null;
    if (token is! String || token.isEmpty || expiresAt == null) {
      throw const AuthException(
        'El servidor devolvió una respuesta no válida.',
      );
    }

    await _storage.write(key: _tokenKey, value: token);
    await _storage.write(
      key: _expiresAtKey,
      value: expiresAt.toUtc().toIso8601String(),
    );
  }

  @override
  Future<void> signOut() async {
    if (await _storage.read(key: _tokenKey) != null) {
      // A reviewer session never touched Entra, so there is no browser
      // session to end.
      await _clear();
      return;
    }
    await primary.signOut();
  }

  @override
  Future<Map<String, String>> authHeaders() async {
    final token = await _reviewerToken();
    if (token != null) return {'Authorization': 'Bearer $token'};
    return primary.authHeaders();
  }

  /// The stored reviewer token, or `null` if there is none or it expired.
  Future<String?> _reviewerToken() async {
    final token = await _storage.read(key: _tokenKey);
    if (token == null || token.isEmpty) return null;

    final expiresAt = DateTime.tryParse(
      await _storage.read(key: _expiresAtKey) ?? '',
    );
    if (expiresAt == null || !_clock().toUtc().isBefore(expiresAt)) {
      // No refresh token: the reviewer signs in again.
      await _clear();
      return null;
    }
    return token;
  }

  Future<void> _clear() async {
    await _storage.delete(key: _tokenKey);
    await _storage.delete(key: _expiresAtKey);
  }
}
