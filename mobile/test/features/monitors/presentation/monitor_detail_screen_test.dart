import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

import '../../../support/pump_app.dart';

const team = DemoIds.coreTeam;

Future<(SpyMonitorsRepository, MonitorSummary)> open(
  WidgetTester tester,
  String name, {
  SpyMonitorsRepository? repository,
}) async {
  final monitors = repository ?? SpyMonitorsRepository();
  final monitor = (await monitors.listMonitors(team))
      .firstWhere((m) => m.name == name);
  await pumpApp(
    tester,
    location: Routes.monitor(team, monitor.monitorId),
    monitors: monitors,
  );
  return (monitors, monitor);
}

Future<void> reveal(WidgetTester tester, Finder finder) async {
  await tester.ensureVisible(finder);
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('shows status, latency breakdown, SSL and assertions', (
    tester,
  ) async {
    await open(tester, 'API Pagos /health');

    expect(find.text('API Pagos /health'), findsOneWidget);
    expect(find.text('https://api.example.com/health'), findsOneWidget);
    expect(find.text('Operativo'), findsOneWidget);
    expect(find.text('Historial reciente'), findsOneWidget);
    for (final phase in ['DNS', 'TCP', 'TLS', 'TTFB', 'Total']) {
      expect(find.text(phase), findsOneWidget, reason: phase);
    }
    await reveal(tester, find.text('Certificado SSL'));
    expect(find.text('Caduca en 45 días'), findsOneWidget);
    expect(find.text("CN=R11, O=Let's Encrypt, C=US"), findsOneWidget);
    await reveal(tester, find.text('Aserciones'));
    expect(find.text(r'$.status es igual a «ok»'), findsOneWidget);
    expect(find.text('Authorization'), findsOneWidget);
  });

  testWidgets('says which operators block it in Spain', (tester) async {
    await open(tester, 'Web pública');

    expect(find.text('Bloqueado en España en Movistar, DIGI'), findsOneWidget);
  });

  testWidgets('explains why a monitor is down', (tester) async {
    await open(tester, 'Webhook de cobros');

    expect(find.text('Caído'), findsOneWidget);
    expect(find.text('HTTP status was 503, expected 200.'), findsOneWidget);
  });

  testWidgets('selects an older check from the history bar', (tester) async {
    await open(tester, 'Webhook de cobros');
    final bar = find.byKey(const Key('check-history-bar'));
    expect(find.textContaining('HTTP 503 ·'), findsOneWidget);

    // The oldest checks were healthy.
    await tester.tapAt(tester.getTopLeft(bar) + const Offset(3, 20));
    await tester.pumpAndSettle();

    expect(find.textContaining('HTTP 200 ·'), findsOneWidget);
    expect(find.text('HTTP status was 503, expected 200.'), findsNothing);
  });

  testWidgets('"Probar ahora" runs a check and shows the result', (
    tester,
  ) async {
    final (monitors, _) = await open(tester, 'API Pagos /health');

    await tester.tap(find.text('Probar ahora'));
    await tester.pumpAndSettle();

    expect(monitors.checkNowCalls, 1);
    expect(find.textContaining('Comprobación completada'), findsOneWidget);
    expect(find.textContaining('hace un momento'), findsWidgets);
  });

  testWidgets('reports a failed manual check', (tester) async {
    final (monitors, _) = await open(tester, 'API Pagos /health');

    monitors.failure = const ApiException();
    await tester.tap(find.text('Probar ahora'));
    await tester.pumpAndSettle();

    expect(find.text('No se puede conectar con el servidor.'), findsOneWidget);
  });

  testWidgets('shows the daily limit message from the API', (tester) async {
    final (monitors, _) = await open(tester, 'API Pagos /health');

    const detail = 'Has alcanzado el límite de 10 comprobaciones manuales.';
    monitors.failure = const ApiException(statusCode: 429, detail: detail);
    await tester.tap(find.text('Probar ahora'));
    await tester.pumpAndSettle();

    expect(find.text(detail), findsOneWidget);
  });

  testWidgets('pauses and resumes', (tester) async {
    final (monitors, _) = await open(tester, 'API Pagos /health');
    final toggle = find.byType(SwitchListTile);
    expect(tester.widget<SwitchListTile>(toggle).value, isTrue);

    await tester.tap(toggle);
    await tester.pumpAndSettle();

    expect(monitors.patches.single.toJson(), {'isPaused': true});
    expect(find.text('En pausa'), findsOneWidget);
    expect(tester.widget<SwitchListTile>(toggle).value, isFalse);

    await tester.tap(toggle);
    await tester.pumpAndSettle();

    expect(monitors.patches.last.toJson(), {'isPaused': false});
    expect(find.text('Operativo'), findsOneWidget);
  });

  testWidgets('warns when the certificate is about to expire', (tester) async {
    await open(tester, 'Web pública');

    await reveal(tester, find.text('Certificado SSL'));
    expect(find.text('Caduca en 9 días'), findsOneWidget);
    expect(find.text('Renuévalo pronto.'), findsOneWidget);
  });

  testWidgets('has an empty history before the first check', (tester) async {
    final monitors = SpyMonitorsRepository();
    await monitors.createMonitor(
      team,
      const MonitorDraft(
        projectId: null,
        name: 'Sin datos',
        url: 'https://a.dev',
        httpMethod: 'GET',
        headers: null,
        body: null,
        intervalSeconds: 300,
        timeoutMs: 10000,
        assertions: [],
      ),
    );

    await open(tester, 'Sin datos', repository: monitors);

    expect(find.text('Todavía no hay comprobaciones.'), findsOneWidget);
    expect(find.text('Sin aserciones.'), findsOneWidget);
  });

  testWidgets('shows a new monitor as pending until its first check lands', (
    tester,
  ) async {
    final monitors = SpyMonitorsRepository();
    final created = await monitors.createMonitor(
      team,
      const MonitorDraft(
        projectId: null,
        name: 'Recién creado',
        url: 'https://a.dev',
        httpMethod: 'GET',
        headers: null,
        body: null,
        intervalSeconds: 300,
        timeoutMs: 10000,
        assertions: [],
      ),
    );

    await open(tester, 'Recién creado', repository: monitors);

    expect(find.text('Pendiente'), findsOneWidget);
    expect(find.text('Operativo'), findsNothing);
    expect(find.text('Esperando la primera comprobación…'), findsOneWidget);

    // The worker runs the first check; the screen picks it up on its own.
    final firstCheck = monitors.checkNow(team, created.monitorId);
    await tester.pump(const Duration(seconds: 1));
    await firstCheck;
    await tester.pump(const Duration(seconds: 3));
    await tester.pumpAndSettle();

    expect(find.text('Pendiente'), findsNothing);
    expect(find.text('Operativo'), findsOneWidget);
    expect(find.text('Todavía no hay comprobaciones.'), findsNothing);
  });

  testWidgets('deletes after confirmation', (tester) async {
    final (monitors, monitor) = await open(tester, 'API Usuarios');

    await tester.tap(find.byTooltip('Más opciones'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Eliminar monitor'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Eliminar'));
    await tester.pumpAndSettle();

    expect(
      (await monitors.listMonitors(team)).map((m) => m.monitorId),
      isNot(contains(monitor.monitorId)),
    );
    expect(find.text('2 monitores caídos'), findsOneWidget);
  });

  testWidgets('shows an error with retry', (tester) async {
    final monitors = SpyMonitorsRepository();
    await pumpApp(
      tester,
      location: Routes.monitor(team, 'missing'),
      monitors: monitors,
    );

    expect(
      find.text('No se ha encontrado. Puede que se haya eliminado.'),
      findsOneWidget,
    );
    expect(find.text('Reintentar'), findsOneWidget);
  });

  testWidgets('supports large system text without overflowing', (tester) async {
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await open(tester, 'Webhook de cobros');

    expect(tester.takeException(), isNull);
  });
}
