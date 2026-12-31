using System.Globalization;
using Yuzuy.Domain.Monitors;
using Yuzuy.Domain.Users;

namespace Yuzuy.Application.Alerts;

/// <summary>
/// The text of push notifications and alert emails, per <see cref="UserLanguages"/>.
/// The error summary inside them comes from the check engine and stays as it is.
/// </summary>
public abstract class AlertTexts
{
    private static readonly AlertTexts English = new EnglishAlertTexts();
    private static readonly AlertTexts Spanish = new SpanishAlertTexts();

    public static AlertTexts For(string? language) =>
        UserLanguages.Resolve(language) == UserLanguages.Spanish ? Spanish : English;

    /// <summary>The <c>lang</c> attribute of the email.</summary>
    public abstract string HtmlLang { get; }

    public abstract string MonitorLabel { get; }

    public abstract string DateLabel { get; }

    public abstract string ViewInYuzuy { get; }

    public abstract string WhyYouGetThis { get; }

    public abstract string Unsubscribe { get; }

    public abstract string FormatDate(DateTimeOffset local);

    public (string Title, string Body) Push(AlertEvent alert) => alert.Type switch
    {
        AlertEventType.IncidentOpened => (
            alert.Severity == MonitorStatus.Degraded ? Degraded(alert.MonitorName) : Down(alert.MonitorName),
            alert.ErrorSummary ?? FailureDetected),
        AlertEventType.IncidentEscalated => (Escalated(alert.MonitorName), alert.ErrorSummary ?? EscalatedBody),
        AlertEventType.IncidentResolved => (Resolved(alert.MonitorName), ResolvedBody),
        AlertEventType.SslExpiring => (SslExpiring(alert.MonitorName), SslDays(alert.SslDaysRemaining)),
        AlertEventType.BlockedInSpain => (
            BlockedInSpain(alert.MonitorName), BlockedInSpainBody(string.Join(", ", alert.BlockedBy ?? []))),
        _ => throw new ArgumentOutOfRangeException(nameof(alert), alert.Type, null)
    };

    protected abstract string Degraded(string monitor);

    protected abstract string Down(string monitor);

    protected abstract string FailureDetected { get; }

    protected abstract string Escalated(string monitor);

    protected abstract string EscalatedBody { get; }

    protected abstract string Resolved(string monitor);

    protected abstract string ResolvedBody { get; }

    protected abstract string SslExpiring(string monitor);

    protected abstract string SslDays(int? daysRemaining);

    protected abstract string BlockedInSpain(string monitor);

    protected abstract string BlockedInSpainBody(string operators);

    private sealed class EnglishAlertTexts : AlertTexts
    {
        public override string HtmlLang => "en";
        public override string MonitorLabel => "Monitor";
        public override string DateLabel => "Date";
        public override string ViewInYuzuy => "View in Yuzuy";
        public override string WhyYouGetThis => "You get this email because you are a member of a team in Yuzuy.";
        public override string Unsubscribe => "Stop getting alert emails";

        public override string FormatDate(DateTimeOffset local) =>
            local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        protected override string Degraded(string monitor) => $"Monitor degraded: {monitor}";
        protected override string Down(string monitor) => $"Monitor down: {monitor}";
        protected override string FailureDetected => "A failure was detected on the monitor.";
        protected override string Escalated(string monitor) => $"Incident escalated to down: {monitor}";
        protected override string EscalatedBody => "The monitor went from degraded to down.";
        protected override string Resolved(string monitor) => $"Incident resolved: {monitor}";
        protected override string ResolvedBody => "The monitor is responding correctly again.";
        protected override string SslExpiring(string monitor) => $"SSL certificate expiring soon: {monitor}";

        protected override string SslDays(int? daysRemaining) => daysRemaining switch
        {
            <= 0 => "The SSL certificate has expired or expires today.",
            1 => "The SSL certificate expires in 1 day.",
            _ => $"The SSL certificate expires in {daysRemaining} days."
        };

        protected override string BlockedInSpain(string monitor) => $"Blocked in Spain: {monitor}";

        protected override string BlockedInSpainBody(string operators) =>
            $"It works, but its IP address appears blocked on: {operators}. Your other monitors may be affected too.";
    }

    private sealed class SpanishAlertTexts : AlertTexts
    {
        private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-ES");

        public override string HtmlLang => "es";
        public override string MonitorLabel => "Monitor";
        public override string DateLabel => "Fecha";
        public override string ViewInYuzuy => "Ver en Yuzuy";
        public override string WhyYouGetThis => "Recibes este email porque eres miembro de un equipo en Yuzuy.";
        public override string Unsubscribe => "Dejar de recibir alertas por email";

        public override string FormatDate(DateTimeOffset local) => local.ToString("dd/MM/yyyy HH:mm", Culture);

        protected override string Degraded(string monitor) => $"Monitor degradado: {monitor}";
        protected override string Down(string monitor) => $"Monitor caído: {monitor}";
        protected override string FailureDetected => "Se detectó un fallo en el monitor.";
        protected override string Escalated(string monitor) => $"Incidente escalado a caído: {monitor}";
        protected override string EscalatedBody => "El monitor pasó de degradado a caído.";
        protected override string Resolved(string monitor) => $"Incidente resuelto: {monitor}";
        protected override string ResolvedBody => "El monitor vuelve a responder correctamente.";
        protected override string SslExpiring(string monitor) => $"Certificado SSL próximo a caducar: {monitor}";

        protected override string SslDays(int? daysRemaining) => daysRemaining switch
        {
            <= 0 => "El certificado SSL ha caducado o caduca hoy.",
            1 => "El certificado SSL caduca en 1 día.",
            _ => $"El certificado SSL caduca en {daysRemaining} días."
        };

        protected override string BlockedInSpain(string monitor) => $"Bloqueado en España: {monitor}";

        protected override string BlockedInSpainBody(string operators) =>
            $"Funciona, pero su IP aparece bloqueada en: {operators}. Puede afectar también a tus otros monitores.";
    }
}
