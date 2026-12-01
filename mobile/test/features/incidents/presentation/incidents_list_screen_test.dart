import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/core/routing/routes.dart';

import '../../../support/pump_app.dart';

void main() {
  for (final brightness in Brightness.values) {
    testWidgets('lists incidents and filters by status (${brightness.name})', (
      tester,
    ) async {
      await pumpApp(
        tester,
        location: Routes.incidents(DemoIds.coreTeam),
        brightness: brightness,
      );

      expect(find.text('Incidentes'), findsOneWidget);
      expect(find.text('Webhook de cobros'), findsOneWidget);
      expect(find.text('API Usuarios'), findsOneWidget);
      expect(find.text('API Pagos /health'), findsOneWidget);
      expect(find.text('Caído'), findsWidgets);
      expect(find.text('Degradado'), findsOneWidget);
      expect(find.text('Reconocido'), findsWidgets);

      await tester.tap(find.widgetWithText(FilterChip, 'Abiertos'));
      await tester.pumpAndSettle();
      expect(find.text('Webhook de cobros'), findsOneWidget);
      expect(find.text('API Usuarios'), findsOneWidget);
      expect(find.text('API Pagos /health'), findsNothing);

      await tester.tap(find.widgetWithText(FilterChip, 'Resueltos'));
      await tester.pumpAndSettle();
      expect(find.text('API Pagos /health'), findsOneWidget);
      expect(find.text('Webhook de cobros'), findsNothing);

      await tester.tap(find.widgetWithText(FilterChip, 'Todos'));
      await tester.pumpAndSettle();
      expect(find.text('Webhook de cobros'), findsOneWidget);
    });
  }

  testWidgets('navigates from dashboard to incidents and incident detail', (
    tester,
  ) async {
    await pumpApp(tester);

    await tester.tap(find.byTooltip('Incidentes'));
    await tester.pumpAndSettle();
    expect(find.text('Incidentes'), findsOneWidget);

    await tester.tap(find.text('Webhook de cobros'));
    await tester.pumpAndSettle();
    expect(find.text('Detalle del incidente'), findsOneWidget);
    expect(find.text('Reconocer incidente'), findsOneWidget);
  });

  testWidgets('shows empty state for a team with no incidents', (tester) async {
    await pumpApp(tester, location: Routes.incidents(DemoIds.webTeam));

    expect(find.text('No hay incidentes'), findsOneWidget);
  });
}
