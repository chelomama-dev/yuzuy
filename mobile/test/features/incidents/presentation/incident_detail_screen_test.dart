import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/features/incidents/data/demo_incidents_repository.dart';
import 'package:yuzuy/features/incidents/data/incident_models.dart';

import '../../../support/pump_app.dart';

class _ConflictAckIncidentsRepository extends DemoIncidentsRepository {
  _ConflictAckIncidentsRepository() : super(clock: () => testNow);

  @override
  Future<IncidentDetail> acknowledgeIncident(
    String teamId,
    String incidentId,
  ) async {
    throw const ApiException(
      statusCode: 409,
      detail: 'El incidente ya está resuelto.',
    );
  }
}

void main() {
  for (final brightness in Brightness.values) {
    testWidgets(
      'shows header, timeline, diff and acknowledges (${brightness.name})',
      (tester) async {
        await pumpApp(
          tester,
          location: Routes.incident(DemoIds.coreTeam, 'demo-incident-1'),
          brightness: brightness,
        );

        expect(find.text('Detalle del incidente'), findsOneWidget);
        expect(find.text('Webhook de cobros'), findsOneWidget);
        expect(find.text('Caído'), findsOneWidget);
        expect(find.text('Abierto'), findsOneWidget);
        expect(find.text('Reconocer incidente'), findsOneWidget);
        expect(find.text('Sin reconocer'), findsOneWidget);

        await tester.ensureVisible(find.text('Último OK'));
        await tester.pumpAndSettle();
        expect(find.text('HTTP 200'), findsOneWidget);
        expect(find.text('HTTP 503'), findsOneWidget);
        expect(find.textContaining('x-region: westeurope'), findsOneWidget);
        expect(find.textContaining('retry-after: 30'), findsOneWidget);
        expect(find.textContaining('DB_POOL_EXHAUSTED'), findsOneWidget);

        await tapVisible(tester, find.text('Reconocer incidente'));

        expect(find.text('Incidente reconocido.'), findsOneWidget);
        expect(find.text('Reconocer incidente'), findsNothing);
        expect(find.textContaining('Ada Lovelace'), findsOneWidget);
      },
    );
  }

  testWidgets('shows server Spanish detail on 409 Conflict', (tester) async {
    await pumpApp(
      tester,
      location: Routes.incident(DemoIds.coreTeam, 'demo-incident-1'),
      incidents: _ConflictAckIncidentsRepository(),
    );

    await tapVisible(tester, find.text('Reconocer incidente'));

    expect(find.text('El incidente ya está resuelto.'), findsOneWidget);
  });

  testWidgets('shows truncation notice when snapshot body is truncated', (
    tester,
  ) async {
    await pumpApp(
      tester,
      location: Routes.incident(DemoIds.coreTeam, 'demo-incident-2'),
    );

    await tester.ensureVisible(find.text('Cuerpo de la respuesta'));
    await tester.pumpAndSettle();

    expect(
      find.text(
        'El cuerpo está truncado a 16 KiB para mostrar la comparativa.',
      ),
      findsOneWidget,
    );
  });

  testWidgets('shows empty state notice when failureSnapshot is null', (
    tester,
  ) async {
    await pumpApp(
      tester,
      location: Routes.incident(DemoIds.coreTeam, 'demo-incident-3'),
    );

    expect(find.text('Resuelto'), findsNWidgets(2));
    expect(find.text('Reconocer incidente'), findsNothing);
    await tester.ensureVisible(find.text('Fallo'));
    await tester.pumpAndSettle();
    expect(find.text('Sin captura'), findsOneWidget);
    expect(find.textContaining('No hay captura de «Fallo»'), findsOneWidget);
  });
}
