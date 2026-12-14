namespace Yuzuy.Application.Me;

public sealed record MeResponse(
    Guid UserId,
    string? DisplayName,
    string? Email,
    string? Language,
    string TimeZone,
    bool TimeZoneChosen,
    string? QuietHoursStart,
    string? QuietHoursEnd,
    bool EmailAlertsEnabled,
    IReadOnlyList<UserTeamSummary> Teams,
    IReadOnlyList<UserInvitationSummary> Invitations);

public sealed record UserTeamSummary(
    Guid TeamId,
    string Name,
    string Role,
    int MemberCount);

public sealed record UserInvitationSummary(
    Guid InvitationId,
    InvitationTeamRef Team,
    string? InvitedBy,
    DateTimeOffset ExpiresAt);

public sealed record InvitationTeamRef(
    Guid TeamId,
    string Name);

public sealed record UpdateMeRequest(
    string? TimeZone,
    string? Language,
    string? QuietHoursStart,
    string? QuietHoursEnd,
    bool HasQuietHoursStart = false,
    bool HasQuietHoursEnd = false,
    bool? EmailAlertsEnabled = null);

public sealed record RegisterDeviceRequest(
    string Platform,
    string PushToken);
