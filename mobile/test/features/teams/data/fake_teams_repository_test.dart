import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

void main() {
  late FakeTeamsRepository repository;
  final now = DateTime.utc(2026, 11, 30, 18);

  setUp(() {
    repository = FakeTeamsRepository(clock: () => now);
  });

  Matcher throwsStatus(int status) => throwsA(
    isA<ApiException>().having((e) => e.statusCode, 'statusCode', status),
  );

  test('seeds teams ordered by name and one pending invitation', () async {
    final me = await repository.getMe();

    expect(me.teams.map((t) => t.name), ['Core API', 'Marketing Web']);
    expect(me.invitations.single.team.name, 'Staging');
    expect(me.invitations.single.expiresAt.isAfter(now), isTrue);
  });

  test('createTeam trims the name and makes the caller admin', () async {
    final team = await repository.createTeam('  Datos  ');
    final me = await repository.getMe();

    expect(team.name, 'Datos');
    expect(team.members.single.role, TeamRole.admin);
    expect(me.teams.map((t) => t.name), ['Core API', 'Datos', 'Marketing Web']);
  });

  test('createTeam validates the length', () async {
    expect(() => repository.createTeam('   '), throwsStatus(400));
    expect(() => repository.createTeam('a' * 81), throwsStatus(400));
  });

  test('accepting an invitation joins as member and removes it', () async {
    final invitation = (await repository.getMe()).invitations.single;

    final team = await repository.acceptInvitation(invitation.invitationId);
    final me = await repository.getMe();

    expect(team.name, 'Staging');
    expect(me.invitations, isEmpty);
    expect(
      me.teams.singleWhere((t) => t.name == 'Staging').role,
      TeamRole.member,
    );
  });

  test('declining removes the invitation without joining', () async {
    final invitation = (await repository.getMe()).invitations.single;

    await repository.declineInvitation(invitation.invitationId);
    final me = await repository.getMe();

    expect(me.invitations, isEmpty);
    expect(me.teams, hasLength(2));
    expect(
      () => repository.acceptInvitation(invitation.invitationId),
      throwsStatus(404),
    );
  });

  test('unknown teams are 404', () {
    expect(() => repository.getTeam('nope'), throwsStatus(404));
  });

  test('members are ordered admins first', () async {
    final me = await repository.getMe();
    final team = await repository.getTeam(me.teams.first.teamId);

    expect(team.members, hasLength(me.teams.first.memberCount));
    expect(team.members.first.role, TeamRole.admin);
  });
}
