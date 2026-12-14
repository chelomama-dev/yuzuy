using System.Globalization;
using Yuzuy.Domain.Users;

namespace Yuzuy.Application.Common;

/// <summary>
/// The <c>ProblemDetails.detail</c> messages the apps show to people as they are, in the language of the current
/// request (<see cref="CultureInfo.CurrentUICulture"/>, set from <c>Accept-Language</c>; ADR 0010).
/// Messages for developers (validation, not found) stay in English.
/// </summary>
public static class UserMessages
{
    private static bool IsSpanish =>
        UserLanguages.Resolve(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == UserLanguages.Spanish;

    public static string TeamMonitorLimit(int max) => IsSpanish
        ? $"El equipo ha alcanzado el límite de {max} monitores."
        : $"The team has reached its limit of {max} monitors.";

    public static string ProjectNameTaken => IsSpanish
        ? "Ya existe un proyecto con ese nombre en el equipo."
        : "There is already a project with that name in the team.";

    public static string AlreadyTeamMember => IsSpanish
        ? "Esa persona ya forma parte del equipo."
        : "That person is already a member of the team.";

    public static string TeamNeedsAnAdmin => IsSpanish
        ? "El equipo debe tener al menos un administrador."
        : "The team must have at least one admin.";

    public static string AssignAdminBeforeLeaving => IsSpanish
        ? "Asigna otro administrador antes de salir del equipo."
        : "Make someone else an admin before leaving the team.";

    public static string InvitationAlreadyPending => IsSpanish
        ? "Ya existe una invitación pendiente para ese correo."
        : "There is already a pending invitation for that email.";

    public static string IncidentAlreadyResolved => IsSpanish
        ? "El incidente ya está resuelto."
        : "The incident is already resolved.";

    public static string ManualCheckDailyLimit(int max) => IsSpanish
        ? $"Has alcanzado el límite de {max} comprobaciones manuales al día. Se renueva a las 00:00 UTC."
        : $"You have reached the limit of {max} manual checks per day. It resets at 00:00 UTC.";

    public static string InvalidUnsubscribeLink => IsSpanish
        ? "El enlace para darte de baja no es válido."
        : "The unsubscribe link is not valid.";
}
