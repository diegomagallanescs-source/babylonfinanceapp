using System.Globalization;
using System.Net;
using System.Text.Json;
using BabylonWealth.Infrastructure.Services;
using Microsoft.Extensions.Options;

namespace BabylonWealth.Tests.Services;

public class PlaidClientTests
{
    /// <summary>Stands in for Plaid: records the request and answers with one checking account.</summary>
    private sealed class FakePlaid : HttpMessageHandler
    {
        public Uri? Url { get; private set; }
        public string Body { get; private set; } = string.Empty;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Url = request.RequestUri;
            Body = await request.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"accounts":[{"account_id":"a1","name":"Checking","type":"depository","subtype":"checking","balances":{"current":950.25,"available":900}}]}""")
            };
        }
    }

    private readonly FakePlaid _fake = new();
    private readonly PlaidClient _client;

    public PlaidClientTests()
    {
        _client = new PlaidClient(new HttpClient(_fake), Options.Create(new PlaidOptions
        {
            ClientId = "test-client",
            Secret = "test-secret",
            Environment = "sandbox"
        }));
    }

    [Fact]
    public async Task GetLiveAccountsAsync_AsksTheRealTimeEndpointAndReadsTheBalance()
    {
        var accounts = await _client.GetLiveAccountsAsync("access-1");

        Assert.Equal("https://sandbox.plaid.com/accounts/balance/get", _fake.Url!.ToString());
        Assert.Equal(950.25m, Assert.Single(accounts).Current);
    }

    [Fact]
    public async Task GetLiveAccountsAsync_SaysHowOldABalanceMayBe_SoCapitalOneAndAppleCardDoNotRejectIt()
    {
        await _client.GetLiveAccountsAsync("access-1");

        using var body = JsonDocument.Parse(_fake.Body);
        var text = body.RootElement.GetProperty("options").GetProperty("min_last_updated_datetime").GetString()!;
        var oldest = DateTime.ParseExact(text, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
        Assert.InRange(DateTime.UtcNow - oldest, TimeSpan.FromDays(6.9), TimeSpan.FromDays(7.1));
    }

    [Fact]
    public async Task GetAccountsAsync_StaysOnTheFreeSavedBalances()
    {
        await _client.GetAccountsAsync("access-1");

        Assert.Equal("https://sandbox.plaid.com/accounts/get", _fake.Url!.ToString());
    }
}
