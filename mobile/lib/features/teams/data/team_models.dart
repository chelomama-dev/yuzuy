import 'package:json_annotation/json_annotation.dart';

part 'team_models.g.dart';

enum TeamRole { admin, member }

/// The signed-in user (`GET /api/me`).
@JsonSerializable(createToJson: false)
class Me {
  const Me({
    required this.userId,
    required this.displayName,
    required this.email,
    required this.timeZone,
    required this.quietHoursStart,
    required this.quietHoursEnd,
    required this.teams,
    required this.invitations,
    this.emailAlertsEnabled = true,
    this.language,
    this.timeZoneChosen = true,
  });

  factory Me.fromJson(Map<String, dynamic> json) => _$MeFromJson(json);

  final String userId;
  final String? displayName;
  final String? email;
  final String timeZone;
  final String? quietHoursStart;
  final String? quietHoursEnd;
  final List<TeamSummary> teams;
  final List<Invitation> invitations;

  /// Whether alerts are also emailed (ADR 0009). An older API without the
  /// field counts as on, its default.
  @JsonKey(defaultValue: true)
  final bool emailAlertsEnabled;

  /// `en` or `es`; null until the user (or this app) picks one (ADR 0010).
  final String? language;

  /// False while [timeZone] is still the `UTC` default, so the app can send
  /// the device one. An older API without the field counts as chosen.
  @JsonKey(defaultValue: true)
  final bool timeZoneChosen;
}

@JsonSerializable(createToJson: false)
class TeamSummary {
  const TeamSummary({
    required this.teamId,
    required this.name,
    required this.role,
    required this.memberCount,
  });

  factory TeamSummary.fromJson(Map<String, dynamic> json) =>
      _$TeamSummaryFromJson(json);

  final String teamId;
  final String name;
  @JsonKey(unknownEnumValue: TeamRole.member)
  final TeamRole role;
  final int memberCount;
}

@JsonSerializable(createToJson: false)
class Invitation {
  const Invitation({
    required this.invitationId,
    required this.team,
    required this.invitedBy,
    required this.expiresAt,
  });

  factory Invitation.fromJson(Map<String, dynamic> json) =>
      _$InvitationFromJson(json);

  final String invitationId;
  final TeamRef team;
  final String? invitedBy;
  final DateTime expiresAt;
}

@JsonSerializable(createToJson: false)
class TeamRef {
  const TeamRef({required this.teamId, required this.name});

  factory TeamRef.fromJson(Map<String, dynamic> json) =>
      _$TeamRefFromJson(json);

  final String teamId;
  final String name;
}

/// A team and its members (`GET /api/teams/{teamId}`).
@JsonSerializable(createToJson: false)
class TeamDetail {
  const TeamDetail({
    required this.teamId,
    required this.name,
    required this.createdAt,
    required this.members,
  });

  factory TeamDetail.fromJson(Map<String, dynamic> json) =>
      _$TeamDetailFromJson(json);

  final String teamId;
  final String name;
  final DateTime createdAt;
  final List<TeamMember> members;
}

@JsonSerializable(createToJson: false)
class TeamMember {
  const TeamMember({
    required this.userId,
    required this.displayName,
    required this.email,
    required this.role,
    required this.joinedAt,
  });

  factory TeamMember.fromJson(Map<String, dynamic> json) =>
      _$TeamMemberFromJson(json);

  final String userId;
  final String? displayName;
  final String? email;
  @JsonKey(unknownEnumValue: TeamRole.member)
  final TeamRole role;
  final DateTime joinedAt;
}
