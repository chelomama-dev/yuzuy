import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/data/teams_repository.dart';

class HttpTeamsRepository implements TeamsRepository {
  HttpTeamsRepository(this._api);

  final ApiClient _api;

  @override
  Future<Me> getMe() async => Me.fromJson(await _api.getJson('/api/me'));

  @override
  Future<TeamDetail> createTeam(String name) async => TeamDetail.fromJson(
    await _api.postJson('/api/teams', body: {'name': name}),
  );

  @override
  Future<TeamDetail> getTeam(String teamId) async =>
      TeamDetail.fromJson(await _api.getJson('/api/teams/$teamId'));

  @override
  Future<TeamDetail> acceptInvitation(String invitationId) async =>
      TeamDetail.fromJson(
        await _api.postJson('/api/invitations/$invitationId/accept'),
      );

  @override
  Future<void> declineInvitation(String invitationId) =>
      _api.post('/api/invitations/$invitationId/decline');
}
