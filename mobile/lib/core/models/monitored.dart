import 'package:yuzuy/core/models/monitor_status.dart';

/// Anything whose health the dashboard shows: HTTP monitors and heartbeats.
abstract interface class Monitored {
  String get monitorId;
  String? get projectId;
  String get name;
  MonitorStatus get status;
}
