import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/monitors/data/http_monitors_repository.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

import '../../../support/contract_examples.dart';
import '../../../support/fake_http_adapter.dart';

void main() {
  late FakeHttpAdapter adapter;
  late HttpMonitorsRepository repository;
  const base = '/api/teams/$teamId/monitors';

  setUp(() {
    adapter = FakeHttpAdapter();
    repository = HttpMonitorsRepository(fakeApiClient(adapter));
  });

  test('listMonitors parses and sends no filters by default', () async {
    adapter.json = {
      'monitors': [monitorSummaryJson],
    };

    final monitors = await repository.listMonitors(teamId);

    expect(adapter.last.uri.toString(), 'http://api.test$base');
    expect(monitors.single.status, MonitorStatus.up);
    expect(monitors.single.uptime24hPercent, 99.9);
    expect(monitors.single.lastCheckedAt, DateTime.utc(2026, 11, 30, 18));
  });

  test('listMonitors sends the project and status filters', () async {
    adapter.json = {'monitors': <Object>[]};

    await repository.listMonitors(
      teamId,
      projectId: projectId,
      status: MonitorStatus.down,
    );

    expect(adapter.last.uri.queryParameters, {
      'projectId': projectId,
      'status': 'down',
    });
  });

  test('tolerates nullable fields and unknown values', () async {
    adapter.json = {
      'monitors': [
        {
          ...monitorSummaryJson,
          'projectId': null,
          'lastCheckedAt': null,
          'lastTotalMs': null,
          'uptime24hPercent': null,
          'sslDaysRemaining': null,
          'status': 'flapping',
          'brandNewField': true,
        },
      ],
    };

    final monitor = (await repository.listMonitors(teamId)).single;

    expect(monitor.status, MonitorStatus.unknown);
    expect(monitor.lastTotalMs, isNull);
  });

  test('getMonitor parses the detail example', () async {
    adapter.json = monitorDetailJson;

    final monitor = await repository.getMonitor(teamId, monitorId);

    expect(adapter.last.path, '$base/$monitorId');
    expect(monitor.headerNames, ['Authorization']);
    expect(monitor.hasBody, isFalse);
    expect(monitor.blockedInSpainBy, ['Movistar', 'DIGI']);
    expect(monitor.assertions.single.type, AssertionType.statusCode);
    expect(monitor.assertions.single.op, AssertionOperator.equals);
  });

  test('getMonitor works with an API that predates the Spain blocks', () async {
    adapter.json = {...monitorDetailJson}..remove('blockedInSpainBy');

    final monitor = await repository.getMonitor(teamId, monitorId);

    expect(monitor.blockedInSpainBy, isNull);
    expect(monitor.isBlockedInSpain, isFalse);
  });

  test('createMonitor sends the contract request shape', () async {
    adapter
      ..status = 201
      ..json = monitorDetailJson;

    await repository.createMonitor(
      teamId,
      const MonitorDraft(
        projectId: projectId,
        name: 'API Pagos /health',
        url: 'https://api.example.com/health',
        httpMethod: 'GET',
        headers: {'Authorization': 'Bearer secret-token'},
        body: null,
        intervalSeconds: 300,
        timeoutMs: 10000,
        assertions: [
          Assertion(
            type: AssertionType.maxLatencyMs,
            op: AssertionOperator.lessThanOrEqual,
            expectedValue: '500',
            severity: AssertionSeverity.degraded,
          ),
        ],
      ),
    );

    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, base);
    expect(adapter.lastBody, {
      'projectId': projectId,
      'name': 'API Pagos /health',
      'url': 'https://api.example.com/health',
      'httpMethod': 'GET',
      'headers': {'Authorization': 'Bearer secret-token'},
      'body': null,
      'intervalSeconds': 300,
      'timeoutMs': 10000,
      'assertions': [
        {
          'type': 'maxLatencyMs',
          'target': null,
          'operator': 'lessThanOrEqual',
          'expectedValue': '500',
          'severity': 'degraded',
        },
      ],
    });
  });

  test('updateMonitor PATCHes only the changed fields', () async {
    adapter.json = monitorDetailJson;

    await repository.updateMonitor(teamId, monitorId, MonitorPatch.pause(true));

    expect(adapter.last.method, 'PATCH');
    expect(adapter.last.path, '$base/$monitorId');
    expect(adapter.lastBody, {'isPaused': true});
  });

  test('deleteMonitor, checkNow and listChecks use their routes', () async {
    adapter.status = 204;
    await repository.deleteMonitor(teamId, monitorId);
    expect(adapter.last.method, 'DELETE');
    expect(adapter.last.path, '$base/$monitorId');

    adapter
      ..status = 200
      ..json = checkJson;
    final check = await repository.checkNow(teamId, monitorId);
    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, '$base/$monitorId/check-now');
    expect(check.ttfbMs, 68);
    expect(check.errorSummary, isNull);

    adapter.json = {
      'checks': [checkJson],
    };
    final checks = await repository.listChecks(teamId, monitorId, limit: 40);
    expect(adapter.last.path, '$base/$monitorId/checks');
    expect(adapter.last.uri.queryParameters, {'limit': '40'});
    expect(checks.single.checkResultId, 1042);
  });
}
