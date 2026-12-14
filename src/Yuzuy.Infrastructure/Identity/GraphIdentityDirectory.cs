using System.Net;
using System.Net.Http.Headers;
using Azure.Core;
using Yuzuy.Application.Me.IdentityDeletions;

namespace Yuzuy.Infrastructure.Identity;

/// <summary>
/// Deletes Entra External ID users through Microsoft Graph with the <c>yuzuy-graph</c> app registration (ADR 0011):
/// a soft delete (<c>User.ReadWrite.All</c>) and then a permanent delete from the recycle bin
/// (<c>User.DeleteRestore.All</c>). Plain HTTP: two calls don't justify the Graph SDK.
/// </summary>
public sealed class GraphIdentityDirectory(HttpClient http, TokenCredential credential, TimeSpan? purgeRetryDelay = null)
    : IIdentityDirectory
{
    public static readonly Uri GraphBaseAddress = new("https://graph.microsoft.com/v1.0/");

    /// <summary>A soft-deleted user takes a few seconds to show up in the recycle bin (seen 2026-12-14).</summary>
    public const int PurgeAttempts = 4;

    private readonly TimeSpan _purgeRetryDelay = purgeRetryDelay ?? TimeSpan.FromSeconds(5);

    private static readonly string[] Scopes = ["https://graph.microsoft.com/.default"];

    public async Task DeleteUserAsync(Guid entraOid, CancellationToken ct)
    {
        var token = await credential.GetTokenAsync(new TokenRequestContext(Scopes), ct);
        var id = entraOid.ToString("D");

        var softDeleted = await DeleteAsync($"users/{id}", token.Token, ct);
        var purged = await DeleteAsync($"directory/deletedItems/{id}", token.Token, ct);

        // Right after a soft delete the recycle bin may not show the user yet: wait a little, and if it still isn't
        // there let the queue try again later instead of leaving it for 30 days. When the user was not found by either
        // call it is already gone for good.
        for (var attempt = 1; softDeleted && !purged && attempt < PurgeAttempts; attempt++)
        {
            await Task.Delay(_purgeRetryDelay, ct);
            purged = await DeleteAsync($"directory/deletedItems/{id}", token.Token, ct);
        }

        if (softDeleted && !purged)
        {
            throw new InvalidOperationException("The user is not in the recycle bin yet.");
        }
    }

    /// <summary>True when Graph deleted it now; false when it was not there (404).</summary>
    private async Task<bool> DeleteAsync(string path, string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, new Uri(GraphBaseAddress, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return false;
        }

        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new HttpRequestException(
                $"Graph DELETE {path.Split('/')[0]} answered {(int)response.StatusCode}: {Truncate(body)}",
                inner: null,
                response.StatusCode);
        }

        return true;
    }

    private static string Truncate(string text) => text.Length <= 500 ? text : text[..500];
}
