import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/app/app.dart';
import 'package:yuzuy/core/auth/authenticator.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/push/push_service.dart';
import 'package:yuzuy/features/incidents/data/demo_incidents_repository.dart';
import 'package:yuzuy/features/incidents/presentation/incidents_providers.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

import '../support/pump_app.dart';

const _incident = 'https://app.getyuzuy.com/incidents/demo-incident-1';

class _SignedOutAuthenticator extends AnonymousAuthenticator {
  _SignedOutAuthenticator();

  var _signedIn = false;

  @override
  Future<bool> isSignedIn() async => _signedIn;

  @override
  Future<void> signIn() async => _signedIn = true;
}

Future<void> _openLink(WidgetTester tester, String url) async {
  await tester.binding.handlePushRoute(url);
  await tester.pumpAndSettle();
}

void main() {
  for (final (name, url) in [
    ('with its team', '$_incident?teamId=${DemoIds.coreTeam}'),
    ('without a team', _incident),
  ]) {
    testWidgets('a cold start from an email link $name opens the incident', (
      tester,
    ) async {
      await pumpApp(tester, location: url);
      expect(find.text('Detalle del incidente'), findsOneWidget);

      // Back goes to the dashboard instead of leaving the app.
      await tester.binding.handlePopRoute();
      await tester.pumpAndSettle();
      expect(find.text('Detalle del incidente'), findsNothing);
    });
  }

  testWidgets('a link opens while the app is running', (tester) async {
    await pumpApp(tester);
    await _openLink(tester, '$_incident?teamId=${DemoIds.coreTeam}');
    expect(find.text('Detalle del incidente'), findsOneWidget);
  });

  testWidgets('an unknown path goes to the dashboard', (tester) async {
    await pumpApp(tester, location: 'https://app.getyuzuy.com/nope');
    expect(find.text('Core API'), findsOneWidget);
  });

  for (final (name, url) in [
    ('with its team', '$_incident?teamId=${DemoIds.coreTeam}'),
    ('without a team', _incident),
  ]) {
    testWidgets('signed out, a link $name opens after signing in', (
      tester,
    ) async {
      const config = AppConfig(
        apiBaseUrl: 'http://localhost:5080',
        demoMode: false,
        entraTenantSubdomain: 'yuzuy',
        entraTenantId: '11111111-1111-1111-1111-111111111111',
        entraClientId: '22222222-2222-2222-2222-222222222222',
        entraApiScope: 'api://yuzuy/access_as_user',
      );
      await tester.pumpWidget(
        YuzuyScope(
          config: config,
          overrides: [
            authenticatorProvider.overrideWithValue(_SignedOutAuthenticator()),
            pushServiceProvider.overrideWithValue(const NoopPushService()),
            teamsRepositoryProvider.overrideWithValue(FakeTeamsRepository()),
            incidentsRepositoryProvider.overrideWithValue(
              DemoIncidentsRepository(),
            ),
          ],
          child: YuzuyApp(initialLocation: url),
        ),
      );
      await tester.pumpAndSettle();

      await tester.tap(find.text('Sign in'));
      await tester.pumpAndSettle();
      expect(find.text('Incident details'), findsOneWidget);
    });
  }
}
