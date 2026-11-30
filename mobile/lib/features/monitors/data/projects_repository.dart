import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/features/monitors/data/fake_monitors_repository.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

/// Projects group the monitors of a team.
abstract interface class ProjectsRepository {
  /// Ordered alphabetically by name.
  Future<List<Project>> listProjects(String teamId);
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
}

class FakeProjectsRepository implements ProjectsRepository {
  FakeProjectsRepository(this._monitors);

  final FakeMonitorsRepository _monitors;

  static const _names = {
    DemoIds.coreTeam: {
      DemoIds.paymentsProject: 'Pagos',
      DemoIds.productionProject: 'Producción',
      DemoIds.stagingProject: 'Staging',
    },
  };

  @override
  Future<List<Project>> listProjects(String teamId) async {
    final monitors = await _monitors.listMonitors(teamId);
    return [
      for (final MapEntry(:key, :value) in (_names[teamId] ?? const {}).entries)
        Project(
          projectId: key,
          name: value,
          monitorCount: monitors.where((m) => m.projectId == key).length,
          createdAt: DateTime.utc(2026, 9, 1),
        ),
    ];
  }
}
