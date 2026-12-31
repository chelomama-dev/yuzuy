import 'dart:math';

import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/core/utils/is_new_server.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/data/monitors_repository.dart';
import 'package:yuzuy/core/demo/demo_texts.dart';

/// In-memory data for `--dart-define=DEMO=true`, shaped like the API responses.
class FakeMonitorsRepository implements MonitorsRepository {
  FakeMonitorsRepository({
    DateTime Function()? clock,
    this.latency = Duration.zero,
    this.texts = englishDemoTexts,
  }) : _clock = clock ?? DateTime.now {
    _seed();
  }

  final DateTime Function() _clock;
  final Duration latency;
  final DemoTexts texts;

  /// Free-plan cap, paused monitors included.
  static const maxMonitorsPerTeam = 20;

  /// On-demand checks per user per UTC day.
  static const maxManualChecksPerDay = 10;

  final _byTeam = <String, List<_Record>>{};
  var _nextCheckId = 1000;
  var _nextMonitor = 0;
  var _nextAssertion = 0;
  DateTime? _manualChecksDay;
  var _manualChecksUsed = 0;

  DateTime get _now => _clock().toUtc();

  Future<void> _delay() async {
    if (latency > Duration.zero) await Future<void>.delayed(latency);
  }

  /// What the API does to the monitors of a deleted project.
  void unassignProject(String teamId, String projectId) {
    for (final record in _byTeam[teamId] ?? const <_Record>[]) {
      if (record.projectId == projectId) record.projectId = null;
    }
  }

  @override
  Future<List<MonitorSummary>> listMonitors(
    String teamId, {
    String? projectId,
    MonitorStatus? status,
  }) async {
    await _delay();
    return [
      for (final record in _byTeam[teamId] ?? const <_Record>[])
        if ((projectId == null || record.projectId == projectId) &&
            (status == null || record.status == status))
          record.toDetail(),
    ];
  }

  @override
  Future<MonitorDetail> getMonitor(String teamId, String monitorId) async {
    await _delay();
    return _find(teamId, monitorId).toDetail();
  }

  @override
  Future<MonitorDetail> createMonitor(String teamId, MonitorDraft draft) async {
    await _delay();
    _validate(draft.name, draft.url, draft.intervalSeconds);
    if ((_byTeam[teamId]?.length ?? 0) >= maxMonitorsPerTeam) {
      throw ApiException(
        statusCode: 409,
        detail: texts().demoMonitorLimit(maxMonitorsPerTeam),
      );
    }
    final record = _Record(
      monitorId: 'demo-monitor-${++_nextMonitor}',
      projectId: draft.projectId,
      name: draft.name,
      url: draft.url,
      httpMethod: draft.httpMethod,
      intervalSeconds: draft.intervalSeconds,
      timeoutMs: draft.timeoutMs,
      createdAt: _now,
      headerNames: [...?draft.headers?.keys],
      hasBody: draft.body != null,
      assertions: _identified(draft.assertions),
    );
    (_byTeam[teamId] ??= []).add(record);
    return record.toDetail();
  }

  @override
  Future<MonitorDetail> updateMonitor(
    String teamId,
    String monitorId,
    MonitorPatch patch,
  ) async {
    await _delay();
    final record = _find(teamId, monitorId);
    final changes = patch.toJson();
    _validate(
      changes['name'] as String? ?? record.name,
      changes['url'] as String? ?? record.url,
      changes['intervalSeconds'] as int? ?? record.intervalSeconds,
    );

    for (final MapEntry(:key, :value) in changes.entries) {
      switch (key) {
        case 'projectId':
          record.projectId = value as String?;
        case 'name':
          record.name = value! as String;
        case 'url':
          final url = value! as String;
          // Headers and body sent in the same patch come later in the map.
          if (isNewServer(record.url, url)) {
            record
              ..headerNames = []
              ..hasBody = false;
          }
          record.url = url;
        case 'httpMethod':
          record.httpMethod = value! as String;
        case 'headers':
          record.headerNames = [...(value! as Map<String, String>).keys];
        case 'body':
          record.hasBody = value != null;
        case 'intervalSeconds':
          record.intervalSeconds = value! as int;
        case 'timeoutMs':
          record.timeoutMs = value! as int;
        case 'isPaused':
          record.isPaused = value! as bool;
        case 'assertions':
          record.assertions = _identified([
            for (final json in value! as List<dynamic>)
              Assertion.fromJson(json as Map<String, dynamic>),
          ]);
      }
    }
    return record.toDetail();
  }

  @override
  Future<void> deleteMonitor(String teamId, String monitorId) async {
    await _delay();
    final record = _find(teamId, monitorId);
    _byTeam[teamId]!.remove(record);
  }

  @override
  Future<CheckResult> checkNow(String teamId, String monitorId) async {
    await _delay();
    final record = _find(teamId, monitorId);
    final now = _now;
    final today = DateTime.utc(now.year, now.month, now.day);
    if (_manualChecksDay != today) {
      _manualChecksDay = today;
      _manualChecksUsed = 0;
    }
    if (_manualChecksUsed >= maxManualChecksPerDay) {
      throw ApiException(
        statusCode: 429,
        detail: texts().demoManualCheckLimit(maxManualChecksPerDay),
      );
    }
    _manualChecksUsed++;
    final result = _check(record, now, Random(_nextCheckId));
    record.checks.insert(0, result);
    return result;
  }

  @override
  Future<List<CheckResult>> listChecks(
    String teamId,
    String monitorId, {
    int limit = 50,
  }) async {
    await _delay();
    return _find(teamId, monitorId).checks.take(limit).toList();
  }

  _Record _find(String teamId, String monitorId) {
    for (final record in _byTeam[teamId] ?? const <_Record>[]) {
      if (record.monitorId == monitorId) return record;
    }
    throw const ApiException(statusCode: 404);
  }

  void _validate(String name, String url, int intervalSeconds) {
    final uri = Uri.tryParse(url);
    final errors = {
      if (name.trim().isEmpty || name.length > 120)
        'name': ['Name must be 1-120 characters.'],
      if (uri == null ||
          !(uri.isScheme('http') || uri.isScheme('https')) ||
          uri.host.isEmpty)
        'url': ['Must be an absolute http or https URL.'],
      if (intervalSeconds < 300 || intervalSeconds > 86400)
        'intervalSeconds': ['Interval must be between 300 and 86400 seconds.'],
    };
    if (errors.isNotEmpty) {
      throw ApiException(statusCode: 400, errors: errors);
    }
  }

  List<Assertion> _identified(List<Assertion> assertions) => [
    for (final a in assertions)
      Assertion(
        assertionId: a.assertionId ?? 'demo-assertion-${++_nextAssertion}',
        type: a.type,
        target: a.target,
        op: a.op,
        expectedValue: a.expectedValue,
        severity: a.severity,
      ),
  ];

  /// Simulates one run of the check engine for [record].
  CheckResult _check(_Record record, DateTime at, Random random) {
    final health = record.health;
    int jitter(int base) => base + random.nextInt(base ~/ 4 + 2);

    final secure = record.url.startsWith('https://');
    final dns = jitter(10);
    final tcp = jitter(16);
    final tls = secure ? jitter(30) : null;
    final ttfb = jitter(
      health == MonitorStatus.degraded ? 980 : record.baseTtfbMs,
    );
    final down = health == MonitorStatus.down;

    return CheckResult(
      checkResultId: _nextCheckId++,
      monitorId: record.monitorId,
      executedAt: at,
      status: health,
      httpStatusCode: down ? 503 : 200,
      dnsMs: dns,
      tcpMs: tcp,
      tlsMs: tls,
      ttfbMs: ttfb,
      totalMs: dns + tcp + (tls ?? 0) + ttfb + jitter(8),
      sslDaysRemaining: record.sslDays,
      errorSummary: switch (health) {
        MonitorStatus.down => 'HTTP status was 503, expected 200.',
        MonitorStatus.degraded =>
          'MaxLatencyMs LessThan 500 failed: the actual value was 642.',
        _ => null,
      },
    );
  }

  void _seed() {
    void add(
      String teamId, {
      required String name,
      required String url,
      String method = 'GET',
      String? projectId,
      MonitorStatus health = MonitorStatus.up,
      bool paused = false,
      int interval = 300,
      int baseTtfbMs = 60,
      int? sslDays = 45,
      double uptime = 100,
      List<String> headerNames = const [],
      bool hasBody = false,
      List<Assertion> extra = const [],
      List<String> blockedInSpainBy = const [],
    }) {
      final record = _Record(
        monitorId: 'demo-monitor-${++_nextMonitor}',
        projectId: projectId,
        name: name,
        url: url,
        httpMethod: method,
        intervalSeconds: interval,
        timeoutMs: 10000,
        createdAt: _now.subtract(const Duration(days: 20)),
        headerNames: headerNames,
        hasBody: hasBody,
        assertions: _identified([
          const Assertion(
            type: AssertionType.statusCode,
            op: AssertionOperator.equals,
            expectedValue: '200',
            severity: AssertionSeverity.down,
          ),
          ...extra,
        ]),
      );
      record
        ..isPaused = paused
        ..sslDays = sslDays
        ..sslIssuer = "CN=R11, O=Let's Encrypt, C=US"
        ..uptime = uptime
        ..blockedInSpainBy = blockedInSpainBy
        ..baseTtfbMs = baseTtfbMs;

      // Oldest first, so check ids grow with time. An unhealthy monitor was
      // fine until a few checks ago.
      final random = Random(_nextMonitor);
      for (var age = 39; age >= 0; age--) {
        final recent = age < (health == MonitorStatus.down ? 4 : 9);
        record.health = recent ? health : MonitorStatus.up;
        record.checks.insert(
          0,
          _check(
            record,
            _now.subtract(Duration(seconds: age * interval + 20)),
            random,
          ),
        );
      }
      record.health = health;
      (_byTeam[teamId] ??= []).add(record);
    }

    const latencyLimit = Assertion(
      type: AssertionType.maxLatencyMs,
      op: AssertionOperator.lessThanOrEqual,
      expectedValue: '500',
      severity: AssertionSeverity.degraded,
    );

    add(
      DemoIds.coreTeam,
      name: 'API Pagos /health',
      url: 'https://api.example.com/health',
      projectId: DemoIds.paymentsProject,
      uptime: 99.98,
      headerNames: ['Authorization'],
      extra: const [
        Assertion(
          type: AssertionType.jsonPath,
          target: r'$.status',
          op: AssertionOperator.equals,
          expectedValue: 'ok',
          severity: AssertionSeverity.down,
        ),
        latencyLimit,
      ],
    );
    add(
      DemoIds.coreTeam,
      name: 'Webhook de cobros',
      url: 'https://hooks.example.com/payments',
      method: 'POST',
      projectId: DemoIds.paymentsProject,
      health: MonitorStatus.down,
      uptime: 91.4,
      headerNames: ['X-API-Key', 'Content-Type'],
      hasBody: true,
    );
    add(
      DemoIds.coreTeam,
      name: 'API Usuarios',
      url: 'https://api.example.com/v2/users?limit=1',
      projectId: DemoIds.productionProject,
      health: MonitorStatus.degraded,
      uptime: 99.2,
      extra: const [latencyLimit],
    );
    add(
      DemoIds.coreTeam,
      name: 'Web pública',
      url: 'https://www.example.com',
      projectId: DemoIds.productionProject,
      interval: 300,
      baseTtfbMs: 120,
      sslDays: 9,
      blockedInSpainBy: const ['Movistar', 'DIGI'],
      uptime: 100,
      extra: const [
        Assertion(
          type: AssertionType.minSslDays,
          op: AssertionOperator.greaterThanOrEqual,
          expectedValue: '14',
          severity: AssertionSeverity.degraded,
        ),
      ],
    );
    add(
      DemoIds.coreTeam,
      name: 'Auth · emisión de token',
      url: 'https://auth.example.com/oauth/token',
      method: 'POST',
      projectId: DemoIds.productionProject,
      baseTtfbMs: 95,
      uptime: 99.95,
      hasBody: true,
    );
    add(
      DemoIds.coreTeam,
      name: 'Informes nocturnos (staging)',
      url: 'https://staging.example.com/jobs/reports',
      projectId: DemoIds.stagingProject,
      paused: true,
      interval: 3600,
      uptime: 98.7,
    );
    add(
      DemoIds.webTeam,
      name: 'Landing',
      url: 'https://landing.example.com',
      interval: 300,
      uptime: 99.99,
    );
    add(
      DemoIds.stagingTeam,
      name: 'Staging /alive',
      url: 'https://staging.example.com/alive',
      uptime: 97.3,
    );
  }
}

class _Record {
  _Record({
    required this.monitorId,
    required this.projectId,
    required this.name,
    required this.url,
    required this.httpMethod,
    required this.intervalSeconds,
    required this.timeoutMs,
    required this.createdAt,
    required this.headerNames,
    required this.hasBody,
    required this.assertions,
  });

  final String monitorId;
  final DateTime createdAt;
  final checks = <CheckResult>[];
  String? projectId;
  String name;
  String url;
  String httpMethod;
  int intervalSeconds;
  int timeoutMs;
  List<String> headerNames;
  bool hasBody;
  List<Assertion> assertions;
  bool isPaused = false;

  /// What the next simulated check will report.
  MonitorStatus health = MonitorStatus.up;
  int baseTtfbMs = 60;
  int? sslDays;
  String? sslIssuer;
  double? uptime;
  List<String>? blockedInSpainBy;

  MonitorStatus get status {
    if (isPaused) return MonitorStatus.paused;
    return checks.isEmpty ? MonitorStatus.pending : checks.first.status;
  }

  MonitorDetail toDetail() {
    final last = checks.isEmpty ? null : checks.first;
    final secure = url.startsWith('https://');
    final days = secure ? sslDays : null;
    return MonitorDetail(
      monitorId: monitorId,
      projectId: projectId,
      name: name,
      url: url,
      httpMethod: httpMethod,
      intervalSeconds: intervalSeconds,
      timeoutMs: timeoutMs,
      status: status,
      isPaused: isPaused,
      lastCheckedAt: last?.executedAt,
      lastTotalMs: last?.totalMs,
      uptime24hPercent: uptime,
      sslDaysRemaining: days,
      createdAt: createdAt,
      blockedInSpainBy: blockedInSpainBy,
      headerNames: List.of(headerNames),
      hasBody: hasBody,
      sslIssuer: days == null ? null : sslIssuer,
      sslExpiresAt: days == null || last == null
          ? null
          : last.executedAt.add(Duration(days: days)),
      assertions: List.of(assertions),
    );
  }
}
