using System.Security.Claims;
using Yuzuy.Application.Common;

namespace Yuzuy.Api.Auth;

public static class CallerIdentityExtensions
{
    public static CallerIdentity GetCallerIdentity(this ClaimsPrincipal user)
    {
        var oid = user.FindFirstValue("oid")
            ?? user.FindFirstValue("http://schemas.microsoft.com/identity/claims/objectidentifier")
            ?? user.FindFirstValue("sub")
            ?? throw new InvalidOperationException("Authenticated user is missing an object identifier (oid) claim.");

        var email = user.FindFirstValue("email")
            ?? user.FindFirstValue(ClaimTypes.Email)
            ?? user.FindFirstValue("preferred_username");

        var name = user.FindFirstValue("name")
            ?? user.FindFirstValue(ClaimTypes.Name);

        return new CallerIdentity(oid, email, name);
    }
}
