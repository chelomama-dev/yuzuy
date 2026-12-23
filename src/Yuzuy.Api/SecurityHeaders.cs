namespace Yuzuy.Api;

public static class SecurityHeaders
{
    /// <summary>
    /// Adds the headers when the response starts, so error responses keep them: the exception handler clears whatever
    /// was set before. The API only serves data, so its content policy allows nothing.
    /// </summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) => app.Use((context, next) =>
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            headers.StrictTransportSecurity = "max-age=31536000";
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "no-referrer";
            // Answers are personal: neither Cloudflare nor a browser may keep them.
            headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        return next(context);
    });
}
