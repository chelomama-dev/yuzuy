namespace Yuzuy.Application.Teams;

public sealed record TeamResponse(
    Guid TeamId,
    string Name,
    DateTimeOffset CreatedAt,
    IReadOnlyList<TeamMemberDto> Members);

public sealed record TeamMemberDto(
    Guid UserId,
    string? DisplayName,
    string? Email,
    string Role,
    DateTimeOffset JoinedAt);

public sealed record TeamInvitationDto(
    Guid InvitationId,
    string Email,
    string? InvitedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt);

public sealed record TeamInvitationsResponse(
    IReadOnlyList<TeamInvitationDto> Invitations);
