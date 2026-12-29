using System.Text.Json;
using System.Text.Json.Nodes;

namespace Yuzuy.Cli;

/// <summary><c>YUZUY_TOKEN</c> wins over the token that <c>yuzuy login</c> saved.</summary>
internal sealed class Credentials(CliHost host)
{
    public const string TokenVariable = "YUZUY_TOKEN";
    public const string ApiUrlVariable = "YUZUY_API_URL";
    private const string DefaultApiUrl = "https://api.getyuzuy.com";

    public string FilePath { get; } = Path.Combine(host.ConfigDirectory, "credentials.json");

    public Uri ApiUrl()
    {
        var text = host.GetEnvironmentVariable(ApiUrlVariable);
        if (string.IsNullOrWhiteSpace(text))
        {
            return new Uri(DefaultApiUrl);
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var url)
            || !(url.Scheme == Uri.UriSchemeHttps || (url.Scheme == Uri.UriSchemeHttp && url.IsLoopback)))
        {
            throw new CliException(ExitCodes.Usage, $"{ApiUrlVariable} must be an https URL (http only for localhost).");
        }

        return url;
    }

    public string RequireToken()
    {
        var token = host.GetEnvironmentVariable(TokenVariable)?.Trim();
        if (string.IsNullOrEmpty(token))
        {
            token = ReadSaved();
        }

        return string.IsNullOrEmpty(token)
            ? throw new CliException(ExitCodes.Auth, $"Not signed in. Run 'yuzuy login' or set {TokenVariable}.")
            : token;
    }

    public void Save(string token)
    {
        Directory.CreateDirectory(host.ConfigDirectory);
        // A new file every time: the mode only applies on creation, and an existing one could be readable by others.
        var temporary = FilePath + "." + Path.GetRandomFileName();
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using (var writer = new StreamWriter(temporary, options))
        {
            writer.Write(new JsonObject { ["token"] = token }.ToJsonString());
        }

        File.Move(temporary, FilePath, overwrite: true);
    }

    public bool Delete()
    {
        if (!File.Exists(FilePath))
        {
            return false;
        }

        File.Delete(FilePath);
        return true;
    }

    private string? ReadSaved()
    {
        try
        {
            return (string?)JsonNode.Parse(File.ReadAllText(FilePath))?["token"];
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            throw new CliException(ExitCodes.Auth, $"Could not read {FilePath}. Run 'yuzuy login' again.");
        }
    }
}
