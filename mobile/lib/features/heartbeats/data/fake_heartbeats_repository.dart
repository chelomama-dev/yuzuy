import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeat_models.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeats_repository.dart';

/// In-memory data for `--dart-define=DEMO=true`, shaped like the API responses.
class FakeHeartbeatsRepository implements HeartbeatsRepository {
  FakeHeartbeatsRepository({
    DateTime Function()? clock,
    this.latency = Duration.zero,
  }) : _clock = clock ?? DateTime.now {
    _seed();
  }

  final DateTime Function() _clock;
  final Duration latency;

  final _byTeam = <String, List<_Record>>{};
  var _nextHeartbeat = 2;
  var _nextToken = 0;

  DateTime get _now => _clock().toUtc();

  Future<void> _delay() async {
    if (latency > Duration.zero) await Future<void>.delayed(latency);
  }

  void _seed() {
    final now = _now;
    HeartbeatEvent up(int id, Duration ago) => HeartbeatEvent(
      eventId: id,
      occurredAt: now.subtract(ago),
      status: MonitorStatus.up,
      errorSummary: null,
    );
    _byTeam[DemoIds.coreTeam] = [
      _Record(
        monitorId: DemoIds.backupHeartbeat,
        projectId: DemoIds.productionProject,
        name: 'Backup nocturno',
        periodSeconds: 86400,
        graceSeconds: 1800,
        createdAt: now.subtract(const Duration(days: 20)),
        pingPath: '/hb/demo-backup-token',
        events: [
          for (var i = 0; i < 3; i++) up(803 - i, Duration(hours: 9 + 24 * i)),
        ],
      ),
      _Record(
        monitorId: DemoIds.invoicesHeartbeat,
        projectId: null,
        name: 'Sincronización de facturas',
        periodSeconds: 3600,
        graceSeconds: 300,
        createdAt: now.subtract(const Duration(days: 12)),
        pingPath: '/hb/demo-invoices-token',
        events: [
          HeartbeatEvent(
            eventId: 812,
            occurredAt: now.subtract(const Duration(minutes: 35)),
            status: MonitorStatus.down,
            errorSummary: 'No ping arrived in time.',
          ),
          up(811, const Duration(minutes: 100)),
        ],
      ),
    ];
  }

  /// What the API does to the heartbeats of a deleted project.
  void unassignProject(String teamId, String projectId) {
    for (final record in _byTeam[teamId] ?? const <_Record>[]) {
      if (record.projectId == projectId) record.projectId = null;
    }
  }

  _Record _find(String teamId, String monitorId) =>
      (_byTeam[teamId] ?? const <_Record>[]).firstWhere(
        (record) => record.monitorId == monitorId,
        orElse: () => throw const ApiException(statusCode: 404),
      );

  @override
  Future<List<HeartbeatSummary>> listHeartbeats(String teamId) async {
    await _delay();
    return [
      for (final record in _byTeam[teamId] ?? const <_Record>[])
        record.toDetail(),
    ];
  }

  @override
  Future<HeartbeatDetail> getHeartbeat(String teamId, String monitorId) async {
    await _delay();
    return _find(teamId, monitorId).toDetail();
  }

  @override
  Future<HeartbeatDetail> createHeartbeat(
    String teamId,
    HeartbeatDraft draft,
  ) async {
    await _delay();
    final record = _Record(
      monitorId: 'demo-heartbeat-${++_nextHeartbeat}',
      projectId: draft.projectId,
      name: draft.name,
      periodSeconds: draft.periodSeconds,
      graceSeconds: draft.graceSeconds,
      createdAt: _now,
      pingPath: _newPingPath(),
      events: [],
    );
    (_byTeam[teamId] ??= []).add(record);
    return record.toDetail();
  }

  @override
  Future<HeartbeatDetail> updateHeartbeat(
    String teamId,
    String monitorId,
    HeartbeatDraft draft,
  ) async {
    await _delay();
    final record = _find(teamId, monitorId)
      ..projectId = draft.projectId
      ..name = draft.name
      ..periodSeconds = draft.periodSeconds
      ..graceSeconds = draft.graceSeconds;
    return record.toDetail();
  }

  @override
  Future<HeartbeatDetail> setPaused(
    String teamId,
    String monitorId, {
    required bool isPaused,
  }) async {
    await _delay();
    final record = _find(teamId, monitorId)..isPaused = isPaused;
    return record.toDetail();
  }

  @override
  Future<HeartbeatDetail> rotateToken(String teamId, String monitorId) async {
    await _delay();
    final record = _find(teamId, monitorId)..pingPath = _newPingPath();
    return record.toDetail();
  }

  @override
  Future<void> deleteHeartbeat(String teamId, String monitorId) async {
    await _delay();
    _byTeam[teamId]!.remove(_find(teamId, monitorId));
  }

  @override
  Future<List<HeartbeatEvent>> listEvents(
    String teamId,
    String monitorId, {
    int limit = 50,
  }) async {
    await _delay();
    return _find(teamId, monitorId).events.take(limit).toList();
  }

  String _newPingPath() => '/hb/demo-token-${++_nextToken}';
}

class _Record {
  _Record({
    required this.monitorId,
    required this.projectId,
    required this.name,
    required this.periodSeconds,
    required this.graceSeconds,
    required this.createdAt,
    required this.pingPath,
    required this.events,
  });

  final String monitorId;
  String? projectId;
  String name;
  int periodSeconds;
  int graceSeconds;
  var isPaused = false;
  final DateTime createdAt;
  String pingPath;

  /// Newest first.
  final List<HeartbeatEvent> events;

  HeartbeatDetail toDetail() {
    final status = isPaused
        ? MonitorStatus.paused
        : events.firstOrNull?.status ?? MonitorStatus.pending;
    final lastPingAt = events
        .where((event) => event.status == MonitorStatus.up)
        .firstOrNull
        ?.occurredAt;
    return HeartbeatDetail(
      monitorId: monitorId,
      projectId: projectId,
      name: name,
      periodSeconds: periodSeconds,
      graceSeconds: graceSeconds,
      status: status,
      isPaused: isPaused,
      lastPingAt: lastPingAt,
      nextPingDueAt: status == MonitorStatus.up
          ? lastPingAt?.add(Duration(seconds: periodSeconds + graceSeconds))
          : null,
      createdAt: createdAt,
      pingPath: pingPath,
    );
  }
}
