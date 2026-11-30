import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/features/teams/data/http_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

import '../../../support/contract_examples.dart';
import '../../../support/fake_http_adapter.dart';

void main() {
  late FakeHttpAdapter adapter;
  late HttpTeamsRepository repository;

  setUp(() {
    adapter = FakeHttpAdapter();
    repository = HttpTeamsRepository(fakeApiClient(adapter));
  });

  test('getMe parses the contract example', () async {
    adapter.json = meJson;

    final me = await repository.getMe();

    expect(adapter.last.method, 'GET');
    expect(adapter.last.path, '/api/me');
    expect(me.displayName, 'Ada Lovelace');
    expect(me.teams.single.role, TeamRole.admin);
    expect(me.teams.single.memberCount, 3);
    expect(me.invitations.single.team.name, 'Staging');
    expect(me.invitations.single.expiresAt, DateTime.utc(2026, 12, 7, 16));
  });

  test('createTeam posts the name', () async {
    adapter
      ..status = 201
      ..json = teamJson;

    final team = await repository.createTeam('Core API');

    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, '/api/teams');
    expect(adapter.lastBody, {'name': 'Core API'});
    expect(team.members.single.role, TeamRole.admin);
  });

  test('getTeam reads the team', () async {
    adapter.json = teamJson;

    await repository.getTeam(teamId);

    expect(adapter.last.path, '/api/teams/$teamId');
  });

  test('accept and decline use the invitation routes', () async {
    adapter.json = teamJson;
    await repository.acceptInvitation(invitationId);
    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, '/api/invitations/$invitationId/accept');

    adapter
      ..status = 204
      ..json = null;
    await repository.declineInvitation(invitationId);
    expect(adapter.last.method, 'POST');
    expect(adapter.last.path, '/api/invitations/$invitationId/decline');
  });
}
