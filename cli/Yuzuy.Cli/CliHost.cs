namespace Yuzuy.Cli;

/// <summary>Everything the CLI takes from the machine, so tests can replace it.</summary>
internal sealed record CliHost(
    HttpMessageHandler Http,
    TextReader In,
    TextWriter Out,
    TextWriter Error,
    bool IsInteractive,
    Func<string> ReadSecret,
    Func<string, string?> GetEnvironmentVariable,
    string ConfigDirectory)
{
    public static CliHost FromSystem(HttpMessageHandler http) => new(
        http,
        Console.In,
        Console.Out,
        Console.Error,
        !Console.IsInputRedirected && !Console.IsErrorRedirected,
        ReadSecretFromConsole,
        Environment.GetEnvironmentVariable,
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "yuzuy"));

    private static string ReadSecretFromConsole()
    {
        var text = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.Error.WriteLine();
                return text.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                text.Length = Math.Max(0, text.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                text.Append(key.KeyChar);
            }
        }
    }
}
