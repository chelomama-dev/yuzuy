using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Yuzuy.Application.Common;

namespace Yuzuy.Api.Auth;

/// <summary>
/// Store-review sign-in without the Entra email code (ADR 0005). Off unless
/// <c>ReviewerAccess:Enabled</c> is <c>true</c>; the values come from Key Vault in production.
/// </summary>
public sealed class ReviewerAccessOptions
{
    public const string Section = "ReviewerAccess";

    public bool Enabled { get; init; }

    public string? Email { get; init; }

    public string? Password { get; init; }

    /// <summary>Base64 HMAC key of at least 32 bytes. Rotating it invalidates every issued token.</summary>
    public string? SigningKey { get; init; }

    public int TokenLifetimeMinutes { get; init; } = 24 * 60;

    public static ReviewerAccessOptions Load(IConfiguration configuration)
    {
        var options = configuration.GetSection(Section).Get<ReviewerAccessOptions>() ?? new ReviewerAccessOptions();
        if (!options.Enabled)
        {
            return options;
        }

        if (string.IsNullOrWhiteSpace(options.Email) || string.IsNullOrWhiteSpace(options.Password))
        {
            throw new InvalidOperationException(
                "ReviewerAccess:Email and ReviewerAccess:Password must be set when ReviewerAccess:Enabled is true.");
        }

        if (options.Password.Length < 12)
        {
            throw new InvalidOperationException("ReviewerAccess:Password must be at least 12 characters.");
        }

        if (options.TokenLifetimeMinutes is < 5 or > 7 * 24 * 60)
        {
            throw new InvalidOperationException("ReviewerAccess:TokenLifetimeMinutes must be between 5 and 10080.");
        }

        _ = options.GetSigningKey();
        return options;
    }

    internal SymmetricSecurityKey GetSigningKey()
    {
        byte[] key;
        try
        {
            key = Convert.FromBase64String(SigningKey ?? string.Empty);
        }
        catch (FormatException)
        {
            key = [];
        }

        if (key.Length < 32)
        {
            throw new InvalidOperationException(
                "ReviewerAccess:SigningKey must be a base64 string of at least 32 bytes.");
        }

        return new SymmetricSecurityKey(key);
    }
}

public sealed record ReviewerSignInRequest(string? Email, string? Password);

public sealed record ReviewerTokenResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt);

public sealed class ReviewerTokenService(ReviewerAccessOptions options, TimeProvider clock)
{
    public const string Scheme = "Reviewer";
    public const string Issuer = "yuzuy-reviewer";
    public const string Audience = "yuzuy-api";

    /// <summary>Never collides with an Entra <c>oid</c>, which is always a GUID.</summary>
    public const string ReviewerOid = "yuzuy-store-reviewer";

    public const string DisplayName = "Revisor de Yuzuy";

    public CallerIdentity Identity => new(ReviewerOid, options.Email, DisplayName);

    public bool CredentialsMatch(string? email, string? password)
    {
        // Hash both sides first so the comparison takes the same time whatever the input length.
        var emailMatches = FixedTimeEquals(email?.Trim().ToLowerInvariant(), options.Email!.Trim().ToLowerInvariant());
        var passwordMatches = FixedTimeEquals(password, options.Password);
        return emailMatches & passwordMatches;
    }

    public ReviewerTokenResponse IssueToken()
    {
        var now = clock.GetUtcNow();
        var expiresAt = now.AddMinutes(options.TokenLifetimeMinutes);

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(options.GetSigningKey(), SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim("oid", ReviewerOid),
                new Claim("sub", ReviewerOid),
                new Claim("email", options.Email!.Trim()),
                new Claim("name", DisplayName),
                new Claim("scp", "access_as_user"),
                new Claim("jti", Guid.NewGuid().ToString())
            ])
        });

        return new ReviewerTokenResponse(token, "Bearer", expiresAt);
    }

    /// <summary>True when the request carries a bearer token issued by this API (not validated here).</summary>
    public static bool IsReviewerToken(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var raw = header["Bearer ".Length..].Trim();
        var handler = new JsonWebTokenHandler();
        if (!handler.CanReadToken(raw))
        {
            return false;
        }

        try
        {
            return string.Equals(handler.ReadJsonWebToken(raw).Issuer, Issuer, StringComparison.Ordinal);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool FixedTimeEquals(string? left, string? right) =>
        CryptographicOperations.FixedTimeEquals(
            SHA256.HashData(Encoding.UTF8.GetBytes(left ?? string.Empty)),
            SHA256.HashData(Encoding.UTF8.GetBytes(right ?? string.Empty)));
}
