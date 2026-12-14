import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/app/app.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/links/link_opener.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/push/push_service.dart';

import '../../support/pump_app.dart';

void main() {
  test('AppConfig computes CIAM discovery URL and hasEntraConfig', () {
    const empty = AppConfig(
      apiBaseUrl: 'http://localhost:5080',
      demoMode: false,
    );
    expect(empty.hasEntraConfig, isFalse);

    const configured = AppConfig(
      apiBaseUrl: 'http://localhost:5080',
      demoMode: false,
      entraTenantSubdomain: 'yuzuy',
      entraTenantId: '11111111-1111-1111-1111-111111111111',
      entraClientId: '22222222-2222-2222-2222-222222222222',
      entraApiScope:
          'api://33333333-3333-3333-3333-333333333333/access_as_user',
    );
    expect(configured.hasEntraConfig, isTrue);
    expect(
      configured.entraDiscoveryUrl,
      'https://yuzuy.ciamlogin.com/11111111-1111-1111-1111-111111111111/v2.0/.well-known/openid-configuration',
    );
  });

  testWidgets(
    'redirects to SignInScreen when Entra is configured and signed out',
    (tester) async {
      const config = AppConfig(
        apiBaseUrl: 'http://localhost:5080',
        demoMode: false,
        entraTenantSubdomain: 'yuzuy',
        entraTenantId: '11111111-1111-1111-1111-111111111111',
        entraClientId: '22222222-2222-2222-2222-222222222222',
        entraApiScope:
            'api://33333333-3333-3333-3333-333333333333/access_as_user',
      );

      final links = RecordingLinkOpener();
      await tester.pumpWidget(
        YuzuyScope(
          config: config,
          overrides: [
            authenticatorProvider.overrideWithValue(
              const AnonymousAuthenticator(),
            ),
            pushServiceProvider.overrideWithValue(const NoopPushService()),
            linkOpenerProvider.overrideWithValue(links),
          ],
          child: const YuzuyApp(),
        ),
      );
      await tester.pumpAndSettle();

      // No language chosen yet: the test device is English.
      expect(find.text('Sign in'), findsOneWidget);

      await tester.tap(find.byKey(const Key('sign-in-landing-link')));
      await tester.tap(find.byKey(const Key('sign-in-privacy-link')));
      expect(links.opened, [YuzuyLinks.landing, YuzuyLinks.privacy]);
    },
  );
}
