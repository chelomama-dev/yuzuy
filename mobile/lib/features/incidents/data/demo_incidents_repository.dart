import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/features/incidents/data/incident_models.dart';
import 'package:yuzuy/features/incidents/data/incidents_repository.dart';
import 'package:yuzuy/core/demo/demo_texts.dart';

/// In-memory incidents for `--dart-define=DEMO=true`, shaped like the API responses.
class DemoIncidentsRepository implements IncidentsRepository {
  DemoIncidentsRepository({
    DateTime Function()? clock,
    this.latency = Duration.zero,
    this.texts = englishDemoTexts,
  }) : _clock = clock ?? DateTime.now {
    _seed();
  }

  final DateTime Function() _clock;
  final Duration latency;
  final DemoTexts texts;
  final _byTeam = <String, List<_IncidentRecord>>{};

  DateTime get _now => _clock().toUtc();

  Future<void> _delay() async {
    if (latency > Duration.zero) await Future<void>.delayed(latency);
  }

  void _seed() {
    _byTeam[DemoIds.coreTeam] = [
      _IncidentRecord(
        incidentId: 'demo-incident-1',
        monitorId: 'demo-monitor-2',
        monitorName: 'Webhook de cobros',
        monitorUrl: 'https://hooks.example.com/payments',
        status: IncidentStatus.open,
        severity: IncidentSeverity.down,
        errorSummary: 'HTTP status was 503, expected 200.',
        startedAt: _now.subtract(const Duration(minutes: 4)),
        lastOkSnapshot: ResponseSnapshot(
          capturedAt: _now.subtract(const Duration(minutes: 5)),
          httpStatusCode: 200,
          headers: const {
            'content-type': 'application/json',
            'x-region': 'westeurope',
          },
          body: '{"status":"ok","db":"connected","workers":4}',
          bodyTruncated: false,
        ),
        failureSnapshot: ResponseSnapshot(
          capturedAt: _now.subtract(const Duration(minutes: 4)),
          httpStatusCode: 503,
          headers: const {
            'content-type': 'application/json',
            'retry-after': '30',
          },
          body: '{"status":"error","code":"DB_POOL_EXHAUSTED","workers":0}',
          bodyTruncated: false,
        ),
      ),
      _IncidentRecord(
        incidentId: 'demo-incident-2',
        monitorId: 'demo-monitor-3',
        monitorName: 'API Usuarios',
        monitorUrl: 'https://api.example.com/v2/users?limit=1',
        status: IncidentStatus.open,
        severity: IncidentSeverity.degraded,
        errorSummary:
            'MaxLatencyMs LessThan 500 failed: the actual value was 642.',
        startedAt: _now.subtract(const Duration(minutes: 18)),
        acknowledgedAt: _now.subtract(const Duration(minutes: 12)),
        acknowledgedBy: const AcknowledgedBy(
          userId: DemoIds.me,
          displayName: 'Ada Lovelace',
        ),
        lastOkSnapshot: ResponseSnapshot(
          capturedAt: _now.subtract(const Duration(minutes: 19)),
          httpStatusCode: 200,
          headers: const {'content-type': 'application/json', 'x-cache': 'HIT'},
          body: '{"items":[{"id":"usr_1"}],"latencyMs":120}',
          bodyTruncated: false,
        ),
        failureSnapshot: ResponseSnapshot(
          capturedAt: _now.subtract(const Duration(minutes: 18)),
          httpStatusCode: 200,
          headers: const {
            'content-type': 'application/json',
            'x-cache': 'MISS',
          },
          body: '{"items":[{"id":"usr_1"}],"latencyMs":680}',
          bodyTruncated: true,
        ),
      ),
      _IncidentRecord(
        incidentId: 'demo-incident-3',
        monitorId: 'demo-monitor-1',
        monitorName: 'API Pagos /health',
        monitorUrl: 'https://api.example.com/health',
        status: IncidentStatus.resolved,
        severity: IncidentSeverity.down,
        errorSummary: 'The request timed out after 10000 ms.',
        startedAt: _now.subtract(const Duration(hours: 6)),
        resolvedAt: _now.subtract(const Duration(hours: 5, minutes: 48)),
        acknowledgedAt: _now.subtract(const Duration(hours: 5, minutes: 55)),
        acknowledgedBy: const AcknowledgedBy(
          userId: 'u-grace',
          displayName: 'Grace Hopper',
        ),
        lastOkSnapshot: ResponseSnapshot(
          capturedAt: _now.subtract(const Duration(hours: 6, minutes: 1)),
          httpStatusCode: 200,
          headers: const {'content-type': 'application/json'},
          body: '{"status":"ok"}',
          bodyTruncated: false,
        ),
        failureSnapshot: null,
      ),
      _IncidentRecord(
        incidentId: 'demo-incident-4',
        monitorId: DemoIds.invoicesHeartbeat,
        monitorName: 'Sincronización de facturas',
        monitorKind: MonitorKind.heartbeat,
        monitorUrl: '',
        status: IncidentStatus.open,
        severity: IncidentSeverity.down,
        errorSummary: 'No ping arrived in time.',
        startedAt: _now.subtract(const Duration(minutes: 35)),
      ),
    ];
  }

  @override
  Future<List<IncidentSummary>> listIncidents(
    String teamId, {
    String? monitorId,
    IncidentStatus? status,
    int? limit,
  }) async {
    await _delay();
    final records = _byTeam[teamId];
    if (records == null) return const [];
    final filtered = [
      for (final record in records)
        if ((monitorId == null || record.monitorId == monitorId) &&
            (status == null || record.status == status))
          record.toDetail(),
    ]..sort((a, b) => b.startedAt.compareTo(a.startedAt));
    if (limit != null && filtered.length > limit) {
      return filtered.sublist(0, limit);
    }
    return filtered;
  }

  _IncidentRecord _find(String teamId, String incidentId) {
    final records = _byTeam[teamId];
    if (records != null) {
      for (final record in records) {
        if (record.incidentId == incidentId) return record;
      }
    }
    throw const ApiException(statusCode: 404);
  }

  @override
  Future<IncidentDetail> getIncident(String teamId, String incidentId) async {
    await _delay();
    return _find(teamId, incidentId).toDetail();
  }

  @override
  Future<IncidentDetail> acknowledgeIncident(
    String teamId,
    String incidentId,
  ) async {
    await _delay();
    final record = _find(teamId, incidentId);
    if (record.status == IncidentStatus.resolved) {
      throw ApiException(statusCode: 409, detail: texts().demoIncidentResolved);
    }
    if (record.acknowledgedAt == null) {
      record.acknowledgedAt = _now;
      record.acknowledgedBy = const AcknowledgedBy(
        userId: DemoIds.me,
        displayName: 'Ada Lovelace',
      );
    }
    return record.toDetail();
  }
}

class _IncidentRecord {
  _IncidentRecord({
    required this.incidentId,
    required this.monitorId,
    required this.monitorName,
    this.monitorKind = MonitorKind.http,
    required this.monitorUrl,
    required this.status,
    required this.severity,
    required this.errorSummary,
    required this.startedAt,
    this.resolvedAt,
    this.acknowledgedAt,
    this.acknowledgedBy,
    this.lastOkSnapshot,
    this.failureSnapshot,
  });

  final String incidentId;
  final String monitorId;
  final String monitorName;
  final MonitorKind monitorKind;
  final String monitorUrl;
  final IncidentStatus status;
  final IncidentSeverity severity;
  final String? errorSummary;
  final DateTime startedAt;
  final DateTime? resolvedAt;
  DateTime? acknowledgedAt;
  AcknowledgedBy? acknowledgedBy;
  final ResponseSnapshot? lastOkSnapshot;
  final ResponseSnapshot? failureSnapshot;

  IncidentDetail toDetail() => IncidentDetail(
    incidentId: incidentId,
    monitorId: monitorId,
    monitorName: monitorName,
    monitorKind: monitorKind,
    monitorUrl: monitorUrl,
    status: status,
    severity: severity,
    errorSummary: errorSummary,
    startedAt: startedAt,
    resolvedAt: resolvedAt,
    acknowledgedAt: acknowledgedAt,
    acknowledgedBy: acknowledgedBy,
    lastOkSnapshot: lastOkSnapshot,
    failureSnapshot: failureSnapshot,
  );
}
