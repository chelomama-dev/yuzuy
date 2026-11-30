import 'package:yuzuy/features/teams/data/team_models.dart';

/// Profile, teams and invitations. Failures throw `ApiException`.
abstract interface class TeamsRepository {
  Future<Me> getMe();

  Future<TeamDetail> createTeam(String name);

  Future<TeamDetail> getTeam(String teamId);

  Future<TeamDetail> acceptInvitation(String invitationId);

  Future<void> declineInvitation(String invitationId);
}
