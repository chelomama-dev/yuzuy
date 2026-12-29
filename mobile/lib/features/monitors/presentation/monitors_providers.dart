import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/features/dashboard/presentation/dashboard_providers.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/features/heartbeats/data/fake_heartbeats_repository.dart';
import 'package:yuzuy/features/heartbeats/presentation/heartbeats_providers.dart';
import 'package:yuzuy/features/monitors/data/fake_monitors_repository.dart';
import 'package:yuzuy/features/monitors/data/http_monitors_repository.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/data/monitors_repository.dart';
import 'package:yuzuy/features/monitors/data/projects_repository.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';

typedef MonitorKey = ({String teamId, String monitorId});

/// Number of checks shown in the history.
const historyLength = 40;

final monitorsRepositoryProvider = Provider<MonitorsRepository>(
  (ref) => ref.watch(appConfigProvider).demoMode
      ? FakeMonitorsRepository(
          latency: demoLatency,
          texts: () => ref.read(appLocalizationsProvider),
        )
      : HttpMonitorsRepository(ref.watch(apiClientProvider)),
);

final projectsRepositoryProvider = Provider<ProjectsRepository>((ref) {
  if (!ref.watch(appConfigProvider).demoMode) {
    return HttpProjectsRepository(ref.watch(apiClientProvider));
  }
  return FakeProjectsRepository(
    ref.watch(monitorsRepositoryProvider) as FakeMonitorsRepository,
    ref.watch(heartbeatsRepositoryProvider) as FakeHeartbeatsRepository,
  );
});

final monitorsProvider = FutureProvider.autoDispose
    .family<List<MonitorSummary>, String>(
      (ref, teamId) =>
          ref.watch(monitorsRepositoryProvider).listMonitors(teamId),
    );

final projectsProvider = FutureProvider.autoDispose
    .family<List<Project>, String>(
      (ref, teamId) =>
          ref.watch(projectsRepositoryProvider).listProjects(teamId),
    );

final monitorDetailProvider = FutureProvider.autoDispose
    .family<MonitorDetail, MonitorKey>(
      (ref, key) => ref
          .watch(monitorsRepositoryProvider)
          .getMonitor(key.teamId, key.monitorId),
    );

final checksProvider = FutureProvider.autoDispose
    .family<List<CheckResult>, MonitorKey>(
      (ref, key) => ref
          .watch(monitorsRepositoryProvider)
          .listChecks(key.teamId, key.monitorId, limit: historyLength),
    );

final projectActionsProvider = Provider<ProjectActions>(ProjectActions.new);

/// Project writes, followed by the refresh of whatever they made stale.
class ProjectActions {
  ProjectActions(this._ref);

  final Ref _ref;

  ProjectsRepository get _repository => _ref.read(projectsRepositoryProvider);

  Future<Project> create(String teamId, String name) async {
    final project = await _repository.createProject(teamId, name.trim());
    _ref.invalidate(projectsProvider(teamId));
    return project;
  }

  /// The monitors of the project stay, without a project.
  Future<void> delete(String teamId, String projectId) async {
    await _repository.deleteProject(teamId, projectId);
    if (_ref.read(projectFilterProvider) == projectId) {
      _ref.read(projectFilterProvider.notifier).select(null);
    }
    _ref
      ..invalidate(projectsProvider(teamId))
      ..invalidate(monitorsProvider(teamId))
      ..invalidate(heartbeatsProvider(teamId));
  }
}

final monitorActionsProvider = Provider<MonitorActions>(MonitorActions.new);

/// Writes, followed by the refresh of whatever they made stale.
class MonitorActions {
  MonitorActions(this._ref);

  final Ref _ref;

  MonitorsRepository get _repository => _ref.read(monitorsRepositoryProvider);

  Future<MonitorDetail> create(String teamId, MonitorDraft draft) async {
    final monitor = await _repository.createMonitor(teamId, draft);
    _invalidateLists(teamId);
    return monitor;
  }

  Future<void> update(MonitorKey key, MonitorPatch patch) async {
    await _repository.updateMonitor(key.teamId, key.monitorId, patch);
    _ref.invalidate(monitorDetailProvider(key));
    _invalidateLists(key.teamId);
  }

  Future<CheckResult> checkNow(MonitorKey key) async {
    final result = await _repository.checkNow(key.teamId, key.monitorId);
    _ref
      ..invalidate(monitorDetailProvider(key))
      ..invalidate(checksProvider(key))
      ..invalidate(monitorsProvider(key.teamId));
    return result;
  }

  Future<void> delete(MonitorKey key) async {
    await _repository.deleteMonitor(key.teamId, key.monitorId);
    _invalidateLists(key.teamId);
  }

  void _invalidateLists(String teamId) {
    _ref
      ..invalidate(monitorsProvider(teamId))
      ..invalidate(projectsProvider(teamId));
  }
}
