import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/http_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/data/teams_repository.dart';

final teamsRepositoryProvider = Provider<TeamsRepository>(
  (ref) => ref.watch(appConfigProvider).demoMode
      ? FakeTeamsRepository(latency: demoLatency)
      : HttpTeamsRepository(ref.watch(apiClientProvider)),
);

/// Profile, teams and pending invitations of the signed-in user.
final meProvider = AsyncNotifierProvider<MeNotifier, Me>(MeNotifier.new);

class MeNotifier extends AsyncNotifier<Me> {
  @override
  Future<Me> build() => ref.watch(teamsRepositoryProvider).getMe();

  TeamsRepository get _repository => ref.read(teamsRepositoryProvider);

  /// Refetches. A failure stays in the state, next to the previous data.
  Future<void> reload() async {
    ref.invalidateSelf();
    try {
      await future;
    } on Object {
      // Shown by whoever watches the provider.
    }
  }

  Future<void> createTeam(String name) async {
    final team = await _repository.createTeam(name);
    await reload();
    ref.read(selectedTeamIdProvider.notifier).select(team.teamId);
  }

  Future<TeamDetail> accept(String invitationId) async {
    final team = await _repository.acceptInvitation(invitationId);
    await reload();
    return team;
  }

  Future<void> decline(String invitationId) async {
    await _repository.declineInvitation(invitationId);
    await reload();
  }

  void applyProfile(Me updated) {
    state = AsyncData(updated);
  }
}

final selectedTeamIdProvider = NotifierProvider<SelectedTeamNotifier, String?>(
  SelectedTeamNotifier.new,
);

class SelectedTeamNotifier extends Notifier<String?> {
  @override
  String? build() => null;

  void select(String teamId) => state = teamId;
}

/// The team being looked at: the selected one, or else the first.
final activeTeamProvider = Provider<TeamSummary?>((ref) {
  final teams = ref.watch(meProvider).value?.teams ?? const <TeamSummary>[];
  final selected = ref.watch(selectedTeamIdProvider);
  for (final team in teams) {
    if (team.teamId == selected) return team;
  }
  return teams.isEmpty ? null : teams.first;
});

final teamDetailProvider = FutureProvider.autoDispose
    .family<TeamDetail, String>(
      (ref, teamId) => ref.watch(teamsRepositoryProvider).getTeam(teamId),
    );
