import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/local_checker/local_check_runner.dart';
import 'package:yuzuy/core/routing/routes.dart';

import '../../../support/l10n.dart';
import '../../../support/pump_app.dart';

class _OkLocalAdapter implements HttpClientAdapter {
  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async => ResponseBody.fromString(
    '{"status":"ok"}',
    200,
    headers: const {
      'content-type': ['application/json'],
    },
  );

  @override
  void close({bool force = false}) {}
}

void main() {
  for (final brightness in Brightness.values) {
    testWidgets(
      '"Probar desde mi dispositivo" runs local check and shows result modal (${brightness.name})',
      (tester) async {
        final monitors = SpyMonitorsRepository();
        final monitor = (await monitors.listMonitors(DemoIds.coreTeam))
            .firstWhere((m) => m.name == 'API Pagos /health');
        final runner = LocalCheckRunner(
          dio: Dio()..httpClientAdapter = _OkLocalAdapter(),
          texts: () => es,
        );

        await pumpApp(
          tester,
          location: Routes.monitor(DemoIds.coreTeam, monitor.monitorId),
          monitors: monitors,
          localCheckRunner: runner,
          brightness: brightness,
        );

        await tapVisible(tester, find.text('Probar desde mi dispositivo'));

        final sheet = find.byType(BottomSheet);
        expect(find.text('Resultado desde tu dispositivo'), findsOneWidget);
        expect(
          find.descendant(
            of: sheet,
            matching: find.textContaining('HTTP 200 ·'),
          ),
          findsOneWidget,
        );
        // API Pagos /health has an encrypted Authorization header.
        expect(
          find.textContaining('cabeceras o cuerpo cifrados'),
          findsOneWidget,
        );
        expect(find.text('Cerrar'), findsOneWidget);

        await tester.tap(find.text('Cerrar'));
        await tester.pumpAndSettle();
        expect(find.text('Resultado desde tu dispositivo'), findsNothing);
      },
    );
  }
}
