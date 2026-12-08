import 'dart:async';

import 'package:flutter/services.dart';
import 'package:flutter_appauth/flutter_appauth.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/auth/entra_authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';

const _config = AppConfig(
  apiBaseUrl: 'http://api.test',
  demoMode: false,
  entraTenantSubdomain: 'yuzuy',
  entraTenantId: 'tenant',
  entraClientId: 'client',
  entraApiScope: 'api://yuzuy/access',
);

final _now = DateTime.utc(2026, 12, 8, 12);

/// Answers refresh requests with whatever [next] returns.
class _FakeAppAuth extends FlutterAppAuth {
  _FakeAppAuth(this.next);

  Future<TokenResponse> Function() next;
  var refreshes = 0;

  @override
  Future<TokenResponse> token(TokenRequest request) {
    refreshes++;
    return next();
  }
}

TokenResponse _tokens(String access) => TokenResponse(
  access,
  'refresh-2',
  _now.add(const Duration(hours: 1)),
  null,
  'Bearer',
  null,
  null,
);

FlutterAppAuthPlatformException _oauthError(String error) =>
    FlutterAppAuthPlatformException(
      code: 'token_failed',
      platformErrorDetails: FlutterAppAuthPlatformErrorDetails(error: error),
    );

void main() {
  /// Signed in with an access token that has already expired.
  void storeExpiredSession() {
    FlutterSecureStorage.setMockInitialValues({
      'yuzuy.auth.access_token': 'access-1',
      'yuzuy.auth.refresh_token': 'refresh-1',
      'yuzuy.auth.expires_at': _now
          .subtract(const Duration(minutes: 5))
          .toIso8601String(),
    });
  }

  EntraAuthenticator authenticator(_FakeAppAuth appAuth) =>
      EntraAuthenticator(config: _config, appAuth: appAuth, clock: () => _now);

  test('uses a fresh access token without refreshing', () async {
    FlutterSecureStorage.setMockInitialValues({
      'yuzuy.auth.access_token': 'access-1',
      'yuzuy.auth.refresh_token': 'refresh-1',
      'yuzuy.auth.expires_at': _now
          .add(const Duration(minutes: 30))
          .toIso8601String(),
    });
    final appAuth = _FakeAppAuth(() async => _tokens('access-2'));

    final headers = await authenticator(appAuth).authHeaders();

    expect(headers, {'Authorization': 'Bearer access-1'});
    expect(appAuth.refreshes, 0);
  });

  test('renews an expired access token with the refresh token', () async {
    storeExpiredSession();
    final appAuth = _FakeAppAuth(() async => _tokens('access-2'));

    final headers = await authenticator(appAuth).authHeaders();

    expect(headers, {'Authorization': 'Bearer access-2'});
  });

  test(
    'keeps the session when renewal fails without network, so retry works',
    () async {
      storeExpiredSession();
      final appAuth = _FakeAppAuth(
        () async => throw PlatformException(code: 'network_error'),
      );
      final auth = authenticator(appAuth);

      await expectLater(auth.authHeaders(), throwsA(isA<AuthException>()));
      expect(await auth.isSignedIn(), isTrue);

      appAuth.next = () async => _tokens('access-2');
      expect(await auth.authHeaders(), {'Authorization': 'Bearer access-2'});
    },
  );

  test('ends the session when Entra rejects the refresh token', () async {
    storeExpiredSession();
    final appAuth = _FakeAppAuth(
      () async => throw _oauthError(FlutterAppAuthOAuthError.invalidGrant),
    );
    final auth = authenticator(appAuth);

    await expectLater(
      auth.authHeaders(),
      throwsA(isA<SessionExpiredException>()),
    );
    expect(await auth.isSignedIn(), isFalse);
  });

  test('treats other OAuth errors as transient', () async {
    storeExpiredSession();
    final appAuth = _FakeAppAuth(
      () async => throw _oauthError('temporarily_unavailable'),
    );
    final auth = authenticator(appAuth);

    await expectLater(auth.authHeaders(), throwsA(isA<AuthException>()));
    expect(await auth.isSignedIn(), isTrue);
  });

  test('requests made at the same time share one refresh', () async {
    storeExpiredSession();
    final pending = Completer<TokenResponse>();
    final appAuth = _FakeAppAuth(() => pending.future);
    final auth = authenticator(appAuth);

    final first = auth.authHeaders();
    final second = auth.authHeaders();
    pending.complete(_tokens('access-2'));

    expect(await first, {'Authorization': 'Bearer access-2'});
    expect(await second, {'Authorization': 'Bearer access-2'});
    expect(appAuth.refreshes, 1);
  });

  test('forceRefresh renews a token that still looks valid', () async {
    FlutterSecureStorage.setMockInitialValues({
      'yuzuy.auth.access_token': 'access-1',
      'yuzuy.auth.refresh_token': 'refresh-1',
      'yuzuy.auth.expires_at': _now
          .add(const Duration(minutes: 30))
          .toIso8601String(),
    });
    final auth = authenticator(_FakeAppAuth(() async => _tokens('access-2')));

    await auth.forceRefresh();

    expect(await auth.authHeaders(), {'Authorization': 'Bearer access-2'});
  });
}
