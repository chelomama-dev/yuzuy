import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/app/app.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/auth/reviewer_authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/push/push_service.dart';
import 'package:material_ui/material_ui.dart';

class _RejectingReviewerAuthenticator implements Authenticator, ReviewerSignIn {
  final attempts = <(String, String)>[];

  @override
  Future<bool> isSignedIn() async => false;

  @override
  Future<void> signIn() async {}

  @override
  Future<void> signOut() async {}

  @override
  Future<Map<String, String>> authHeaders() async => const {};

  @override
  Future<void> signInAsReviewer(String email, String password) async {
    attempts.add((email, password));
    throw const AuthException('Correo o contraseña incorrectos.');
  }
}

void main() {
  testWidgets('reviewer dialog sends the credentials and shows the error', (
    tester,
  ) async {
    final authenticator = _RejectingReviewerAuthenticator();
    await tester.pumpWidget(
      YuzuyScope(
        config: const AppConfig(
          apiBaseUrl: 'http://api.test',
          demoMode: false,
          entraTenantId: '11111111-1111-1111-1111-111111111111',
          entraClientId: '22222222-2222-2222-2222-222222222222',
          entraApiScope:
              'api://33333333-3333-3333-3333-333333333333/access_as_user',
        ),
        overrides: [
          authenticatorProvider.overrideWithValue(authenticator),
          pushServiceProvider.overrideWithValue(const NoopPushService()),
        ],
        child: const YuzuyApp(),
      ),
    );
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const Key('reviewer-sign-in-button')));
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const Key('reviewer-submit-button')));
    await tester.pumpAndSettle();
    expect(find.text('Escribe el correo y la contraseña.'), findsOneWidget);
    expect(authenticator.attempts, isEmpty);

    await tester.enterText(
      find.byKey(const Key('reviewer-email-field')),
      'review@getyuzuy.com',
    );
    await tester.enterText(
      find.byKey(const Key('reviewer-password-field')),
      'wrong',
    );
    await tester.tap(find.byKey(const Key('reviewer-submit-button')));
    await tester.pumpAndSettle();

    expect(authenticator.attempts, [('review@getyuzuy.com', 'wrong')]);
    expect(find.text('Correo o contraseña incorrectos.'), findsOneWidget);
    expect(find.byType(AlertDialog), findsOneWidget);
  });
}
