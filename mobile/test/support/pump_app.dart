import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:yuzuy/app/app.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/links/link_opener.dart';
import 'package:yuzuy/core/local_checker/local_check_runner.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';
import 'package:yuzuy/core/preferences/local_preferences.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channels_repository.dart';
import 'package:yuzuy/features/alert_channels/data/fake_alert_channels_repository.dart';
import 'package:yuzuy/features/alert_channels/presentation/alert_channels_providers.dart';
import 'package:yuzuy/features/heartbeats/data/fake_heartbeats_repository.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeat_models.dart';
import 'package:yuzuy/features/heartbeats/presentation/heartbeats_providers.dart';
import 'package:yuzuy/features/incidents/data/demo_incidents_repository.dart';
import 'package:yuzuy/features/incidents/data/incidents_repository.dart';
import 'package:yuzuy/features/incidents/presentation/incidents_providers.dart';
import 'package:yuzuy/features/monitors/data/fake_monitors_repository.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/data/projects_repository.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/features/settings/data/demo_me_repository.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/settings/presentation/profile_sync.dart';
import 'package:yuzuy/features/settings/presentation/settings_providers.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

final testNow = DateTime.utc(2026, 11, 30, 18);

const demoConfig = AppConfig(apiBaseUrl: 'http://api.test', demoMode: true);

/// The demo repository plus call recording and failure injection.
class SpyMonitorsRepository extends FakeMonitorsRepository {
  SpyMonitorsRepository({super.texts}) : super(clock: () => testNow);

  /// Thrown by reads and writes while set.
  Object? failure;

  /// While set, reads never complete.
  bool hang = false;

  var listCalls = 0;
  var checkNowCalls = 0;
  final drafts = <MonitorDraft>[];
  final patches = <MonitorPatch>[];

  Future<void> _gate() async {
    if (hang) await Future<void>.delayed(const Duration(days: 1));
    if (failure case final error?) throw error;
  }

  @override
  Future<List<MonitorSummary>> listMonitors(
    String teamId, {
    String? projectId,
    MonitorStatus? status,
  }) async {
    listCalls++;
    await _gate();
    return super.listMonitors(teamId, projectId: projectId, status: status);
  }

  @override
  Future<MonitorDetail> getMonitor(String teamId, String monitorId) async {
    await _gate();
    return super.getMonitor(teamId, monitorId);
  }

  @override
  Future<MonitorDetail> createMonitor(String teamId, MonitorDraft draft) async {
    await _gate();
    drafts.add(draft);
    return super.createMonitor(teamId, draft);
  }

  @override
  Future<MonitorDetail> updateMonitor(
    String teamId,
    String monitorId,
    MonitorPatch patch,
  ) async {
    await _gate();
    patches.add(patch);
    return super.updateMonitor(teamId, monitorId, patch);
  }

  @override
  Future<CheckResult> checkNow(String teamId, String monitorId) async {
    await _gate();
    checkNowCalls++;
    return super.checkNow(teamId, monitorId);
  }
}

/// The demo repository plus call recording and failure injection.
class SpyHeartbeatsRepository extends FakeHeartbeatsRepository {
  SpyHeartbeatsRepository() : super(clock: () => testNow);

  /// Thrown by the list while set.
  Object? failure;

  final drafts = <HeartbeatDraft>[];

  @override
  Future<List<HeartbeatSummary>> listHeartbeats(String teamId) async {
    if (failure case final error?) throw error;
    return super.listHeartbeats(teamId);
  }

  @override
  Future<HeartbeatDetail> createHeartbeat(String teamId, HeartbeatDraft draft) {
    drafts.add(draft);
    return super.createHeartbeat(teamId, draft);
  }

  @override
  Future<HeartbeatDetail> updateHeartbeat(
    String teamId,
    String monitorId,
    HeartbeatDraft draft,
  ) {
    drafts.add(draft);
    return super.updateHeartbeat(teamId, monitorId, draft);
  }
}

/// Records the URLs the app asks to open instead of launching a browser.
class RecordingLinkOpener implements LinkOpener {
  RecordingLinkOpener({this.succeeds = true});

  /// Whether a browser "opens" the URL.
  final bool succeeds;
  final opened = <Uri>[];

  @override
  Future<bool> open(Uri url) async {
    opened.add(url);
    return succeeds;
  }
}

/// Pumps the whole app on a phone-sized screen with demo data.
Future<void> pumpApp(
  WidgetTester tester, {
  String location = '/',
  AppConfig config = demoConfig,
  FakeTeamsRepository? teams,
  SpyMonitorsRepository? monitors,
  SpyHeartbeatsRepository? heartbeats,
  AlertChannelsRepository? alertChannels,
  IncidentsRepository? incidents,
  MeRepository? meRepository,
  LocalCheckRunner? localCheckRunner,
  LinkOpener? linkOpener,
  Brightness? brightness,
  LocalPreferences? localPreferences,
  Locale deviceLocale = const Locale('es', 'ES'),
  String? deviceTimeZone = 'Europe/Madrid',
  bool settle = true,
}) async {
  await initializeDateFormatting();
  tester.view
    ..physicalSize = const Size(412, 915)
    ..devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  if (brightness != null) {
    tester.platformDispatcher.platformBrightnessTestValue = brightness;
    addTearDown(tester.platformDispatcher.clearPlatformBrightnessTestValue);
  }

  // Demo details follow the device language, as the API's do.
  AppLocalizations texts() => lookupAppLocalizations(deviceLocale);
  final teamsRepository = teams ?? FakeTeamsRepository(clock: () => testNow);
  final monitorsRepository = monitors ?? SpyMonitorsRepository(texts: texts);
  final heartbeatsRepository = heartbeats ?? SpyHeartbeatsRepository();
  final incidentsRepository =
      incidents ?? DemoIncidentsRepository(clock: () => testNow, texts: texts);
  final settingsRepository =
      meRepository ?? DemoMeRepository(teamsRepository: teamsRepository);

  await tester.pumpWidget(
    YuzuyScope(
      config: config,
      overrides: [
        clockProvider.overrideWithValue(() => testNow),
        deviceLocaleProvider.overrideWithValue(deviceLocale),
        deviceTimeZoneProvider.overrideWithValue(() async => deviceTimeZone),
        localPreferencesProvider.overrideWithValue(
          localPreferences ?? InMemoryLocalPreferences(),
        ),
        teamsRepositoryProvider.overrideWithValue(teamsRepository),
        monitorsRepositoryProvider.overrideWithValue(monitorsRepository),
        projectsRepositoryProvider.overrideWithValue(
          FakeProjectsRepository(monitorsRepository, heartbeatsRepository),
        ),
        heartbeatsRepositoryProvider.overrideWithValue(heartbeatsRepository),
        alertChannelsRepositoryProvider.overrideWithValue(
          alertChannels ?? FakeAlertChannelsRepository(clock: () => testNow),
        ),
        incidentsRepositoryProvider.overrideWithValue(incidentsRepository),
        meRepositoryProvider.overrideWithValue(settingsRepository),
        linkOpenerProvider.overrideWithValue(
          linkOpener ?? RecordingLinkOpener(),
        ),
        if (localCheckRunner != null)
          localCheckRunnerProvider.overrideWithValue(localCheckRunner),
      ],
      child: YuzuyApp(initialLocation: location),
    ),
  );
  if (settle) await tester.pumpAndSettle();
}

/// Scrolls until [finder] is on screen, then taps it.
Future<void> tapVisible(WidgetTester tester, Finder finder) async {
  await tester.ensureVisible(finder);
  await tester.pumpAndSettle();
  await tester.tap(finder);
  await tester.pumpAndSettle();
}
