using System.Net;
using Yuzuy.Application.Alerts.Email;
using Yuzuy.Application.Checks;
using Yuzuy.Infrastructure.Checks;

namespace Yuzuy.Worker;

/// <summary>
/// Keeps <see cref="SpainBlockList"/> up to date. <c>SpainBlocks:Enabled=false</c> turns the feature off without a new
/// image, in case the source asks us to stop or publishes wrong data.
/// </summary>
public sealed class SpainBlockListWorker(
    SpainBlockFeed feed,
    SpainBlockList list,
    EmailOptions urls,
    TimeProvider clock,
    IConfiguration configuration,
    ILogger<SpainBlockListWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("SpainBlocks:Enabled", true))
        {
            logger.LogInformation("The list of addresses blocked in Spain is turned off.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var blocks = await feed.ReadAsync(stoppingToken);
                list.Replace(blocks, await ResolveOwnApiAsync(stoppingToken));
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                // Expected now and then from a site run by volunteers. The list says "unknown" once it is too old.
                logger.LogWarning(ex, "Could not refresh the list of addresses blocked in Spain.");
            }

            await Task.Delay(Interval, clock, stoppingToken);
        }
    }

    private async Task<IPAddress[]> ResolveOwnApiAsync(CancellationToken ct)
    {
        try
        {
            return await Dns.GetHostAddressesAsync(new Uri(urls.ApiBaseUrl).Host, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Could not resolve our own API to look for blocks.");
            return [];
        }
    }
}
