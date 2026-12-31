import 'package:json_annotation/json_annotation.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/core/models/monitored.dart';

part 'monitor_models.g.dart';

enum AssertionType {
  statusCode,
  jsonPath,
  regex,
  header,
  maxLatencyMs,
  minSslDays,
}

enum AssertionOperator {
  equals,
  notEquals,
  contains,
  matches,
  lessThanOrEqual,
  greaterThanOrEqual,
  exists,
}

enum AssertionSeverity { degraded, down }

const httpMethods = ['GET', 'POST', 'PUT', 'PATCH', 'DELETE', 'HEAD'];

@JsonSerializable()
class Assertion {
  const Assertion({
    this.assertionId,
    required this.type,
    this.target,
    required this.op,
    this.expectedValue,
    required this.severity,
  });

  factory Assertion.fromJson(Map<String, dynamic> json) =>
      _$AssertionFromJson(json);

  /// Assigned by the server; absent in requests.
  @JsonKey(includeIfNull: false)
  final String? assertionId;
  final AssertionType type;
  final String? target;
  @JsonKey(name: 'operator')
  final AssertionOperator op;
  final String? expectedValue;
  final AssertionSeverity severity;

  Map<String, dynamic> toJson() => _$AssertionToJson(this);

  /// Whether both describe the same rule, ignoring server identifiers.
  bool sameRuleAs(Assertion other) =>
      type == other.type &&
      target == other.target &&
      op == other.op &&
      expectedValue == other.expectedValue &&
      severity == other.severity;
}

/// A monitor as listed by `GET /api/teams/{teamId}/monitors`.
@JsonSerializable(createToJson: false)
class MonitorSummary implements Monitored {
  const MonitorSummary({
    required this.monitorId,
    required this.projectId,
    required this.name,
    required this.url,
    required this.httpMethod,
    required this.intervalSeconds,
    required this.timeoutMs,
    required this.status,
    required this.isPaused,
    required this.lastCheckedAt,
    required this.lastTotalMs,
    required this.uptime24hPercent,
    required this.sslDaysRemaining,
    required this.createdAt,
    this.blockedInSpainBy,
  });

  factory MonitorSummary.fromJson(Map<String, dynamic> json) =>
      _$MonitorSummaryFromJson(json);

  @override
  final String monitorId;
  @override
  final String? projectId;
  @override
  final String name;
  final String url;
  final String httpMethod;
  final int intervalSeconds;
  final int timeoutMs;
  @override
  @JsonKey(unknownEnumValue: MonitorStatus.unknown)
  final MonitorStatus status;
  final bool isPaused;
  final DateTime? lastCheckedAt;
  final int? lastTotalMs;
  final double? uptime24hPercent;
  final int? sslDaysRemaining;
  final DateTime createdAt;

  /// Spanish operators blocking its address: empty when none does, `null`
  /// when unknown.
  final List<String>? blockedInSpainBy;

  bool get isBlockedInSpain => blockedInSpainBy?.isNotEmpty ?? false;
}

/// A monitor with its configuration. Secret values are never returned.
@JsonSerializable(createToJson: false)
class MonitorDetail extends MonitorSummary {
  const MonitorDetail({
    required super.monitorId,
    required super.projectId,
    required super.name,
    required super.url,
    required super.httpMethod,
    required super.intervalSeconds,
    required super.timeoutMs,
    required super.status,
    required super.isPaused,
    required super.lastCheckedAt,
    required super.lastTotalMs,
    required super.uptime24hPercent,
    required super.sslDaysRemaining,
    required super.createdAt,
    super.blockedInSpainBy,
    required this.headerNames,
    required this.hasBody,
    required this.sslIssuer,
    required this.sslExpiresAt,
    required this.assertions,
  });

  factory MonitorDetail.fromJson(Map<String, dynamic> json) =>
      _$MonitorDetailFromJson(json);

  final List<String> headerNames;
  final bool hasBody;
  final String? sslIssuer;
  final DateTime? sslExpiresAt;
  final List<Assertion> assertions;
}

/// Request body of `POST /api/teams/{teamId}/monitors`.
@JsonSerializable(createFactory: false, explicitToJson: true)
class MonitorDraft {
  const MonitorDraft({
    required this.projectId,
    required this.name,
    required this.url,
    required this.httpMethod,
    required this.headers,
    required this.body,
    required this.intervalSeconds,
    required this.timeoutMs,
    required this.assertions,
  });

  final String? projectId;
  final String name;
  final String url;
  final String httpMethod;
  final Map<String, String>? headers;
  final String? body;
  final int intervalSeconds;
  final int timeoutMs;
  final List<Assertion> assertions;

  Map<String, dynamic> toJson() => _$MonitorDraftToJson(this);
}

/// Request body of `PATCH`: only the keys present are changed.
class MonitorPatch {
  const MonitorPatch._(this._changes);

  factory MonitorPatch.pause(bool isPaused) =>
      MonitorPatch._({'isPaused': isPaused});

  /// The changes that turn [original] into [edited].
  ///
  /// Headers and body are write-only, so the stored values are kept unless
  /// [replaceHeaders] or [replaceBody] say otherwise.
  factory MonitorPatch.diff(
    MonitorDetail original,
    MonitorDraft edited, {
    bool replaceHeaders = false,
    bool replaceBody = false,
  }) {
    final assertionsChanged =
        original.assertions.length != edited.assertions.length ||
        Iterable<int>.generate(
          original.assertions.length,
        ).any((i) => !original.assertions[i].sameRuleAs(edited.assertions[i]));

    return MonitorPatch._({
      if (edited.projectId != original.projectId) 'projectId': edited.projectId,
      if (edited.name != original.name) 'name': edited.name,
      if (edited.url != original.url) 'url': edited.url,
      if (edited.httpMethod != original.httpMethod)
        'httpMethod': edited.httpMethod,
      if (replaceHeaders) 'headers': edited.headers ?? <String, String>{},
      if (replaceBody) 'body': edited.body,
      if (edited.intervalSeconds != original.intervalSeconds)
        'intervalSeconds': edited.intervalSeconds,
      if (edited.timeoutMs != original.timeoutMs) 'timeoutMs': edited.timeoutMs,
      if (assertionsChanged)
        'assertions': [for (final a in edited.assertions) a.toJson()],
    });
  }

  final Map<String, Object?> _changes;

  bool get isEmpty => _changes.isEmpty;

  Map<String, Object?> toJson() => Map.unmodifiable(_changes);
}

@JsonSerializable(createToJson: false)
class CheckResult {
  const CheckResult({
    required this.checkResultId,
    required this.monitorId,
    required this.executedAt,
    required this.status,
    required this.httpStatusCode,
    required this.dnsMs,
    required this.tcpMs,
    required this.tlsMs,
    required this.ttfbMs,
    required this.totalMs,
    required this.sslDaysRemaining,
    required this.errorSummary,
  });

  factory CheckResult.fromJson(Map<String, dynamic> json) =>
      _$CheckResultFromJson(json);

  final int checkResultId;
  final String monitorId;
  final DateTime executedAt;
  @JsonKey(unknownEnumValue: MonitorStatus.unknown)
  final MonitorStatus status;
  final int? httpStatusCode;
  final int? dnsMs;
  final int? tcpMs;
  final int? tlsMs;
  final int? ttfbMs;
  final int totalMs;
  final int? sslDaysRemaining;
  final String? errorSummary;
}

@JsonSerializable(createToJson: false)
class Project {
  const Project({
    required this.projectId,
    required this.name,
    required this.monitorCount,
    this.heartbeatCount = 0,
    required this.createdAt,
  });

  factory Project.fromJson(Map<String, dynamic> json) =>
      _$ProjectFromJson(json);

  final String projectId;
  final String name;

  /// HTTP monitors only.
  final int monitorCount;
  final int heartbeatCount;
  final DateTime createdAt;
}
