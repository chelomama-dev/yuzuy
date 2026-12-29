import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/features/heartbeats/data/fake_heartbeats_repository.dart';
import 'package:yuzuy/features/monitors/data/fake_monitors_repository.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

/// Projects group the monitors of a team.
abstract interface class ProjectsRepository {
  /// Ordered alphabetically by name.
  Future<List<Project>> listProjects(String teamId);

  /// Throws a `409` [ApiException] when the team already has that name.
  Future<Project> createProject(String teamId, String name);

  /// Its monitors stay, without a project.
  Future<void> deleteProject(String teamId, String projectId);
}

class HttpProjectsRepository implements ProjectsRepository {
  HttpProjectsRepository(this._api);

  final ApiClient _api;

  @override
  Future<List<Project>> listProjects(String teamId) async {
    final json = await _api.getJson('/api/teams/$teamId/projects');
    return [
      for (final item in json['projects'] as List<dynamic>)
        Project.fromJson(item as Map<String, dynamic>),
    ];
  }

  @override
  Future<Project> createProject(String teamId, String name) async =>
      Project.fromJson(
        await _api.postJson(
          '/api/teams/$teamId/projects',
          body: {'name': name},
        ),
      );

  @override
  Future<void> deleteProject(String teamId, String projectId) =>
      _api.delete('/api/teams/$teamId/projects/$projectId');
}

class FakeProjectsRepository implements ProjectsRepository {
  FakeProjectsRepository(this._monitors, this._heartbeats);

  final FakeMonitorsRepository _monitors;
  final FakeHeartbeatsRepository _heartbeats;
  var _nextProject = 0;

  final _names = {
    DemoIds.coreTeam: {
      DemoIds.paymentsProject: 'Pagos',
      DemoIds.productionProject: 'Producción',
      DemoIds.stagingProject: 'Staging',
    },
  };

  final _createdAt = <String, DateTime>{};

  @override
  Future<List<Project>> listProjects(String teamId) async {
    final monitors = await _monitors.listMonitors(teamId);
    final heartbeats = await _heartbeats.listHeartbeats(teamId);
    final projects = [
      for (final MapEntry(:key, :value) in (_names[teamId] ?? const {}).entries)
        Project(
          projectId: key,
          name: value,
          monitorCount: monitors.where((m) => m.projectId == key).length,
          heartbeatCount: heartbeats.where((h) => h.projectId == key).length,
          createdAt: _createdAt[key] ?? DateTime.utc(2026, 9, 1),
        ),
    ];
    return projects
      ..sort((a, b) => a.name.toLowerCase().compareTo(b.name.toLowerCase()));
  }

  @override
  Future<Project> createProject(String teamId, String name) async {
    final names = _names.putIfAbsent(teamId, () => {});
    final trimmed = name.trim();
    if (names.values.any((n) => n.toLowerCase() == trimmed.toLowerCase())) {
      throw ApiException(
        statusCode: 409,
        detail: _monitors.texts().demoDuplicateProject,
      );
    }
    final projectId = 'demo-project-${++_nextProject}';
    names[projectId] = trimmed;
    _createdAt[projectId] = DateTime.now().toUtc();
    return Project(
      projectId: projectId,
      name: trimmed,
      monitorCount: 0,
      createdAt: _createdAt[projectId]!,
    );
  }

  @override
  Future<void> deleteProject(String teamId, String projectId) async {
    if (_names[teamId]?.remove(projectId) == null) {
      throw const ApiException(statusCode: 404);
    }
    _monitors.unassignProject(teamId, projectId);
    _heartbeats.unassignProject(teamId, projectId);
  }
}
