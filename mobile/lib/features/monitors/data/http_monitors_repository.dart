import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/data/monitors_repository.dart';

class HttpMonitorsRepository implements MonitorsRepository {
  HttpMonitorsRepository(this._api);

  final ApiClient _api;

  static String _monitors(String teamId) => '/api/teams/$teamId/monitors';

  static String _monitor(String teamId, String monitorId) =>
      '${_monitors(teamId)}/$monitorId';

  @override
  Future<List<MonitorSummary>> listMonitors(
    String teamId, {
    String? projectId,
    MonitorStatus? status,
  }) async {
    final json = await _api.getJson(
      _monitors(teamId),
      query: {'projectId': ?projectId, 'status': ?status?.name},
    );
    return [
      for (final item in json['monitors'] as List<dynamic>)
        MonitorSummary.fromJson(item as Map<String, dynamic>),
    ];
  }

  @override
  Future<MonitorDetail> getMonitor(String teamId, String monitorId) async =>
      MonitorDetail.fromJson(await _api.getJson(_monitor(teamId, monitorId)));

  @override
  Future<MonitorDetail> createMonitor(
    String teamId,
    MonitorDraft draft,
  ) async => MonitorDetail.fromJson(
    await _api.postJson(_monitors(teamId), body: draft.toJson()),
  );

  @override
  Future<MonitorDetail> updateMonitor(
    String teamId,
    String monitorId,
    MonitorPatch patch,
  ) async => MonitorDetail.fromJson(
    await _api.patchJson(_monitor(teamId, monitorId), body: patch.toJson()),
  );

  @override
  Future<void> deleteMonitor(String teamId, String monitorId) =>
      _api.delete(_monitor(teamId, monitorId));

  @override
  Future<CheckResult> checkNow(String teamId, String monitorId) async =>
      CheckResult.fromJson(
        await _api.postJson('${_monitor(teamId, monitorId)}/check-now'),
      );

  @override
  Future<List<CheckResult>> listChecks(
    String teamId,
    String monitorId, {
    int limit = 50,
  }) async {
    final json = await _api.getJson(
      '${_monitor(teamId, monitorId)}/checks',
      query: {'limit': limit},
    );
    return [
      for (final item in json['checks'] as List<dynamic>)
        CheckResult.fromJson(item as Map<String, dynamic>),
    ];
  }
}
