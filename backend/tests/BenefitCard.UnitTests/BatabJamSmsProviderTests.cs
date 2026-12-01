using System.Net;
using System.Text;
using System.Text.Json;
using BenefitCard.Infrastructure.Sms;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace BenefitCard.UnitTests;

/// <summary>Batab Jam adapter against a fake relay (no network, fake credentials).</summary>
[Collection("batabjam")] // the adapter keeps a process-wide login cache; run these sequentially
public class BatabJamSmsProviderTests
{
    private sealed class FakeRelay : HttpMessageHandler
    {
        public readonly List<(string Path, string? Auth, JsonElement Body)> Calls = [];
        public Func<string, int, HttpResponseMessage> Respond = (_, _) => new HttpResponseMessage(HttpStatusCode.OK);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            var body = request.Content is null ? default : JsonDocument.Parse(await request.Content.ReadAsStringAsync(ct)).RootElement.Clone();
            Calls.Add((path, request.Headers.Authorization?.ToString(), body));
            return Respond(path, Calls.Count(c => c.Path == path));
        }
    }

    private static HttpResponseMessage Json(object o, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(JsonSerializer.Serialize(o), Encoding.UTF8, "application/json") };

    private static BatabJamOptions Options(string format = "Local") => new()
    {
        RelayBaseUrl = "http://10.0.0.1:6570", UserName = "test-user", Password = "test-pass",
        PanelToken = "test-panel-token", SenderNumber = "5000000", RecipientFormat = format,
    };

    private static (BatabJamSmsProvider Provider, FakeRelay Relay) Create(BatabJamOptions? options = null)
    {
        BatabJamSmsProvider.ResetLoginCache();
        var relay = new FakeRelay();
        var http = new HttpClient(relay) { BaseAddress = new Uri("http://10.0.0.1:6570/") };
        return (new BatabJamSmsProvider(http, Microsoft.Extensions.Options.Options.Create(options ?? Options()), TimeProvider.System, NullLogger<BatabJamSmsProvider>.Instance), relay);
    }

    private static Func<string, int, HttpResponseMessage> Happy(int sendStatus = 1, long messageId = 17698) => (path, _) => path switch
    {
        "/User/PanelLogin" => Json(new { userId = 3, accessToken = "relay-jwt" }),
        "/SMS/Send" => Json(new { messageId, statusCode = sendStatus, blackListCount = 0, success = true }),
        _ => new HttpResponseMessage(HttpStatusCode.NotFound),
    };

    [Fact]
    public async Task Logs_in_then_sends_with_bearer_token_and_erp_compatible_body()
    {
        var (p, relay) = Create();
        relay.Respond = Happy();
        var r = await p.SendAsync("09123456789", "کد ورود شما: 123456");

        Assert.True(r.Accepted);
        Assert.Equal("17698", r.ProviderMessageId);
        Assert.Equal("/User/PanelLogin", relay.Calls[0].Path);
        Assert.Equal("test-user", relay.Calls[0].Body.GetProperty("UserName").GetString());
        var send = relay.Calls[1];
        Assert.Equal("/SMS/Send", send.Path);
        Assert.Equal("Bearer relay-jwt", send.Auth);
        Assert.Equal("10.0.0.1:6570", send.Body.GetProperty("ServerIpAddress").GetString());
        Assert.Equal("test-panel-token", send.Body.GetProperty("AccessToken").GetString());
        Assert.Equal("5000000", send.Body.GetProperty("SenderNumber").GetString());
        Assert.Equal("09123456789", send.Body.GetProperty("RecipientNumbers")[0].GetString());
        Assert.Equal("کد ورود شما: 123456", send.Body.GetProperty("MessageBodies")[0].GetString());
    }

    [Fact]
    public async Task Reuses_login_token_between_sends()
    {
        var (p, relay) = Create();
        relay.Respond = Happy();
        await p.SendAsync("09123456789", "a");
        await p.SendAsync("09123456788", "b");
        Assert.Equal(1, relay.Calls.Count(c => c.Path == "/User/PanelLogin"));
        Assert.Equal(2, relay.Calls.Count(c => c.Path == "/SMS/Send"));
    }

    [Fact]
    public async Task Logs_in_again_when_relay_rejects_the_token()
    {
        var (p, relay) = Create();
        relay.Respond = (path, n) => path == "/SMS/Send" && n == 1 ? new HttpResponseMessage(HttpStatusCode.Unauthorized) : Happy()(path, n);
        var r = await p.SendAsync("09123456789", "x");
        Assert.True(r.Accepted);
        Assert.Equal(2, relay.Calls.Count(c => c.Path == "/User/PanelLogin"));
    }

    [Theory]
    [InlineData(17, "17")]
    [InlineData(35, "آی‌پی نامعتبر")]
    [InlineData(66, "شارژ پنل")]
    [InlineData(999, "ناشناخته")]
    public async Task Rejection_codes_are_reported(int code, string expected)
    {
        var (p, relay) = Create();
        relay.Respond = Happy(sendStatus: code);
        var r = await p.SendAsync("09123456789", "x");
        Assert.False(r.Accepted);
        Assert.Contains(expected, r.Error);
    }

    [Fact]
    public async Task Zero_message_id_is_a_failure_even_with_success_code()
    {
        var (p, relay) = Create();
        relay.Respond = Happy(sendStatus: 0, messageId: 0);
        Assert.False((await p.SendAsync("09123456789", "x")).Accepted);
    }

    [Fact]
    public async Task Failed_login_is_reported_without_sending()
    {
        var (p, relay) = Create();
        relay.Respond = (path, _) => path == "/User/PanelLogin" ? Json(new { userId = 0, accessToken = "" }) : new HttpResponseMessage(HttpStatusCode.OK);
        var r = await p.SendAsync("09123456789", "x");
        Assert.False(r.Accepted);
        Assert.Contains("ورود", r.Error);
        Assert.DoesNotContain(relay.Calls, c => c.Path == "/SMS/Send");
    }

    [Fact]
    public async Task Unreachable_relay_is_a_soft_failure()
    {
        var (p, relay) = Create();
        relay.Respond = (_, _) => throw new HttpRequestException("no route");
        var r = await p.SendAsync("09123456789", "x");
        Assert.False(r.Accepted);
        Assert.Contains("دسترسی", r.Error);
    }

    [Fact]
    public async Task International_format_converts_to_98()
    {
        var (p, relay) = Create(Options("International"));
        relay.Respond = Happy();
        await p.SendAsync("09123456789", "x");
        Assert.Equal("989123456789", relay.Calls.Single(c => c.Path == "/SMS/Send").Body.GetProperty("RecipientNumbers")[0].GetString());
    }

    [Fact]
    public void Options_validation_lists_missing_values()
    {
        Assert.Empty(Options().Validate());
        var missing = new BatabJamOptions { RelayBaseUrl = "not a url" }.Validate();
        Assert.Contains("RelayBaseUrl", missing);
        Assert.Contains("PanelToken", missing);
        Assert.Contains("SenderNumber", missing);
    }
}
