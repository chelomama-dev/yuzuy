import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeat_models.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeats_repository.dart';

import '../../../support/contract_examples.dart';
import '../../../support/fake_http_adapter.dart';

void main() {
  late FakeHttpAdapter adapter;
  late HttpHeartbeatsRepository repository;
  const base = '/api/teams/$teamId/heartbeats';
  const draft = HeartbeatDraft(
    projectId: null,
    name: 'Nightly backup',
    periodSeconds: 86400,
    graceSeconds: 1800,
  );

  setUp(() {
    adapter = FakeHttpAdapter(json: heartbeatDetailJson);
    repository = HttpHeartbeatsRepository(fakeApiClient(adapter));
  });

  test('lists heartbeats', () async {
    adapter.json = {
      'heartbeats': [
        heartbeatSummaryJson,
        {
          ...heartbeatSummaryJson,
          'projectId': null,
          'status': 'flapping',
          'lastPingAt': null,
          'nextPingDueAt': null,
        },
      ],
    };

    final heartbeats = await repository.listHeartbeats(teamId);

    expect(adapter.last.path, base);
    expect(heartbeats.first.status, MonitorStatus.up);
    expect(heartbeats.first.periodSeconds, 86400);
    expect(heartbeats.first.lastPingAt, DateTime.utc(2026, 11, 30, 3));
    expect(heartbeats.last.status, MonitorStatus.unknown);
    expect(heartbeats.last.nextPingDueAt, isNull);
  });

  test('reads a heartbeat whose ping URL is unreadable', () async {
    adapter.json = {...heartbeatDetailJson, 'pingPath': null};

    final heartbeat = await repository.getHeartbeat(teamId, monitorId);

    expect(adapter.last.path, '$base/$monitorId');
    expect(heartbeat.pingPath, isNull);
  });

  test('creates and edits with the same body', () async {
    const body = {
      'projectId': null,
      'name': 'Nightly backup',
      'periodSeconds': 86400,
      'graceSeconds': 1800,
    };

    final created = await repository.createHeartbeat(teamId, draft);
    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, base);
    expect(adapter.last.data, body);
    expect(created.pingPath, '/hb/example-token');

    await repository.updateHeartbeat(teamId, monitorId, draft);
    expect(adapter.last.method, 'PATCH');
    expect(adapter.last.path, '$base/$monitorId');
    expect(adapter.last.data, body);
  });

  test('pauses without touching anything else', () async {
    await repository.setPaused(teamId, monitorId, isPaused: true);

    expect(adapter.last.method, 'PATCH');
    expect(adapter.last.data, {'isPaused': true});
  });

  test('renews the ping URL', () async {
    await repository.rotateToken(teamId, monitorId);

    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, '$base/$monitorId/rotate-token');
  });

  test('lists events', () async {
    adapter.json = {
      'events': [heartbeatEventJson],
    };

    final events = await repository.listEvents(teamId, monitorId, limit: 40);

    expect(adapter.last.path, '$base/$monitorId/events');
    expect(adapter.last.queryParameters, {'limit': 40});
    expect(events.single.status, MonitorStatus.down);
    expect(events.single.errorSummary, 'No ping arrived in time.');
  });
}
