import 'package:json_annotation/json_annotation.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/core/models/monitored.dart';

part 'heartbeat_models.g.dart';

/// Limits of the API (`FreePlanLimits.cs`), in seconds.
const heartbeatPeriodLimits = (min: 300, max: 31 * 86400);
const heartbeatGraceLimits = (min: 60, max: 7 * 86400);

/// A job that calls Yuzuy when it finishes, instead of being checked by it.
@JsonSerializable(createToJson: false)
class HeartbeatSummary implements Monitored {
  const HeartbeatSummary({
    required this.monitorId,
    required this.projectId,
    required this.name,
    required this.periodSeconds,
    required this.graceSeconds,
    required this.status,
    required this.isPaused,
    required this.lastPingAt,
    required this.nextPingDueAt,
    required this.createdAt,
  });

  factory HeartbeatSummary.fromJson(Map<String, dynamic> json) =>
      _$HeartbeatSummaryFromJson(json);

  @override
  final String monitorId;
  @override
  final String? projectId;
  @override
  final String name;
  final int periodSeconds;
  final int graceSeconds;
  @override
  @JsonKey(unknownEnumValue: MonitorStatus.unknown)
  final MonitorStatus status;
  final bool isPaused;
  final DateTime? lastPingAt;

  /// Only while it is up: nothing is expected in the other states.
  final DateTime? nextPingDueAt;
  final DateTime createdAt;
}

@JsonSerializable(createToJson: false)
class HeartbeatDetail extends HeartbeatSummary {
  const HeartbeatDetail({
    required super.monitorId,
    required super.projectId,
    required super.name,
    required super.periodSeconds,
    required super.graceSeconds,
    required super.status,
    required super.isPaused,
    required super.lastPingAt,
    required super.nextPingDueAt,
    required super.createdAt,
    required this.pingPath,
  });

  factory HeartbeatDetail.fromJson(Map<String, dynamic> json) =>
      _$HeartbeatDetailFromJson(json);

  /// Path of the ping URL on the API. `null` when the server can no longer
  /// read it, and renewing it is the way out.
  final String? pingPath;
}

/// Request body to create a heartbeat or to edit one.
@JsonSerializable(createFactory: false)
class HeartbeatDraft {
  const HeartbeatDraft({
    required this.projectId,
    required this.name,
    required this.periodSeconds,
    required this.graceSeconds,
  });

  final String? projectId;
  final String name;
  final int periodSeconds;
  final int graceSeconds;

  Map<String, dynamic> toJson() => _$HeartbeatDraftToJson(this);
}

/// A ping, a failure reported by the job or a ping that never came.
@JsonSerializable(createToJson: false)
class HeartbeatEvent {
  const HeartbeatEvent({
    required this.eventId,
    required this.occurredAt,
    required this.status,
    required this.errorSummary,
  });

  factory HeartbeatEvent.fromJson(Map<String, dynamic> json) =>
      _$HeartbeatEventFromJson(json);

  final int eventId;
  final DateTime occurredAt;
  @JsonKey(unknownEnumValue: MonitorStatus.unknown)
  final MonitorStatus status;
  final String? errorSummary;
}
