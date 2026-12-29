import 'package:json_annotation/json_annotation.dart';

part 'incident_models.g.dart';

enum IncidentStatus { open, resolved }

enum IncidentSeverity { down, degraded }

/// What failed: a URL that Yuzuy checks, or a job that calls it.
enum MonitorKind { http, heartbeat }

/// Team member who acknowledged an incident.
@JsonSerializable(createToJson: false)
class AcknowledgedBy {
  const AcknowledgedBy({required this.userId, required this.displayName});

  factory AcknowledgedBy.fromJson(Map<String, dynamic> json) =>
      _$AcknowledgedByFromJson(json);

  final String userId;
  final String? displayName;
}

/// Bounded HTTP response snapshot stored on an incident for diffing.
@JsonSerializable(createToJson: false)
class ResponseSnapshot {
  const ResponseSnapshot({
    required this.capturedAt,
    required this.httpStatusCode,
    required this.headers,
    required this.body,
    required this.bodyTruncated,
  });

  factory ResponseSnapshot.fromJson(Map<String, dynamic> json) =>
      _$ResponseSnapshotFromJson(json);

  final DateTime capturedAt;
  final int? httpStatusCode;
  @JsonKey(defaultValue: <String, String>{})
  final Map<String, String> headers;
  @JsonKey(defaultValue: '')
  final String body;
  @JsonKey(defaultValue: false)
  final bool bodyTruncated;
}

/// An incident as listed by `GET /api/teams/{teamId}/incidents`.
@JsonSerializable(createToJson: false)
class IncidentSummary {
  const IncidentSummary({
    required this.incidentId,
    required this.monitorId,
    required this.monitorName,
    this.monitorKind = MonitorKind.http,
    required this.status,
    required this.severity,
    required this.errorSummary,
    required this.startedAt,
    required this.resolvedAt,
    required this.acknowledgedAt,
    required this.acknowledgedBy,
  });

  factory IncidentSummary.fromJson(Map<String, dynamic> json) =>
      _$IncidentSummaryFromJson(json);

  final String incidentId;
  final String monitorId;
  final String monitorName;
  @JsonKey(unknownEnumValue: MonitorKind.http)
  final MonitorKind monitorKind;
  @JsonKey(unknownEnumValue: IncidentStatus.open)
  final IncidentStatus status;
  @JsonKey(unknownEnumValue: IncidentSeverity.down)
  final IncidentSeverity severity;
  final String? errorSummary;
  final DateTime startedAt;
  final DateTime? resolvedAt;
  final DateTime? acknowledgedAt;
  final AcknowledgedBy? acknowledgedBy;

  bool get isOpen => status == IncidentStatus.open;

  bool get isAcknowledged => acknowledgedAt != null;
}

/// Full incident detail with response snapshots for diffing.
@JsonSerializable(createToJson: false)
class IncidentDetail extends IncidentSummary {
  const IncidentDetail({
    required super.incidentId,
    required super.monitorId,
    required super.monitorName,
    super.monitorKind,
    required super.status,
    required super.severity,
    required super.errorSummary,
    required super.startedAt,
    required super.resolvedAt,
    required super.acknowledgedAt,
    required super.acknowledgedBy,
    required this.monitorUrl,
    required this.lastOkSnapshot,
    required this.failureSnapshot,
  });

  factory IncidentDetail.fromJson(Map<String, dynamic> json) =>
      _$IncidentDetailFromJson(json);

  /// Empty for a heartbeat.
  final String monitorUrl;
  final ResponseSnapshot? lastOkSnapshot;
  final ResponseSnapshot? failureSnapshot;
}
