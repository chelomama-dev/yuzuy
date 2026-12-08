import 'package:flutter/services.dart';
import 'package:flutter_appauth/flutter_appauth.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';

/// Microsoft Entra External ID (CIAM) authenticator using OIDC + PKCE in the
/// system browser (`flutter_appauth`) and encrypted token storage.
class EntraAuthenticator implements Authenticator {
  EntraAuthenticator({
    required this.config,
    FlutterAppAuth? appAuth,
    FlutterSecureStorage? storage,
    DateTime Function()? clock,
  }) : _appAuth = appAuth ?? const FlutterAppAuth(),
       _storage = storage ?? const FlutterSecureStorage(),
       _clock = clock ?? DateTime.now;

  static const _accessTokenKey = 'yuzuy.auth.access_token';
  static const _refreshTokenKey = 'yuzuy.auth.refresh_token';
  static const _idTokenKey = 'yuzuy.auth.id_token';
  static const _expiresAtKey = 'yuzuy.auth.expires_at';
  static const _refreshMargin = Duration(minutes: 2);

  final AppConfig config;
  final FlutterAppAuth _appAuth;
  final FlutterSecureStorage _storage;
  final DateTime Function() _clock;

  List<String> get _scopes => [
    'openid',
    'profile',
    'email',
    'offline_access',
    config.entraApiScope.trim(),
  ];

  @override
  Future<bool> isSignedIn() async {
    final accessToken = await _storage.read(key: _accessTokenKey);
    final refreshToken = await _storage.read(key: _refreshTokenKey);
    return (accessToken != null && accessToken.isNotEmpty) ||
        (refreshToken != null && refreshToken.isNotEmpty);
  }

  @override
  Future<void> signIn() async {
    try {
      final result = await _appAuth.authorizeAndExchangeCode(
        AuthorizationTokenRequest(
          config.entraClientId.trim(),
          config.entraRedirectUri.trim(),
          discoveryUrl: config.entraDiscoveryUrl,
          scopes: _scopes,
        ),
      );
      await _persistTokens(
        accessToken: result.accessToken,
        refreshToken: result.refreshToken,
        idToken: result.idToken,
        expiration: result.accessTokenExpirationDateTime,
      );
    } on FlutterAppAuthUserCancelledException {
      throw const AuthCancelledException();
    } on FlutterAppAuthPlatformException catch (e) {
      throw AuthException(e.message ?? 'No se pudo iniciar sesión.');
    } on PlatformException catch (e) {
      throw AuthException(e.message ?? 'No se pudo iniciar sesión.');
    }
  }

  @override
  Future<void> signOut() async {
    final idToken = await _storage.read(key: _idTokenKey);
    await _clearTokens();
    if (idToken == null || idToken.isEmpty) return;

    try {
      await _appAuth.endSession(
        EndSessionRequest(
          idTokenHint: idToken,
          postLogoutRedirectUrl: config.entraRedirectUri.trim(),
          discoveryUrl: config.entraDiscoveryUrl,
        ),
      );
    } on Object {
      // Local tokens are already cleared; ignore browser dismissal on logout.
    }
  }

  @override
  Future<void> clearSession() => _clearTokens();

  @override
  Future<Map<String, String>> authHeaders() async {
    final token = await _validAccessToken();
    return {'Authorization': 'Bearer $token'};
  }

  @override
  Future<void> forceRefresh() async {
    await _refresh();
  }

  Future<String> _validAccessToken() async {
    final accessToken = await _storage.read(key: _accessTokenKey);
    final expiresRaw = await _storage.read(key: _expiresAtKey);
    final expiresAt = expiresRaw == null ? null : DateTime.tryParse(expiresRaw);

    final isFresh =
        accessToken != null &&
        accessToken.isNotEmpty &&
        (expiresAt == null ||
            _clock().toUtc().isBefore(expiresAt.subtract(_refreshMargin)));
    if (isFresh) return accessToken;
    return _refresh();
  }

  /// Requests that need a new token at the same time share one refresh.
  Future<String> _refresh() =>
      _refreshing ??= _refreshOnce().whenComplete(() => _refreshing = null);

  Future<String>? _refreshing;

  Future<String> _refreshOnce() async {
    final refreshToken = await _storage.read(key: _refreshTokenKey);
    if (refreshToken == null || refreshToken.isEmpty) {
      await _clearTokens();
      throw const SessionExpiredException();
    }

    final TokenResponse result;
    try {
      result = await _appAuth.token(
        TokenRequest(
          config.entraClientId.trim(),
          config.entraRedirectUri.trim(),
          discoveryUrl: config.entraDiscoveryUrl,
          refreshToken: refreshToken,
          scopes: _scopes,
        ),
      );
    } on FlutterAppAuthPlatformException catch (e) {
      if (_sessionRejected.contains(e.platformErrorDetails.error)) {
        await _clearTokens();
        throw const SessionExpiredException();
      }
      throw const AuthException(_transientRefreshMessage);
    } on Object {
      // Typically no network yet (the app just came back to the foreground):
      // keep the tokens so the next attempt can renew them.
      throw const AuthException(_transientRefreshMessage);
    }

    final accessToken = result.accessToken;
    if (accessToken == null || accessToken.isEmpty) {
      throw const AuthException(_transientRefreshMessage);
    }
    await _persistTokens(
      accessToken: accessToken,
      refreshToken: result.refreshToken ?? refreshToken,
      idToken: result.idToken,
      expiration: result.accessTokenExpirationDateTime,
    );
    return accessToken;
  }

  /// OAuth errors meaning the refresh token will never work again.
  static const _sessionRejected = {
    FlutterAppAuthOAuthError.invalidGrant,
    'interaction_required',
    'login_required',
    'consent_required',
  };

  static const _transientRefreshMessage =
      'No se pudo renovar la sesión. Revisa tu conexión e inténtalo de nuevo.';

  Future<void> _persistTokens({
    required String? accessToken,
    required String? refreshToken,
    required String? idToken,
    required DateTime? expiration,
  }) async {
    if (accessToken == null || accessToken.isEmpty) {
      throw const AuthException('Entra no devolvió un token de acceso válido.');
    }
    await _storage.write(key: _accessTokenKey, value: accessToken);
    if (refreshToken != null && refreshToken.isNotEmpty) {
      await _storage.write(key: _refreshTokenKey, value: refreshToken);
    }
    if (idToken != null && idToken.isNotEmpty) {
      await _storage.write(key: _idTokenKey, value: idToken);
    }
    if (expiration != null) {
      await _storage.write(
        key: _expiresAtKey,
        value: expiration.toUtc().toIso8601String(),
      );
    }
  }

  Future<void> _clearTokens() async {
    await _storage.delete(key: _accessTokenKey);
    await _storage.delete(key: _refreshTokenKey);
    await _storage.delete(key: _idTokenKey);
    await _storage.delete(key: _expiresAtKey);
  }
}
