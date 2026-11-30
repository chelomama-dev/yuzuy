import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

/// Monitors and checks of a team. Failures throw `ApiException`.
abstract interface class MonitorsRepository {
  Future<List<MonitorSummary>> listMonitors(
    String teamId, {
    String? projectId,
    MonitorStatus? status,
  });

  Future<MonitorDetail> getMonitor(String teamId, String monitorId);

  Future<MonitorDetail> createMonitor(String teamId, MonitorDraft draft);

  Future<MonitorDetail> updateMonitor(
    String teamId,
    String monitorId,
    MonitorPatch patch,
  );

  Future<void> deleteMonitor(String teamId, String monitorId);

  Future<CheckResult> checkNow(String teamId, String monitorId);

  /// Newest first.
  Future<List<CheckResult>> listChecks(
    String teamId,
    String monitorId, {
    int limit = 50,
  });
}
