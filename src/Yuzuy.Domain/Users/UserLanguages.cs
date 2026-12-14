namespace Yuzuy.Domain.Users;

/// <summary>The languages Yuzuy is translated to (ADR 0010).</summary>
public static class UserLanguages
{
    public const string English = "en";

    public const string Spanish = "es";

    /// <summary>Used when the user has not chosen one yet, or asks for one we don't have.</summary>
    public const string Default = English;

    public static readonly IReadOnlyList<string> All = [English, Spanish];

    public static bool IsSupported(string? language) => language is English or Spanish;

    /// <summary>The supported language for <paramref name="language"/>, or <see cref="Default"/>.</summary>
    public static string Resolve(string? language) => IsSupported(language) ? language! : Default;
}
