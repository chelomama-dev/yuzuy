import 'package:dio/dio.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/auth/reviewer_authenticator.dart';

import '../../support/fake_http_adapter.dart';

class _RecordingAuthenticator implements Authenticator {
  var signedIn = false;
  var signOutCalls = 0;

  @override
  Future<bool> isSignedIn() async => signedIn;

  @override
  Future<void> signIn() async => signedIn = true;

  @override
  Future<void> signOut() async => signOutCalls++;

  @override
  Future<Map<String, String>> authHeaders() async => {'X-Primary': 'yes'};
}

void main() {
  TestWidgetsFlutterBinding.ensureInitialized();

  final now = DateTime.utc(2026, 12, 3, 10);
  late FakeHttpAdapter adapter;
  late _RecordingAuthenticator primary;
  late DateTime clock;

  ReviewerAwareAuthenticator build() => ReviewerAwareAuthenticator(
    primary: primary,
    dio: Dio(BaseOptions(baseUrl: 'http://api.test'))
      ..httpClientAdapter = adapter,
    clock: () => clock,
  );

  setUp(() {
    FlutterSecureStorage.setMockInitialValues({});
    clock = now;
    primary = _RecordingAuthenticator();
    adapter = FakeHttpAdapter(
      json: {
        'accessToken': 'reviewer-token',
        'tokenType': 'Bearer',
        'expiresAt': '2026-12-04T10:00:00Z',
      },
    );
  });

  test(
    'delegates to the primary authenticator without a reviewer session',
    () async {
      final auth = build();

      expect(await auth.isSignedIn(), isFalse);
      expect(await auth.authHeaders(), {'X-Primary': 'yes'});
      await auth.signIn();
      expect(await auth.isSignedIn(), isTrue);
    },
  );

  test(
    'signs in with email and password and sends the reviewer token',
    () async {
      final auth = build();

      await auth.signInAsReviewer('  review@getyuzuy.com ', 'secret-password');

      expect(adapter.last.path, '/api/auth/reviewer');
      expect(adapter.last.method, 'POST');
      expect(adapter.lastBody, {
        'email': 'review@getyuzuy.com',
        'password': 'secret-password',
      });
      expect(await auth.isSignedIn(), isTrue);
      expect(await auth.authHeaders(), {
        'Authorization': 'Bearer reviewer-token',
      });
    },
  );

  test('drops the reviewer token once it expires', () async {
    final auth = build();
    await auth.signInAsReviewer('review@getyuzuy.com', 'secret-password');

    clock = DateTime.utc(2026, 12, 4, 10);

    expect(await auth.isSignedIn(), isFalse);
    expect(await auth.authHeaders(), {'X-Primary': 'yes'});
  });

  test('sign out clears the reviewer session without ending Entra', () async {
    final auth = build();
    await auth.signInAsReviewer('review@getyuzuy.com', 'secret-password');

    await auth.signOut();

    expect(primary.signOutCalls, 0);
    expect(await auth.isSignedIn(), isFalse);
    await auth.signOut();
    expect(primary.signOutCalls, 1);
  });

  for (final (status, message) in [
    (401, 'Correo o contraseña incorrectos.'),
    (404, 'El acceso para revisores no está activo.'),
    (429, 'Demasiados intentos. Espera un minuto y vuelve a probar.'),
  ]) {
    test('maps $status to a Spanish message', () async {
      adapter
        ..status = status
        ..json = {'status': status};
      final auth = build();

      await expectLater(
        auth.signInAsReviewer('review@getyuzuy.com', 'nope'),
        throwsA(
          isA<AuthException>().having((e) => e.message, 'message', message),
        ),
      );
      expect(await auth.isSignedIn(), isFalse);
    });
  }
}
