using System.Net;
using Yuzuy.Application.Alerts;
using Yuzuy.Application.Checks;
using Yuzuy.Infrastructure.Checks;

namespace Yuzuy.UnitTests;

public sealed class SpainBlockTests
{
    private static readonly IPAddress Shared = IPAddress.Parse("188.114.96.5");
    private static readonly IPAddress Other = IPAddress.Parse("93.184.216.34");
    private readonly ManualClock _clock = new();

    [Fact]
    public void List_NamesOnlyTheOperatorsThatBlockOneOfTheAddresses()
    {
        var list = new SpainBlockList(_clock);
        Assert.False(list.IsActive);
        Assert.Null(list.OperatorsBlocking([Shared]));

        list.Replace([Blocks("Movistar", "188.114.96.5"), Blocks("Orange", ""), Blocks("DIGI", "188.114.96.0/24")], []);

        Assert.Equal(["Movistar", "DIGI"], list.OperatorsBlocking([Other, Shared]));
        Assert.Equal([], list.OperatorsBlocking([Other]));
        // Without an address (the DNS failed) there is nothing to compare.
        Assert.Null(list.OperatorsBlocking([]));
    }

    [Fact]
    public void List_ThatStopsRefreshing_IsUnknown_NotUnblocked()
    {
        var list = new SpainBlockList(_clock);
        list.Replace([Blocks("Movistar", "")], []);

        _clock.Now += SpainBlockList.MaxAge + TimeSpan.FromSeconds(1);

        Assert.True(list.IsActive);
        Assert.Null(list.OperatorsBlocking([Shared]));
    }

    [Fact]
    public void List_RemembersWhenOurOwnApiWasLastBlocked()
    {
        var list = new SpainBlockList(_clock);
        var start = _clock.Now;
        list.Replace([Blocks("DIGI", "188.114.96.5")], [Shared]);
        _clock.Now += TimeSpan.FromMinutes(5);
        list.Replace([Blocks("DIGI", "")], [Shared]);

        Assert.Equal(["DIGI"], list.OwnApiBlockedSince(start));
        Assert.Empty(list.OwnApiBlockedSince(start.AddMinutes(1)));
    }

    [Fact]
    public async Task Feed_ReadsOneListPerOperator()
    {
        var feed = Feed(path => path.Contains("digi", StringComparison.Ordinal) ? "188.114.96.5\r\n2606:4700::1\n" : "");

        var blocks = await feed.ReadAsync(CancellationToken.None);

        Assert.Equal(["Movistar", "Vodafone", "Orange", "MásMóvil", "DIGI"], blocks.Select(b => b.Operator));
        Assert.Equal(["DIGI"], blocks.Where(b => b.Contains(Shared)).Select(b => b.Operator));
    }

    [Fact]
    public async Task Feed_WithAnythingUnexpected_Fails()
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => Feed(_ => "<html></html>").ReadAsync(CancellationToken.None));
        await Assert.ThrowsAsync<InvalidDataException>(
            () => Feed(_ => "", modified: _clock.Now.AddHours(-2)).ReadAsync(CancellationToken.None));
        await Assert.ThrowsAsync<HttpRequestException>(
            () => Feed(_ => "", status: HttpStatusCode.NotFound).ReadAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData("en", "Blocked in Spain: Shop", "Movistar, DIGI")]
    [InlineData("es", "Bloqueado en España: Shop", "Movistar, DIGI")]
    public void Push_NamesTheOperators(string language, string title, string operators)
    {
        var alert = new AlertEvent(
            AlertEventType.BlockedInSpain, Guid.NewGuid(), Guid.NewGuid(), "Shop", BlockedBy: ["Movistar", "DIGI"]);

        var message = AlertDispatcher.BuildMessage(alert, language);

        Assert.Equal(title, message.Title);
        Assert.Contains(operators, message.Body);
        Assert.Equal("blocked_in_spain", message.Data["type"]);
    }

    private static OperatorBlocks Blocks(string name, string text) => SpainBlockFeed.Parse(name, text);

    private SpainBlockFeed Feed(
        Func<string, string> body, DateTimeOffset? modified = null, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new HttpClient(new StubHandler(request =>
        {
            var content = new StringContent(body(request.RequestUri!.AbsolutePath));
            content.Headers.LastModified = modified ?? _clock.Now;
            return new HttpResponseMessage(status) { Content = content };
        })), _clock);

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(respond(request));
    }

    private sealed class ManualClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
