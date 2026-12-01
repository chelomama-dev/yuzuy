import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/app/app.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

import '../support/pump_app.dart';

void main() {
  testWidgets('boots in Spanish, following the system theme', (tester) async {
    await pumpApp(tester);

    final app = tester.widget<MaterialApp>(find.byType(MaterialApp));
    expect(app.themeMode, ThemeMode.system);
    expect(app.locale, const Locale('es', 'ES'));
    expect(find.text('Core API'), findsOneWidget);
    expect(find.text('Demo'), findsOneWidget);
  });

  testWidgets('DEMO wires the in-memory repositories', (tester) async {
    await tester.pumpWidget(
      const YuzuyScope(config: demoConfig, child: SizedBox()),
    );
    final container = ProviderScope.containerOf(
      tester.element(find.byType(SizedBox)),
    );

    expect(
      container.read(teamsRepositoryProvider).runtimeType.toString(),
      'FakeTeamsRepository',
    );
    expect(
      container.read(monitorsRepositoryProvider).runtimeType.toString(),
      'FakeMonitorsRepository',
    );
  });
}
