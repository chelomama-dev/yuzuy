import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/links/link_opener.dart';
import 'package:yuzuy/core/preferences/local_preferences.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/features/settings/data/demo_me_repository.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

import '../../../support/pump_app.dart';

class _SpyMeRepository extends DemoMeRepository {
  _SpyMeRepository(FakeTeamsRepository teams) : super(teamsRepository: teams);

  final patches = <MePreferencesPatch>[];
  var deleteCount = 0;

  @override
  Future<Me> updateMe(MePreferencesPatch patch) {
    patches.add(patch);
    return super.updateMe(patch);
  }

  @override
  Future<void> deleteMe() {
    deleteCount++;
    return super.deleteMe();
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

        await tester.scrollUntilVisible(
          find.byKey(const Key('app-version-label')),
          200,
          scrollable: find.byType(Scrollable).first,
        );
        expect(
          find.text('Yuzuy · Versión ${AppConfig.appVersion}'),
          findsOneWidget,
        );
        await tester.scrollUntilVisible(
          find.byKey(const Key('timezone-dropdown')),
          -200,
          scrollable: find.byType(Scrollable).first,
        );

        // Change timezone to UTC.
        await tapVisible(tester, find.byKey(const Key('timezone-dropdown')));
        await tester.pumpAndSettle();
        await tester.tap(find.text('UTC').last);
        await tester.pumpAndSettle();

        // Disable quiet hours.
        await tester.tap(find.byKey(const Key('quiet-hours-switch')));
        await tester.pumpAndSettle();
        expect(find.text('23:00'), findsNothing);

        // The profile had no language: the app sent this device's one.
        expect(meRepo.patches.single.toJson(), {'language': 'es'});

        // Save changes.
        await tapVisible(tester, find.byKey(const Key('save-settings-button')));

        expect(find.text('Ajustes guardados.'), findsOneWidget);
        expect(meRepo.patches, hasLength(2));
        expect(meRepo.patches.last.toJson(), {
          'timeZone': 'UTC',
          'quietHoursStart': null,
          'quietHoursEnd': null,
          'emailAlertsEnabled': true,
        });
      },
    );
  }

  testWidgets('turns email alerts off and keeps them off', (tester) async {
    final teams = FakeTeamsRepository(clock: () => testNow);
    final meRepo = _SpyMeRepository(teams);
    await pumpApp(
      tester,
      location: Routes.settings,
      teams: teams,
      meRepository: meRepo,
    );

    final toggle = find.byKey(const Key('email-alerts-switch'));
    await tester.scrollUntilVisible(
      toggle,
      200,
      scrollable: find.byType(Scrollable).first,
    );
    await tester.pumpAndSettle();
    expect(tester.widget<SwitchListTile>(toggle).value, isTrue);
    expect(
      find.textContaining('Te avisamos en ada@getyuzuy.com'),
      findsOneWidget,
    );

    await tester.tap(toggle);
    await tester.pumpAndSettle();
    await tapVisible(tester, find.byKey(const Key('save-settings-button')));

    expect(meRepo.patches.last.emailAlertsEnabled, isFalse);
    expect((await teams.getMe()).emailAlertsEnabled, isFalse);
    expect(tester.widget<SwitchListTile>(toggle).value, isFalse);
  });

  testWidgets('switches to English, keeps it on the device and saves it', (
    tester,
  ) async {
    final teams = FakeTeamsRepository(clock: () => testNow);
    final meRepo = _SpyMeRepository(teams);
    final prefs = InMemoryLocalPreferences();
    await pumpApp(
      tester,
      location: Routes.settings,
      teams: teams,
      meRepository: meRepo,
      localPreferences: prefs,
    );

    await tapVisible(
      tester,
      find.descendant(
        of: find.byKey(const Key('language-selector')),
        matching: find.text('English'),
      ),
    );

    expect(find.text('Settings'), findsOneWidget);
    expect(prefs.getString(languageKey), 'en');
    expect(meRepo.patches.last.toJson(), {'language': 'en'});
    expect((await teams.getMe()).language, 'en');
  });

  testWidgets('a profile language wins over the device one', (tester) async {
    final teams = FakeTeamsRepository(clock: () => testNow)
      ..setPreferences(language: 'en');
    final meRepo = _SpyMeRepository(teams);
    final prefs = InMemoryLocalPreferences();
    await pumpApp(
      tester,
      teams: teams,
      meRepository: meRepo,
      localPreferences: prefs,
    );

    expect(find.text('New monitor'), findsOneWidget);
    expect(prefs.getString(languageKey), 'en');
    expect(meRepo.patches, isEmpty);
  });

  testWidgets('a new profile gets the device language and time zone', (
    tester,
  ) async {
    final teams = FakeTeamsRepository(clock: () => testNow)
      ..resetProfileDefaults();
    final meRepo = _SpyMeRepository(teams);
    await pumpApp(
      tester,
      teams: teams,
      meRepository: meRepo,
      deviceLocale: const Locale('en', 'GB'),
      deviceTimeZone: 'Europe/London',
    );

    expect(find.text('New monitor'), findsOneWidget);
    expect(meRepo.patches.single.toJson(), {
      'timeZone': 'Europe/London',
      'language': 'en',
    });
    final me = await teams.getMe();
    expect(me.timeZone, 'Europe/London');
    expect(me.timeZoneChosen, isTrue);
  });

  testWidgets('keeps the default time zone when the device has none', (
    tester,
  ) async {
    final teams = FakeTeamsRepository(clock: () => testNow)
      ..resetProfileDefaults();
    final meRepo = _SpyMeRepository(teams);
    await pumpApp(
      tester,
      teams: teams,
      meRepository: meRepo,
      deviceTimeZone: null,
    );

    expect(meRepo.patches.single.toJson(), {'language': 'es'});
    expect((await teams.getMe()).timeZoneChosen, isFalse);
  });

  test('a profile without emailAlertsEnabled counts as on', () {
    final me = Me.fromJson({
      'userId': 'u',
      'displayName': null,
      'email': null,
      'timeZone': 'UTC',
      'quietHoursStart': null,
      'quietHoursEnd': null,
      'teams': <Object>[],
      'invitations': <Object>[],
    });
    expect(me.emailAlertsEnabled, isTrue);
  });

  testWidgets(
    'navigates to Settings from Dashboard app bar and shows dev badge',
    (tester) async {
      await pumpApp(
        tester,
        config: const AppConfig(apiBaseUrl: 'http://api.test', demoMode: false),
      );

      await tester.tap(find.byTooltip('Ajustes'));
      await tester.pumpAndSettle();

      expect(find.text('Ajustes'), findsOneWidget);
      expect(find.text('Modo desarrollo'), findsOneWidget);
    },
  );

  testWidgets('confirms and deletes account from Settings', (tester) async {
    final teams = FakeTeamsRepository(clock: () => testNow);
    final meRepo = _SpyMeRepository(teams);

    await pumpApp(
      tester,
      location: Routes.settings,
      teams: teams,
      meRepository: meRepo,
    );

    await tester.scrollUntilVisible(
      find.byKey(const Key('delete-account-button')),
      200,
      scrollable: find.byType(Scrollable).first,
    );
    await tapVisible(tester, find.byKey(const Key('delete-account-button')));
    expect(find.text('¿Eliminar tu cuenta?'), findsOneWidget);

    await tester.tap(find.byKey(const Key('confirm-delete-account-button')));
    await tester.pumpAndSettle();

    expect(meRepo.deleteCount, 1);
  });

  testWidgets('opens the landing page and the privacy policy from Settings', (
    tester,
  ) async {
    final links = RecordingLinkOpener();
    await pumpApp(tester, location: Routes.settings, linkOpener: links);

    await _scrollTo(tester, const Key('landing-tile'));
    await tapVisible(tester, find.byKey(const Key('landing-tile')));
    await tapVisible(tester, find.byKey(const Key('privacy-policy-tile')));

    expect(links.opened, [YuzuyLinks.landing, YuzuyLinks.privacy]);
  });

  testWidgets('copies the link when no browser can open it', (tester) async {
    final copied = <String>[];
    tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(
      SystemChannels.platform,
      (call) async {
        if (call.method == 'Clipboard.setData') {
          copied.add((call.arguments as Map)['text'] as String);
        }
        return null;
      },
    );
    addTearDown(
      () => tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(
        SystemChannels.platform,
        null,
      ),
    );

    await pumpApp(
      tester,
      location: Routes.settings,
      linkOpener: RecordingLinkOpener(succeeds: false),
    );
    await _scrollTo(tester, const Key('landing-tile'));
    await tapVisible(tester, find.byKey(const Key('landing-tile')));

    expect(copied, ['https://getyuzuy.com/']);
    expect(
      find.text(
        'No se pudo abrir el navegador. Enlace copiado: https://getyuzuy.com/',
      ),
      findsOneWidget,
    );
  });

  testWidgets('switches the theme and remembers it on the device', (
    tester,
  ) async {
    final prefs = InMemoryLocalPreferences();
    await pumpApp(
      tester,
      location: Routes.settings,
      brightness: Brightness.light,
      localPreferences: prefs,
    );

    Brightness appBrightness() =>
        Theme.of(tester.element(find.byKey(const Key('theme-mode-selector'))))
            .brightness;

    expect(appBrightness(), Brightness.light);

    await tapVisible(tester, find.text('Oscuro'));
    expect(appBrightness(), Brightness.dark);
    expect(prefs.getString(themeModeKey), 'dark');

    await tapVisible(tester, find.text('Sistema'));
    expect(appBrightness(), Brightness.light);
    expect(prefs.getString(themeModeKey), isNull);
  });

  testWidgets('starts with the stored theme over the system one', (
    tester,
  ) async {
    await pumpApp(
      tester,
      location: Routes.settings,
      brightness: Brightness.dark,
      localPreferences: InMemoryLocalPreferences({themeModeKey: 'light'}),
    );

    final context = tester.element(
      find.byKey(const Key('theme-mode-selector')),
    );
    expect(Theme.of(context).brightness, Brightness.light);
  });
}

Future<void> _scrollTo(WidgetTester tester, Key key) =>
    tester.scrollUntilVisible(
      find.byKey(key),
      200,
      scrollable: find.byType(Scrollable).first,
    );
