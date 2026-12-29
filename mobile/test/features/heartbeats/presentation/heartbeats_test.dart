import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/routing/routes.dart';

import '../../../support/pump_app.dart';

const team = DemoIds.coreTeam;
final backup = Routes.heartbeat(team, DemoIds.backupHeartbeat);

void main() {
  testWidgets('the dashboard lists heartbeats with the monitors', (
    tester,
  ) async {
    await pumpApp(tester);

    final card = find.byKey(
      const Key('monitor-card-Sincronización de facturas'),
    );
    expect(card, findsOneWidget);
    expect(
      find.descendant(of: card, matching: find.text('Heartbeat · cada 1 h')),
      findsOneWidget,
    );

    await tapVisible(tester, card);
    expect(find.text('Conecta tu tarea'), findsOneWidget);
  });

  testWidgets('says that the heartbeats are missing when they fail', (
    tester,
  ) async {
    final heartbeats = SpyHeartbeatsRepository()
      ..failure = const ApiException();
    await pumpApp(tester, heartbeats: heartbeats);

    expect(find.text('No se pudieron cargar los heartbeats.'), findsOneWidget);
    expect(find.text('Webhook de cobros'), findsOneWidget);

    heartbeats.failure = null;
    await tester.tap(find.text('Reintentar'));
    await tester.pumpAndSettle();
    expect(find.text('No se pudieron cargar los heartbeats.'), findsNothing);
    expect(find.text('Sincronización de facturas'), findsOneWidget);
  });

  testWidgets('creates a heartbeat from the dashboard and shows its URL', (
    tester,
  ) async {
    final heartbeats = SpyHeartbeatsRepository();
    await pumpApp(tester, heartbeats: heartbeats);

    await tester.tap(find.byType(FloatingActionButton));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Heartbeat'));
    await tester.pumpAndSettle();

    await tester.enterText(find.byKey(const Key('field-name')), 'Informes');
    await tapVisible(tester, find.text('Crear heartbeat'));

    final draft = heartbeats.drafts.single;
    expect(draft.name, 'Informes');
    expect(draft.periodSeconds, 86400);
    expect(draft.graceSeconds, 1800);
    expect(find.text('http://api.test/hb/demo-token-1'), findsOneWidget);
    expect(find.textContaining('Esperando el primer aviso'), findsOneWidget);
  });

  testWidgets('rejects a period under the minimum', (tester) async {
    final heartbeats = SpyHeartbeatsRepository();
    await pumpApp(
      tester,
      location: Routes.editHeartbeat(team, DemoIds.invoicesHeartbeat),
      heartbeats: heartbeats,
    );

    await tester.enterText(
      find.descendant(
        of: find.byKey(const Key('field-period')),
        matching: find.byType(TextFormField),
      ),
      '0,05',
    );
    await tapVisible(tester, find.text('Guardar cambios'));

    expect(find.text('De 5 min a 31 d'), findsOneWidget);
    expect(heartbeats.drafts, isEmpty);
  });

  testWidgets('copies the ping URL', (tester) async {
    String? copied;
    tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(
      SystemChannels.platform,
      (call) async {
        if (call.method == 'Clipboard.setData') {
          copied = (call.arguments as Map)['text'] as String;
        }
        return null;
      },
    );
    addTearDown(
      () => tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(
        SystemChannels.platform,
        null,
      ),
    );
    await pumpApp(tester, location: backup);

    await tapVisible(tester, find.byTooltip('Copiar URL de aviso'));

    expect(copied, 'http://api.test/hb/demo-backup-token');
    expect(find.text('Copiado'), findsOneWidget);
  });

  testWidgets('renews the ping URL only after confirming', (tester) async {
    await pumpApp(tester, location: backup);

    Future<void> renew(String answer) async {
      await tester.tap(find.byTooltip('Más opciones'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Renovar URL de aviso'));
      await tester.pumpAndSettle();
      await tester.tap(find.widgetWithText(TextButton, answer));
      await tester.pumpAndSettle();
    }

    await renew('Cancelar');
    expect(find.text('http://api.test/hb/demo-backup-token'), findsOneWidget);
    await renew('Renovar URL de aviso');
    expect(find.text('http://api.test/hb/demo-token-1'), findsOneWidget);
  });

  testWidgets('pauses and deletes', (tester) async {
    await pumpApp(tester, location: backup);

    await tapVisible(tester, find.byType(Switch));
    expect(find.text('En pausa'), findsOneWidget);

    await tester.tap(find.byTooltip('Más opciones'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Eliminar heartbeat'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(TextButton, 'Eliminar'));
    await tester.pumpAndSettle();

    expect(find.text('Core API'), findsOneWidget);
    expect(find.text('Backup nocturno'), findsNothing);
  });

  testWidgets('its incident links to it and has no response to compare', (
    tester,
  ) async {
    await pumpApp(tester, location: Routes.incident(team, 'demo-incident-4'));

    expect(find.text('No ping arrived in time.'), findsOneWidget);
    expect(find.text('Comparativa de respuestas'), findsNothing);

    await tester.tap(find.text('Sincronización de facturas'));
    await tester.pumpAndSettle();
    expect(find.text('Conecta tu tarea'), findsOneWidget);
  });

  testWidgets('supports large system text without overflowing', (tester) async {
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await pumpApp(tester, location: backup);
    expect(tester.takeException(), isNull);
  });
}
