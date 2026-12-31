namespace Yuzuy.Application.Alerts;

public static class AlertLinks
{
    /// <summary>The incident in the web app, or the monitor for alerts that have none. On Android it opens the app.</summary>
    public static string View(string webAppBaseUrl, Guid teamId, Guid monitorId, Guid? incidentId)
    {
        var page = incidentId is { } id ? $"incidents/{id}" : $"monitors/{monitorId}";
        return $"{webAppBaseUrl.TrimEnd('/')}/{page}?teamId={teamId}";
    }
}
