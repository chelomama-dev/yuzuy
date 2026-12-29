import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/features/incidents/data/demo_incidents_repository.dart';
import 'package:yuzuy/features/incidents/data/http_incidents_repository.dart';
import 'package:yuzuy/features/incidents/data/incident_models.dart';

import '../../../support/l10n.dart';
import '../../../support/contract_examples.dart' as contract;
import '../../../support/fake_http_adapter.dart';

void main() {
  group('HttpIncidentsRepository', () {
    test('lists incidents with optional query filters', () async {
      final adapter = FakeHttpAdapter(
        json: {
          'incidents': [contract.incidentSummaryJson],
        },
      );
      final repository = HttpIncidentsRepository(fakeApiClient(adapter));

      final incidents = await repository.listIncidents(
        contract.teamId,
        monitorId: contract.monitorId,
        status: IncidentStatus.open,
        limit: 20,
      );

      expect(adapter.last.method, 'GET');
      expect(adapter.last.path, '/api/teams/${contract.teamId}/incidents');
      expect(adapter.last.queryParameters, {
        'monitorId': contract.monitorId,
        'status': 'open',
        'limit': 20,
      });
      expect(incidents, hasLength(1));
      expect(incidents.single.incidentId, contract.incidentId);
      expect(incidents.single.monitorName, 'Checkout API');
      expect(incidents.single.status, IncidentStatus.open);
      expect(incidents.single.severity, IncidentSeverity.down);
      expect(incidents.single.acknowledgedBy?.displayName, 'Ada Lovelace');
    });

    test('gets incident detail with response snapshots', () async {
      final adapter = FakeHttpAdapter(json: contract.incidentDetailJson);
      final repository = HttpIncidentsRepository(fakeApiClient(adapter));

      final detail = await repository.getIncident(
        contract.teamId,
        contract.incidentId,
      );

      expect(adapter.last.method, 'GET');
      expect(
        adapter.last.path,
        '/api/teams/${contract.teamId}/incidents/${contract.incidentId}',
      );
      expect(detail.monitorUrl, 'https://api.example.com/v1/checkout/health');
      expect(detail.lastOkSnapshot?.httpStatusCode, 200);
      expect(detail.lastOkSnapshot?.headers['x-region'], 'westeurope');
      expect(detail.failureSnapshot?.httpStatusCode, 503);
      expect(detail.failureSnapshot?.headers['retry-after'], '30');
      expect(detail.monitorKind, MonitorKind.http);
    });

    test('reads the incident of a heartbeat', () async {
      final repository = HttpIncidentsRepository(
        fakeApiClient(
          FakeHttpAdapter(
            json: {
              ...contract.incidentDetailJson,
              'monitorKind': 'heartbeat',
              'monitorUrl': '',
              'lastOkSnapshot': null,
              'failureSnapshot': null,
            },
          ),
        ),
      );

      final detail = await repository.getIncident(
        contract.teamId,
        contract.incidentId,
      );

      expect(detail.monitorKind, MonitorKind.heartbeat);
    });

    test('acknowledges an incident and surfaces 409 conflict detail', () async {
      final adapter = FakeHttpAdapter(
        json: {
          ...contract.incidentDetailJson,
          'acknowledgedAt': '2026-12-01T14:15:00Z',
          'acknowledgedBy': {
            'userId': DemoIds.me,
            'displayName': 'Ada Lovelace',
          },
        },
      );
      final repository = HttpIncidentsRepository(fakeApiClient(adapter));

      final updated = await repository.acknowledgeIncident(
        contract.teamId,
        contract.incidentId,
      );

      expect(adapter.last.method, 'POST');
      expect(
        adapter.last.path,
        '/api/teams/${contract.teamId}/incidents/${contract.incidentId}/acknowledge',
      );
      expect(updated.isAcknowledged, isTrue);

      adapter
        ..status = 409
        ..json = {'status': 409, 'detail': 'El incidente ya está resuelto.'};
      expect(
        () => repository.acknowledgeIncident(
          contract.teamId,
          contract.incidentId,
        ),
        throwsA(
          isA<ApiException>()
              .having((e) => e.statusCode, 'statusCode', 409)
              .having(
                (e) => e.userMessage(es),
                'userMessage',
                'El incidente ya está resuelto.',
              ),
        ),
      );
    });
  });

  group('DemoIncidentsRepository', () {
    final now = DateTime.utc(2026, 12, 1, 15);

    test('filters by status, monitorId and limit', () async {
      final repository = DemoIncidentsRepository(clock: () => now);

      final all = await repository.listIncidents(DemoIds.coreTeam);
      expect(all, hasLength(4));
      expect(all.first.startedAt.isAfter(all.last.startedAt), isTrue);

      final open = await repository.listIncidents(
        DemoIds.coreTeam,
        status: IncidentStatus.open,
      );
      expect(open.every((i) => i.isOpen), isTrue);
      expect(open, hasLength(3));

      final resolved = await repository.listIncidents(
        DemoIds.coreTeam,
        status: IncidentStatus.resolved,
      );
      expect(resolved, hasLength(1));

      final byMonitor = await repository.listIncidents(
        DemoIds.coreTeam,
        monitorId: 'demo-monitor-2',
      );
      expect(byMonitor, hasLength(1));
      expect(byMonitor.single.incidentId, 'demo-incident-1');

      final limited = await repository.listIncidents(
        DemoIds.coreTeam,
        limit: 1,
      );
      expect(limited, hasLength(1));
    });

    test(
      'acknowledges open incident idempotently and rejects resolved',
      () async {
        final repository = DemoIncidentsRepository(clock: () => now);

        final before = await repository.getIncident(
          DemoIds.coreTeam,
          'demo-incident-1',
        );
        expect(before.isAcknowledged, isFalse);

        final acked = await repository.acknowledgeIncident(
          DemoIds.coreTeam,
          'demo-incident-1',
        );
        expect(acked.isAcknowledged, isTrue);
        expect(acked.acknowledgedBy?.displayName, 'Ada Lovelace');
        expect(acked.acknowledgedAt, now);

        // Idempotent second call keeps existing acknowledgement.
        final again = await repository.acknowledgeIncident(
          DemoIds.coreTeam,
          'demo-incident-1',
        );
        expect(again.acknowledgedAt, acked.acknowledgedAt);

        // Resolved incident returns 409 Conflict with Spanish detail.
        expect(
          () => repository.acknowledgeIncident(
            DemoIds.coreTeam,
            'demo-incident-3',
          ),
          throwsA(
            isA<ApiException>()
                .having((e) => e.statusCode, 'statusCode', 409)
                .having(
                  (e) => e.userMessage(es),
                  'userMessage',
                  'The incident is already resolved.',
                ),
          ),
        );
      },
    );
  });
}
