import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

import '../../../support/pump_app.dart';

class NoTeamsRepository extends FakeTeamsRepository {
  NoTeamsRepository() : super(clock: () => testNow);

  @override
  Future<Me> getMe() async {
    final me = await super.getMe();
    return Me(
      userId: me.userId,
      displayName: me.displayName,
      email: me.email,
      timeZone: me.timeZone,
      quietHoursStart: null,
      quietHoursEnd: null,
      teams: const [],
      invitations: const [],
    );
  }
}

class OfflineTeamsRepository extends FakeTeamsRepository {
  OfflineTeamsRepository() : super(clock: () => testNow);

  bool offline = false;

  @override
  Future<Me> getMe() async {
    if (offline) throw const ApiException();
    return super.getMe();
  }
}

void main() {
  testWidgets('summarizes health and lists monitors worst first', (
    tester,
  ) async {
    await pumpApp(tester);

    expect(find.text('2 monitores caídos'), findsOneWidget);
    expect(
      find.text('4 operativos · 1 degradado · 1 en pausa'),
      findsOneWidget,
    );

    final down = find.byKey(const Key('monitor-card-Webhook de cobros'));
    final degraded = find.byKey(const Key('monitor-card-API Usuarios'));
    expect(down, findsOneWidget);
    expect(
      tester.getTopLeft(down).dy,
      lessThan(tester.getTopLeft(degraded).dy),
    );
    expect(
      find.descendant(of: down, matching: find.text('Caído')),
      findsOneWidget,
    );
    expect(
      find.descendant(of: down, matching: find.text('91,4 %')),
      findsOneWidget,
    );
    expect(
      find.descendant(of: down, matching: find.textContaining(' ms')),
      findsOneWidget,
    );
    expect(
      find.descendant(of: down, matching: find.text('SSL 45 d')),
      findsOneWidget,
    );
  });

  testWidgets('filters by project', (tester) async {
    await pumpApp(tester);

    await tester.tap(find.widgetWithText(FilterChip, 'Pagos'));
    await tester.pumpAndSettle();

    expect(find.text('Webhook de cobros'), findsOneWidget);
    expect(find.text('API Pagos /health'), findsOneWidget);
    expect(find.text('API Usuarios'), findsNothing);

    await tester.tap(find.widgetWithText(FilterChip, 'Todos'));
    await tester.pumpAndSettle();

    expect(find.text('API Usuarios'), findsOneWidget);
  });

  testWidgets('shows a loading state', (tester) async {
    final monitors = SpyMonitorsRepository()..hang = true;
    await pumpApp(tester, monitors: monitors, settle: false);
    await tester.pump();
    await tester.pump(const Duration(milliseconds: 100));

    expect(find.bySemanticsLabel('Cargando'), findsOneWidget);

    // Let the hung request finish so no timer outlives the test.
    monitors.hang = false;
    await tester.pump(const Duration(days: 2));
    await tester.pumpAndSettle();
    expect(find.text('Webhook de cobros'), findsOneWidget);
  });

  testWidgets('shows the error and retries with "Reintentar"', (tester) async {
    final monitors = SpyMonitorsRepository()..failure = const ApiException();
    await pumpApp(tester, monitors: monitors);

    expect(find.text('No se puede conectar con el servidor.'), findsOneWidget);

    monitors.failure = null;
    await tester.tap(find.text('Reintentar'));
    await tester.pumpAndSettle();

    expect(find.text('Webhook de cobros'), findsOneWidget);
  });

  testWidgets('pull to refresh reloads the monitors', (tester) async {
    final monitors = SpyMonitorsRepository();
    await pumpApp(tester, monitors: monitors);
    final before = monitors.listCalls;

    await tester.fling(
      find.text('2 monitores caídos'),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    expect(monitors.listCalls, greaterThan(before));
  });

  testWidgets('keeps the list and warns when a refresh fails', (tester) async {
    final monitors = SpyMonitorsRepository();
    await pumpApp(tester, monitors: monitors);

    monitors.failure = const ApiException();
    await tester.fling(
      find.text('2 monitores caídos'),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    expect(find.text('Webhook de cobros'), findsOneWidget);
    expect(find.text('No se puede conectar con el servidor.'), findsOneWidget);
  });

  testWidgets('reports an offline refresh only once', (tester) async {
    final monitors = SpyMonitorsRepository();
    final teams = OfflineTeamsRepository();
    await pumpApp(tester, teams: teams, monitors: monitors);

    teams.offline = true;
    monitors.failure = const ApiException();
    await tester.fling(
      find.text('2 monitores caídos'),
      const Offset(0, 400),
      1000,
    );
    await tester.pumpAndSettle();

    expect(find.text('No se puede conectar con el servidor.'), findsOneWidget);
    expect(find.text('Webhook de cobros'), findsOneWidget);
  });

  testWidgets('switches team from the selector and shows it is empty', (
    tester,
  ) async {
    await pumpApp(tester);

    await tester.tap(find.byKey(const Key('team-selector')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Marketing Web'));
    await tester.pumpAndSettle();

    expect(find.text('Landing'), findsOneWidget);
    expect(find.text('Webhook de cobros'), findsNothing);
  });

  testWidgets('invites to create the first monitor of an empty team', (
    tester,
  ) async {
    final teams = FakeTeamsRepository(clock: () => testNow);
    await pumpApp(tester, teams: teams);

    await tester.tap(find.byKey(const Key('team-selector')));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Crear equipo'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextFormField), 'Datos');
    await tester.tap(find.text('Crear'));
    await tester.pumpAndSettle();

    expect(find.text('Aún no hay monitores'), findsOneWidget);
    expect(find.text('Datos'), findsOneWidget);
  });

  testWidgets('asks to create a team when there is none', (tester) async {
    await pumpApp(tester, teams: NoTeamsRepository());

    expect(find.text('Crea tu primer equipo'), findsOneWidget);
    expect(find.text('Crear equipo'), findsOneWidget);
    expect(find.byType(FloatingActionButton), findsNothing);
  });

  testWidgets('points to pending invitations', (tester) async {
    await pumpApp(tester);

    await tester.tap(find.text('Tienes 1 invitación pendiente'));
    await tester.pumpAndSettle();

    expect(find.text('Equipos e invitaciones'), findsOneWidget);
    expect(find.text('Aceptar'), findsOneWidget);
  });

  testWidgets('opens a monitor', (tester) async {
    await pumpApp(tester);

    await tester.tap(find.text('API Usuarios'));
    await tester.pumpAndSettle();

    expect(find.text('Probar ahora'), findsOneWidget);
  });

  testWidgets('supports large system text without overflowing', (tester) async {
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await pumpApp(tester);

    expect(tester.takeException(), isNull);
  });
}
