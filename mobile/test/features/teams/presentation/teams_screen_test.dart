import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

import '../../../support/pump_app.dart';

class FlakyTeamsRepository extends FakeTeamsRepository {
  FlakyTeamsRepository() : super(clock: () => testNow);

  Object? failure;
  Object? acceptFailure;

  @override
  Future<Me> getMe() async {
    if (failure case final error?) throw error;
    return super.getMe();
  }

  @override
  Future<TeamDetail> acceptInvitation(String invitationId) async {
    if (acceptFailure case final error?) throw error;
    return super.acceptInvitation(invitationId);
  }
}

void main() {
  Future<void> open(WidgetTester tester, {FakeTeamsRepository? teams}) =>
      pumpApp(tester, location: '/teams', teams: teams);

  testWidgets('lists teams, members with roles and invitations', (
    tester,
  ) async {
    await open(tester);

    expect(find.text('Invitaciones pendientes'), findsOneWidget);
    expect(find.text('Staging'), findsOneWidget);
    expect(
      find.text('Invitación de Grace · caduca el 6 dic 2026'),
      findsOneWidget,
    );
    expect(find.text('Tus equipos'), findsOneWidget);
    expect(find.text('Administrador · 3 miembros'), findsOneWidget);
    expect(find.text('Miembro · 2 miembros'), findsOneWidget);
    expect(find.text('Miembros de Core API'), findsOneWidget);
    expect(find.text('Grace Hopper'), findsOneWidget);
    expect(find.text('Administrador'), findsOneWidget);
    expect(find.text('Miembro'), findsNWidgets(2));
  });

  testWidgets('accepting an invitation joins the team', (tester) async {
    await open(tester);

    await tester.tap(find.text('Aceptar'));
    await tester.pumpAndSettle();

    expect(find.text('Te has unido a Staging.'), findsOneWidget);
    expect(find.text('Invitaciones pendientes'), findsNothing);
    expect(find.byKey(const Key('team-tile-Staging')), findsOneWidget);
  });

  testWidgets('declining asks for confirmation first', (tester) async {
    await open(tester);

    await tester.tap(find.text('Rechazar'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Cancelar'));
    await tester.pumpAndSettle();
    expect(find.text('Invitaciones pendientes'), findsOneWidget);

    await tester.tap(find.text('Rechazar'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Rechazar invitación'));
    await tester.pumpAndSettle();

    expect(find.text('Invitaciones pendientes'), findsNothing);
    expect(find.byKey(const Key('team-tile-Staging')), findsNothing);
  });

  testWidgets('reports a failed accept and keeps the invitation', (
    tester,
  ) async {
    await open(
      tester,
      teams: FlakyTeamsRepository()
        ..acceptFailure = const ApiException(statusCode: 404),
    );

    await tester.tap(find.text('Aceptar'));
    await tester.pumpAndSettle();

    expect(
      find.text('No se ha encontrado. Puede que se haya eliminado.'),
      findsOneWidget,
    );
    expect(find.text('Aceptar'), findsOneWidget);
  });

  testWidgets('creates a team, validating the name, and selects it', (
    tester,
  ) async {
    await open(tester);

    await tester.tap(find.text('Crear equipo'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Crear'));
    await tester.pumpAndSettle();
    expect(find.text('Escribe un nombre.'), findsOneWidget);

    await tester.enterText(find.byType(TextFormField), 'Datos');
    await tester.tap(find.text('Crear'));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('team-tile-Datos')), findsOneWidget);
    expect(find.text('Miembros de Datos'), findsOneWidget);
  });

  testWidgets('selecting another team shows its members', (tester) async {
    await open(tester);

    await tester.tap(find.byKey(const Key('team-tile-Marketing Web')));
    await tester.pumpAndSettle();

    expect(find.text('Miembros de Marketing Web'), findsOneWidget);
    expect(find.text('Margaret Hamilton'), findsOneWidget);
  });

  testWidgets('supports large system text without overflowing', (tester) async {
    tester.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);

    await open(tester);

    expect(tester.takeException(), isNull);
  });

  testWidgets('shows the error and retries', (tester) async {
    final teams = FlakyTeamsRepository()..failure = const ApiException();
    await open(tester, teams: teams);

    expect(find.text('No se puede conectar con el servidor.'), findsOneWidget);

    teams.failure = null;
    await tester.tap(find.text('Reintentar'));
    await tester.pumpAndSettle();

    expect(find.text('Tus equipos'), findsOneWidget);
  });
}
