import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

import '../../../support/pump_app.dart';

const team = DemoIds.coreTeam;

Finder field(String key) => find.byKey(Key(key));

String textOf(WidgetTester tester, String key) => tester
    .widget<EditableText>(
      find.descendant(of: field(key), matching: find.byType(EditableText)),
    )
    .controller
    .text;

Future<void> type(WidgetTester tester, String key, String text) async {
  await tester.ensureVisible(field(key));
  await tester.enterText(field(key), text);
  await tester.pumpAndSettle();
}

Future<void> importCurl(WidgetTester tester, String command) async {
  await tapVisible(tester, find.text('Pegar cURL'));
  await tester.enterText(field('curl-input'), command);
  await tester.tap(find.text('Importar'));
  await tester.pumpAndSettle();
}

Future<SpyMonitorsRepository> openNew(WidgetTester tester) async {
  final monitors = SpyMonitorsRepository();
  await pumpApp(tester, location: Routes.newMonitor(team), monitors: monitors);
  return monitors;
}

Future<(SpyMonitorsRepository, MonitorSummary)> openEdit(
  WidgetTester tester,
) async {
  final monitors = SpyMonitorsRepository();
  final webhook = (await monitors.listMonitors(team))
      .firstWhere((m) => m.name == 'Webhook de cobros');
  await pumpApp(
    tester,
    location: Routes.editMonitor(team, webhook.monitorId),
    monitors: monitors,
  );
  return (monitors, webhook);
}

void main() {
  testWidgets('validates required fields in Spanish', (tester) async {
    final monitors = await openNew(tester);

    expect(find.text('Nuevo monitor'), findsOneWidget);
    await tapVisible(tester, find.text('Crear monitor'));

    expect(find.text('Escribe un nombre.'), findsOneWidget);
    expect(find.text('Escribe una URL.'), findsOneWidget);
    expect(monitors.drafts, isEmpty);
  });

  testWidgets('rejects a URL that is not http(s)', (tester) async {
    await openNew(tester);

    await type(tester, 'field-url', 'ftp://example.com');
    await tapVisible(tester, find.text('Crear monitor'));

    expect(
      find.text('La URL debe empezar por http:// o https://.'),
      findsOneWidget,
    );
  });

  testWidgets('creates a monitor with the default assertion', (tester) async {
    final monitors = await openNew(tester);

    await type(tester, 'field-name', '  Salud  ');
    await type(tester, 'field-url', 'https://api.example.com/health');
    await tapVisible(tester, find.text('Crear monitor'));

    final draft = monitors.drafts.single;
    expect(draft.name, 'Salud');
    expect(draft.httpMethod, 'GET');
    expect(draft.intervalSeconds, 300);
    expect(draft.timeoutMs, 10000);
    expect(draft.headers, isNull);
    expect(draft.body, isNull);
    expect(draft.projectId, isNull);
    expect(draft.assertions.single.toJson(), {
      'type': 'statusCode',
      'target': null,
      'operator': 'equals',
      'expectedValue': '200',
      'severity': 'down',
    });
    // Lands on the new monitor.
    expect(find.text('Probar ahora'), findsOneWidget);
  });

  testWidgets('creates a project from the form and assigns it', (tester) async {
    final monitors = await openNew(tester);
    await type(tester, 'field-name', 'Salud');
    await type(tester, 'field-url', 'https://api.example.com/health');

    await tapVisible(tester, find.text('Nuevo proyecto'));
    await tester.enterText(find.byKey(const Key('project-name')), 'Interno');
    await tester.tap(find.text('Crear'));
    await tester.pumpAndSettle();

    expect(find.text('Interno'), findsOneWidget);
    await tapVisible(tester, find.text('Crear monitor'));

    expect(monitors.drafts.single.projectId, startsWith('demo-project-'));
  });

  testWidgets('"Pegar cURL" fills the form', (tester) async {
    final monitors = await openNew(tester);

    await importCurl(
      tester,
      "curl 'https://api.example.com/orders' \\\n"
      "  -H 'Authorization: Bearer abc' \\\n"
      "  -H 'Content-Type: application/json' \\\n"
      "  --data-raw '{\"id\":1}'",
    );

    expect(textOf(tester, 'field-url'), 'https://api.example.com/orders');
    expect(textOf(tester, 'field-name'), 'api.example.com/orders');
    expect(textOf(tester, 'header-name-0'), 'Authorization');
    expect(textOf(tester, 'header-value-0'), 'Bearer abc');
    expect(textOf(tester, 'header-name-1'), 'Content-Type');
    expect(textOf(tester, 'field-body'), '{"id":1}');

    await tapVisible(tester, find.text('Crear monitor'));

    final draft = monitors.drafts.single;
    expect(draft.httpMethod, 'POST');
    expect(draft.headers, {
      'Authorization': 'Bearer abc',
      'Content-Type': 'application/json',
    });
    expect(draft.body, '{"id":1}');
  });

  testWidgets('secret header values are hidden by default', (tester) async {
    await openNew(tester);

    await importCurl(
      tester,
      "curl https://a.dev -H 'Authorization: Bearer abc' -H 'Accept: */*'",
    );

    bool obscured(String key) => tester
        .widget<EditableText>(
          find.descendant(of: field(key), matching: find.byType(EditableText)),
        )
        .obscureText;
    expect(obscured('header-value-0'), isTrue);
    expect(obscured('header-value-1'), isFalse);
  });

  testWidgets('explains an invalid cURL without closing the dialog', (
    tester,
  ) async {
    await openNew(tester);

    await importCurl(tester, 'wget https://a.dev');

    expect(find.text('El comando debe empezar por «curl».'), findsOneWidget);
    expect(field('curl-input'), findsOneWidget);
  });

  testWidgets('warns about the parts it could not import', (tester) async {
    await openNew(tester);

    await importCurl(tester, 'curl -k -d @data.json https://a.dev');

    expect(find.textContaining('Importado con avisos'), findsOneWidget);
    expect(find.textContaining('certificado'), findsOneWidget);
    expect(find.textContaining('archivos'), findsOneWidget);
  });

  testWidgets('builds a JSONPath assertion', (tester) async {
    final monitors = await openNew(tester);
    await type(tester, 'field-name', 'Salud');
    await type(tester, 'field-url', 'https://a.dev');

    await tapVisible(tester, find.text('Añadir aserción'));
    await tester.tap(find.text('Valor JSON (JSONPath)'));
    await tester.pumpAndSettle();

    await tapVisible(tester, find.text('Crear monitor'));
    expect(find.text('Indica la expresión JSONPath.'), findsOneWidget);
    expect(find.text('Escribe el valor esperado.'), findsOneWidget);

    await type(tester, 'assertion-target-1', r'$.status');
    await type(tester, 'assertion-value-1', 'ok');
    await tapVisible(
      tester,
      find.descendant(
        of: field('assertion-1'),
        matching: find.text('Degradado'),
      ),
    );
    await tapVisible(tester, find.text('Crear monitor'));

    expect(monitors.drafts.single.assertions.last.toJson(), {
      'type': 'jsonPath',
      'target': r'$.status',
      'operator': 'equals',
      'expectedValue': 'ok',
      'severity': 'degraded',
    });
  });

  testWidgets('removes assertions', (tester) async {
    final monitors = await openNew(tester);
    await type(tester, 'field-name', 'Salud');
    await type(tester, 'field-url', 'https://a.dev');

    await tapVisible(tester, find.byTooltip('Quitar aserción'));
    await tapVisible(tester, find.text('Crear monitor'));

    expect(monitors.drafts.single.assertions, isEmpty);
  });

  testWidgets('shows a server error and stays on the form', (tester) async {
    final monitors = await openNew(tester);
    await type(tester, 'field-name', 'Salud');
    await type(tester, 'field-url', 'https://a.dev');

    monitors.failure = const ApiException(statusCode: 500);
    await tapVisible(tester, find.text('Crear monitor'));

    expect(
      find.text('El servidor ha fallado. Inténtalo de nuevo.'),
      findsOneWidget,
    );
    expect(find.text('Crear monitor'), findsOneWidget);
  });

  testWidgets('shows API field errors in Spanish next to the assertion', (
    tester,
  ) async {
    final monitors = await openNew(tester);
    await type(tester, 'field-name', 'Salud');
    await type(tester, 'field-url', 'https://a.dev');

    monitors.failure = const ApiException(
      statusCode: 400,
      errors: {
        'assertions[0].expectedValue': [
          'Expected value must be a whole number.',
        ],
      },
    );
    await tapVisible(tester, find.text('Crear monitor'));

    expect(find.text('El valor esperado no es válido.'), findsOneWidget);
    expect(find.text('Datos no válidos. Revisa: aserciones.'), findsOneWidget);

    await type(tester, 'assertion-value-0', '204');
    expect(find.text('El valor esperado no es válido.'), findsNothing);
  });

  testWidgets('editing keeps stored secrets and sends only changes', (
    tester,
  ) async {
    final (monitors, _) = await openEdit(tester);

    expect(find.text('Editar monitor'), findsOneWidget);
    expect(textOf(tester, 'field-name'), 'Webhook de cobros');
    expect(find.text('X-API-Key, Content-Type'), findsOneWidget);
    expect(find.text('Cuerpo guardado (oculto)'), findsOneWidget);

    await type(tester, 'field-name', 'Cobros');
    await tapVisible(tester, find.text('Guardar cambios'));

    expect(monitors.patches.single.toJson(), {'name': 'Cobros'});
  });

  testWidgets('editing can replace the stored headers and body', (
    tester,
  ) async {
    final (monitors, _) = await openEdit(tester);

    await tapVisible(tester, find.text('Reemplazar cabeceras'));
    await tapVisible(tester, find.text('Añadir cabecera'));
    await type(tester, 'header-name-0', 'X-API-Key');
    await type(tester, 'header-value-0', 'nuevo');
    await tapVisible(tester, find.text('Reemplazar cuerpo'));
    await type(tester, 'field-body', '{}');
    await tapVisible(tester, find.text('Guardar cambios'));

    expect(monitors.patches.single.toJson(), {
      'headers': {'X-API-Key': 'nuevo'},
      'body': '{}',
    });
  });

  testWidgets('warns when a new server would delete the stored secrets', (
    tester,
  ) async {
    await openEdit(tester);
    final notice = find.textContaining('este monitor llamará a otro servidor');
    final uri = Uri.parse(textOf(tester, 'field-url'));

    await type(tester, 'field-url', uri.replace(path: '/otra').toString());
    expect(notice, findsNothing);

    await type(tester, 'field-url', 'https://otro.example.com/');
    expect(notice, findsOneWidget);

    await tapVisible(tester, find.text('Reemplazar cabeceras'));
    expect(notice, findsOneWidget);
    await tapVisible(tester, find.text('Reemplazar cuerpo'));
    expect(notice, findsNothing);
  });

  testWidgets('supports large system text without overflowing', (tester) async {
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await openNew(tester);
    await importCurl(tester, "curl -X DELETE https://a.dev -H 'X-Key: 1'");

    expect(tester.takeException(), isNull);
  });

  testWidgets('asks before discarding changes', (tester) async {
    await pumpApp(tester);
    await tester.tap(find.byType(FloatingActionButton));
    await tester.pumpAndSettle();
    await tester.tap(find.text('API o web'));
    await tester.pumpAndSettle();
    await type(tester, 'field-name', 'A medias');

    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.text('¿Descartar los cambios?'), findsOneWidget);

    await tester.tap(find.text('Descartar'));
    await tester.pumpAndSettle();
    expect(find.text('2 monitores caídos'), findsOneWidget);
  });
}
