using System.Net;
using Yuzuy.Application.Checks;

namespace Yuzuy.Infrastructure.Checks;

/// <summary>
/// Reads the lists hayahora.futbol publishes, one per operator, with an address per line and empty when nothing is
/// blocked. Volunteers measure them from home connections: they ask not to poll more than needed and don't promise a
/// stable format, so anything unexpected fails the whole read instead of passing for "nothing is blocked".
/// </summary>
public sealed class SpainBlockFeed(HttpClient http, TimeProvider clock)
{
    public const string BaseUrl = "https://hayahora.futbol/estado/";
    public const int MaxListBytes = 1024 * 1024;

    /// <summary>They rewrite the lists every few minutes. An older one means that their monitor has stopped.</summary>
    public static readonly TimeSpan MaxListAge = TimeSpan.FromHours(1);

    private static readonly (string Name, string File)[] Operators =
    [
        ("Movistar", "blocked-movistar.txt"),
        ("Vodafone", "blocked-vodafone.txt"),
        ("Orange", "blocked-orange.txt"),
        ("MásMóvil", "blocked-masmovil.txt"),
        ("DIGI", "blocked-digi.txt")
    ];

    public async Task<IReadOnlyList<OperatorBlocks>> ReadAsync(CancellationToken ct)
    {
        var blocks = new List<OperatorBlocks>(Operators.Length);
        foreach (var (name, file) in Operators)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + file);
            request.Headers.TryAddWithoutValidation("User-Agent", "Yuzuy-Monitor/1.0 (+https://getyuzuy.com)");
            using var response = await http.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();

            if (response.Content.Headers.LastModified is { } modified && clock.GetUtcNow() - modified > MaxListAge)
            {
                throw new InvalidDataException($"{file} has not changed since {modified:u}.");
            }

            blocks.Add(Parse(name, await response.Content.ReadAsStringAsync(ct)));
        }

        return blocks;
    }

    public static OperatorBlocks Parse(string operatorName, string text)
    {
        var addresses = new HashSet<IPAddress>();
        var networks = new List<IPNetwork>();
        foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.StartsWith('#'))
            {
                continue;
            }

            if (IPAddress.TryParse(line, out var address))
            {
                addresses.Add(address);
            }
            else if (IPNetwork.TryParse(line, out var network))
            {
                networks.Add(network);
            }
            else
            {
                throw new InvalidDataException($"The list of {operatorName} has a line that is not an address.");
            }
        }

        return new OperatorBlocks(operatorName, addresses, networks);
    }
}
