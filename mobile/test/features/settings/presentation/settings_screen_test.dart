import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/features/settings/data/demo_me_repository.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

import '../../../support/pump_app.dart';

class _SpyMeRepository extends DemoMeRepository {
  _SpyMeRepository(FakeTeamsRepository teams) : super(teamsRepository: teams);

  final patches = <MePreferencesPatch>[];

  @override
  Future<Me> updateMe(MePreferencesPatch patch) {
    patches.add(patch);
    return super.updateMe(patch);
  }
}

void main() {
  for (final brightness in Brightness.values) {
    testWidgets(
      'displays profile, changes timezone and toggles quiet hours (${brightness.name})',
      (tester) async {
        final teams = FakeTeamsRepository(clock: () => testNow);
        final meRepo = _SpyMeRepository(teams);

        await pumpApp(
          tester,
          location: Routes.settings,
          teams: teams,
          meRepository: meRepo,
          brightness: brightness,
        );

        expect(find.text('Ajustes'), findsOneWidget);
        expect(find.text('Ada Lovelace'), findsOneWidget);
        expect(find.text('ada@getyuzuy.com'), findsOneWidget);
        expect(find.text('Modo demo'), findsOneWidget);
        expect(find.text('23:00'), findsOneWidget);
        expect(find.text('07:30'), findsOneWidget);
        expect(find.text('Yuzuy · Versión 0.1'), findsOneWidget);

        // Change timezone to UTC.
        await tester.tap(find.byKey(const Key('timezone-dropdown')));
        await tester.pumpAndSettle();
        await tester.tap(find.text('UTC').last);
        await tester.pumpAndSettle();

        // Disable quiet hours.
        await tester.tap(find.byKey(const Key('quiet-hours-switch')));
        await tester.pumpAndSettle();
        expect(find.text('23:00'), findsNothing);

        // Save changes.
        await tapVisible(tester, find.byKey(const Key('save-settings-button')));

        expect(find.text('Ajustes guardados.'), findsOneWidget);
        expect(meRepo.patches, hasLength(1));
        expect(meRepo.patches.single.toJson(), {
          'timeZone': 'UTC',
          'quietHoursStart': null,
          'quietHoursEnd': null,
        });
      },
    );
  }

  testWidgets('navigates to Settings from Dashboard app bar and shows dev badge', (
    tester,
  ) async {
    await pumpApp(
      tester,
      config: const AppConfig(apiBaseUrl: 'http://api.test', demoMode: false),
    );

    await tester.tap(find.byTooltip('Ajustes'));
    await tester.pumpAndSettle();

    expect(find.text('Ajustes'), findsOneWidget);
    expect(find.text('Modo desarrollo'), findsOneWidget);
  });
}
