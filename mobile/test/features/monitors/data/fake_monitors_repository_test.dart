import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/heartbeats/data/fake_heartbeats_repository.dart';
import 'package:yuzuy/features/monitors/data/fake_monitors_repository.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/data/projects_repository.dart';

void main() {
  final now = DateTime.utc(2026, 11, 30, 18);
  const team = DemoIds.coreTeam;
  late FakeMonitorsRepository repository;

  setUp(() {
    repository = FakeMonitorsRepository(clock: () => now);
  });

  Matcher throwsStatus(int status) => throwsA(
    isA<ApiException>().having((e) => e.statusCode, 'statusCode', status),
  );

  const draft = MonitorDraft(
    projectId: null,
    name: 'Nuevo',
    url: 'https://api.example.com/new',
    httpMethod: 'POST',
    headers: {'Authorization': 'Bearer x', 'Accept': '*/*'},
    body: '{}',
    intervalSeconds: 300,
    timeoutMs: 10000,
    assertions: [
      Assertion(
        type: AssertionType.statusCode,
        op: AssertionOperator.equals,
        expectedValue: '201',
        severity: AssertionSeverity.down,
      ),
    ],
  );

  test('seeds monitors covering every status', () async {
    final monitors = await repository.listMonitors(team);

    expect(
      monitors.map((m) => m.status).toSet(),
      containsAll([
        MonitorStatus.up,
        MonitorStatus.degraded,
        MonitorStatus.down,
        MonitorStatus.paused,
      ]),
    );
  });

  test('filters by project and status', () async {
    final down = await repository.listMonitors(
      team,
      status: MonitorStatus.down,
    );
    final production = await repository.listMonitors(
      team,
      projectId: DemoIds.productionProject,
    );

    expect(down.every((m) => m.status == MonitorStatus.down), isTrue);
    expect(
      production.every((m) => m.projectId == DemoIds.productionProject),
      isTrue,
    );
    expect(production, isNotEmpty);
  });

  test('rejects intervals under five minutes', () async {
    expect(
      repository.createMonitor(
        team,
        MonitorDraft(
          projectId: null,
          name: 'Rápido',
          url: 'https://api.example.com/fast',
          httpMethod: 'GET',
          headers: null,
          body: null,
          intervalSeconds: 60,
          timeoutMs: 10000,
          assertions: const [],
        ),
      ),
      throwsStatus(400),
    );
  });

  test('a team holds at most 20 monitors', () async {
    for (var i = 0; i < FakeMonitorsRepository.maxMonitorsPerTeam; i++) {
      await repository.createMonitor('full-team', draft);
    }

    expect(repository.createMonitor('full-team', draft), throwsStatus(409));
    expect(await repository.createMonitor('other-team', draft), isNotNull);
  });

  test('a team without data has no monitors', () async {
    expect(await repository.listMonitors('brand-new'), isEmpty);
  });

  test('create hides secret values, exposing only names', () async {
    final created = await repository.createMonitor(team, draft);

    expect(created.headerNames, ['Authorization', 'Accept']);
    expect(created.hasBody, isTrue);
    expect(created.assertions.single.assertionId, isNotNull);
    expect(created.lastCheckedAt, isNull);
    expect(
      (await repository.getMonitor(team, created.monitorId)).name,
      'Nuevo',
    );
  });

  test('pausing and resuming changes the status', () async {
    final first = (await repository.listMonitors(team))
        .firstWhere((m) => m.status == MonitorStatus.down);

    final paused = await repository.updateMonitor(
      team,
      first.monitorId,
      MonitorPatch.pause(true),
    );
    expect(paused.status, MonitorStatus.paused);
    expect(paused.isPaused, isTrue);

    final resumed = await repository.updateMonitor(
      team,
      first.monitorId,
      MonitorPatch.pause(false),
    );
    expect(resumed.status, MonitorStatus.down);
    expect(resumed.isPaused, isFalse);
  });

  test('update applies a patch and keeps untouched secrets', () async {
    final created = await repository.createMonitor(team, draft);

    final updated = await repository.updateMonitor(
      team,
      created.monitorId,
      MonitorPatch.diff(
        created,
        const MonitorDraft(
          projectId: DemoIds.productionProject,
          name: 'Renombrado',
          url: 'https://api.example.com/new',
          httpMethod: 'POST',
          headers: null,
          body: null,
          intervalSeconds: 300,
          timeoutMs: 10000,
          assertions: [],
        ),
      ),
    );

    expect(updated.name, 'Renombrado');
    expect(updated.projectId, DemoIds.productionProject);
    expect(updated.intervalSeconds, 300);
    expect(updated.assertions, isEmpty);
    expect(updated.headerNames, ['Authorization', 'Accept']);
    expect(updated.hasBody, isTrue);
  });

  test('a new server drops the secrets that are not sent again', () async {
    final created = await repository.createMonitor(team, draft);

    final updated = await repository.updateMonitor(
      team,
      created.monitorId,
      MonitorPatch.diff(
        created,
        MonitorDraft(
          projectId: draft.projectId,
          name: draft.name,
          url: 'https://other.example.com/new',
          httpMethod: draft.httpMethod,
          headers: const {'X-New': 'v'},
          body: null,
          intervalSeconds: draft.intervalSeconds,
          timeoutMs: draft.timeoutMs,
          assertions: draft.assertions,
        ),
        replaceHeaders: true,
      ),
    );

    expect(updated.headerNames, ['X-New']);
    expect(updated.hasBody, isFalse);
  });

  test('check history is newest first and limited', () async {
    final id = (await repository.listMonitors(team)).first.monitorId;

    final checks = await repository.listChecks(team, id, limit: 10);

    expect(checks, hasLength(10));
    expect(checks.first.executedAt.isAfter(checks.last.executedAt), isTrue);
  });

  test('checkNow persists the result and updates the monitor', () async {
    final created = await repository.createMonitor(team, draft);

    final result = await repository.checkNow(team, created.monitorId);
    final monitor = await repository.getMonitor(team, created.monitorId);
    final checks = await repository.listChecks(team, created.monitorId);

    expect(result.executedAt, now);
    expect(monitor.lastCheckedAt, now);
    expect(monitor.lastTotalMs, result.totalMs);
    expect(checks.single.checkResultId, result.checkResultId);
  });

  test('checkNow allows ten a day and renews the next UTC day', () async {
    var clock = now;
    repository = FakeMonitorsRepository(clock: () => clock);
    final id = (await repository.listMonitors(team)).first.monitorId;

    for (var i = 0; i < FakeMonitorsRepository.maxManualChecksPerDay; i++) {
      await repository.checkNow(team, id);
    }
    // An unknown monitor doesn't use up the allowance.
    expect(() => repository.checkNow(team, 'nope'), throwsStatus(404));
    await expectLater(repository.checkNow(team, id), throwsStatus(429));

    clock = DateTime.utc(2026, 12, 1, 0, 1);
    await repository.checkNow(team, id);
  });

  test('delete removes the monitor and unknown ids are 404', () async {
    final id = (await repository.listMonitors(team)).first.monitorId;

    await repository.deleteMonitor(team, id);

    expect(() => repository.getMonitor(team, id), throwsStatus(404));
    expect(() => repository.checkNow(team, 'nope'), throwsStatus(404));
  });

  test('projects are sorted by name and count their monitors', () async {
    final projects = await FakeProjectsRepository(
      repository,
      FakeHeartbeatsRepository(),
    ).listProjects(team);

    expect(projects.map((p) => p.name), ['Pagos', 'Producción', 'Staging']);
    for (final project in projects) {
      final monitors = await repository.listMonitors(
        team,
        projectId: project.projectId,
      );
      expect(project.monitorCount, monitors.length);
    }
    expect(projects.map((p) => p.heartbeatCount), [0, 1, 0]);
  });
}
