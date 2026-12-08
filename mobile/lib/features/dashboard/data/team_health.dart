import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

/// Aggregated health of a set of monitors.
class TeamHealth {
  TeamHealth.of(List<MonitorSummary> monitors)
    : total = monitors.length,
      _counts = {
        for (final status in MonitorStatus.values)
          status: monitors.where((m) => m.status == status).length,
      };

  final int total;
  final Map<MonitorStatus, int> _counts;

  int count(MonitorStatus status) => _counts[status] ?? 0;

  /// The worst status among the monitors that are running.
  MonitorStatus get overall {
    for (final status in const [
      MonitorStatus.down,
      MonitorStatus.degraded,
      MonitorStatus.up,
      MonitorStatus.pending,
      MonitorStatus.unknown,
    ]) {
      if (count(status) > 0) return status;
    }
    return MonitorStatus.paused;
  }
}

const _urgency = {
  MonitorStatus.down: 0,
  MonitorStatus.degraded: 1,
  MonitorStatus.unknown: 2,
  MonitorStatus.pending: 3,
  MonitorStatus.up: 4,
  MonitorStatus.paused: 5,
};

/// What needs attention first, then alphabetically.
List<MonitorSummary> sortByUrgency(List<MonitorSummary> monitors) =>
    List.of(monitors)..sort((a, b) {
      final byStatus = _urgency[a.status]!.compareTo(_urgency[b.status]!);
      return byStatus != 0
          ? byStatus
          : a.name.toLowerCase().compareTo(b.name.toLowerCase());
    });
