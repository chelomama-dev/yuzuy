import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/data/teams_repository.dart';

/// In-memory data for `--dart-define=DEMO=true`, shaped like the API responses.
class FakeTeamsRepository implements TeamsRepository {
  FakeTeamsRepository({
    DateTime Function()? clock,
    this.latency = Duration.zero,
  }) : _clock = clock ?? DateTime.now {
    _seed();
  }

  final DateTime Function() _clock;
  final Duration latency;
  final _teams = <String, TeamDetail>{};
  final _invitations = <Invitation>[];
  var _createdTeams = 0;
  var _timeZone = 'Europe/Madrid';
  var _timeZoneChosen = true;
  String? _language;
  String? _quietHoursStart = '23:00';
  String? _quietHoursEnd = '07:30';
  var _emailAlertsEnabled = true;

  DateTime get _now => _clock().toUtc();

  /// Starts like a fresh account: no language, `UTC` not yet chosen.
  void resetProfileDefaults() {
    _timeZone = 'UTC';
    _timeZoneChosen = false;
    _language = null;
  }

  /// Null arguments keep the current value.
  void setPreferences({
    String? timeZone,
    String? language,
    ({String? start, String? end})? quietHours,
    bool? emailAlertsEnabled,
  }) {
    if (timeZone != null) {
      _timeZone = timeZone;
      _timeZoneChosen = true;
    }
    _language = language ?? _language;
    if (quietHours != null) {
      _quietHoursStart = quietHours.start;
      _quietHoursEnd = quietHours.end;
    }
    _emailAlertsEnabled = emailAlertsEnabled ?? _emailAlertsEnabled;
  }

  TeamMember _myself(TeamRole role) => TeamMember(
    userId: DemoIds.me,
    displayName: 'Ada Lovelace',
    email: 'ada@getyuzuy.com',
    role: role,
    joinedAt: _now,
  );

  void _seed() {
    TeamMember member(String id, String name, TeamRole role) => TeamMember(
      userId: id,
      displayName: name,
      email: '${name.split(' ').first.toLowerCase()}@getyuzuy.com',
      role: role,
      joinedAt: _now.subtract(const Duration(days: 40)),
    );

    _teams[DemoIds.coreTeam] = TeamDetail(
      teamId: DemoIds.coreTeam,
      name: 'Core API',
      createdAt: _now.subtract(const Duration(days: 90)),
      members: [
        _myself(TeamRole.admin),
        member('u-grace', 'Grace Hopper', TeamRole.member),
        member('u-linus', 'Linus Pauling', TeamRole.member),
      ],
    );
    _teams[DemoIds.webTeam] = TeamDetail(
      teamId: DemoIds.webTeam,
      name: 'Marketing Web',
      createdAt: _now.subtract(const Duration(days: 30)),
      members: [
        member('u-margaret', 'Margaret Hamilton', TeamRole.admin),
        _myself(TeamRole.member),
      ],
    );
    _invitations.add(
      Invitation(
        invitationId: DemoIds.stagingInvitation,
        team: const TeamRef(teamId: DemoIds.stagingTeam, name: 'Staging'),
        invitedBy: 'Grace',
        expiresAt: _now.add(const Duration(days: 6)),
      ),
    );
  }

  Future<void> _delay() async {
    if (latency > Duration.zero) await Future<void>.delayed(latency);
  }

  @override
  Future<Me> getMe() async {
    await _delay();
    final teams = [
      for (final team in _teams.values)
        TeamSummary(
          teamId: team.teamId,
          name: team.name,
          role: team.members.firstWhere((m) => m.userId == DemoIds.me).role,
          memberCount: team.members.length,
        ),
    ]..sort((a, b) => a.name.toLowerCase().compareTo(b.name.toLowerCase()));

    return Me(
      userId: DemoIds.me,
      displayName: 'Ada Lovelace',
      email: 'ada@getyuzuy.com',
      timeZone: _timeZone,
      quietHoursStart: _quietHoursStart,
      quietHoursEnd: _quietHoursEnd,
      teams: teams,
      invitations: List.of(_invitations),
      emailAlertsEnabled: _emailAlertsEnabled,
      language: _language,
      timeZoneChosen: _timeZoneChosen,
    );
  }

  @override
  Future<TeamDetail> createTeam(String name) async {
    await _delay();
    final trimmed = name.trim();
    if (trimmed.isEmpty || trimmed.length > 80) {
      throw const ApiException(
        statusCode: 400,
        errors: {
          'name': ['Name must be 1-80 characters.'],
        },
      );
    }
    final id = 'demo-team-${++_createdTeams}';
    return _teams[id] = TeamDetail(
      teamId: id,
      name: trimmed,
      createdAt: _now,
      members: [_myself(TeamRole.admin)],
    );
  }

  @override
  Future<TeamDetail> getTeam(String teamId) async {
    await _delay();
    return _teams[teamId] ?? (throw const ApiException(statusCode: 404));
  }

  Invitation _takeInvitation(String invitationId) {
    final index = _invitations.indexWhere(
      (i) => i.invitationId == invitationId,
    );
    if (index < 0) throw const ApiException(statusCode: 404);
    return _invitations.removeAt(index);
  }

  @override
  Future<TeamDetail> acceptInvitation(String invitationId) async {
    await _delay();
    final invitation = _takeInvitation(invitationId);
    return _teams[invitation.team.teamId] = TeamDetail(
      teamId: invitation.team.teamId,
      name: invitation.team.name,
      createdAt: _now.subtract(const Duration(days: 12)),
      members: [
        TeamMember(
          userId: 'u-grace',
          displayName: 'Grace Hopper',
          email: 'grace@getyuzuy.com',
          role: TeamRole.admin,
          joinedAt: _now.subtract(const Duration(days: 12)),
        ),
        _myself(TeamRole.member),
      ],
    );
  }

  @override
  Future<void> declineInvitation(String invitationId) async {
    await _delay();
    _takeInvitation(invitationId);
  }
}
