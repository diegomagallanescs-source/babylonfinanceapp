using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using BabylonWealth.Core.Exceptions;
using BabylonWealth.Core.Interfaces.Services;
using Microsoft.Extensions.Options;

namespace BabylonWealth.Infrastructure.Services;

/// <summary>Plaid REST client. Plain HttpClient + JSON — the surface we use is six endpoints.</summary>
public class PlaidClient : IPlaidClient
{
    private const string ApiVersion = "2020-09-14";
    private const int PageSize = 500;

    /// <summary>
    /// Some Capital One Items and all Apple Cards have no real-time balance; Plaid rejects the live call for them
    /// unless told how old a balance may be. Every other bank ignores this.
    /// </summary>
    private const int OldestAcceptedBalanceDays = 7;

    private readonly HttpClient _http;
    private readonly PlaidOptions _options;
    private readonly string? _baseUrl;

    public string Environment { get; }

    public PlaidClient(HttpClient http, IOptions<PlaidOptions> options)
    {
        _http = http;
        _options = options.Value;
        Environment = (_options.Environment ?? string.Empty).Trim().ToLowerInvariant();
        _baseUrl = Environment switch
        {
            "sandbox" => "https://sandbox.plaid.com",
            "production" => "https://production.plaid.com",
            _ => null
        };
    }

    public async Task<string> CreateLinkTokenAsync(Guid userId, CancellationToken ct = default)
    {
        var body = new Dictionary<string, object?>
        {
            ["client_name"] = "Babylon Wealth",
            ["language"] = "en",
            ["country_codes"] = new[] { "US" },
            ["user"] = new { client_user_id = userId.ToString() },
            ["products"] = new[] { "transactions" }
        };
        if (!string.IsNullOrWhiteSpace(_options.RedirectUri))
            body["redirect_uri"] = _options.RedirectUri;

        using var doc = await PostAsync("/link/token/create", body, ct);
        return doc.RootElement.GetProperty("link_token").GetString()!;
    }

    public async Task<PlaidTokenExchange> ExchangePublicTokenAsync(string publicToken, CancellationToken ct = default)
    {
        using var doc = await PostAsync("/item/public_token/exchange", new { public_token = publicToken }, ct);
        var root = doc.RootElement;
        return new PlaidTokenExchange(
            root.GetProperty("access_token").GetString()!,
            root.GetProperty("item_id").GetString()!);
    }

    public async Task<IReadOnlyList<PlaidAccount>> GetAccountsAsync(string accessToken, CancellationToken ct = default)
    {
        using var doc = await PostAsync("/accounts/get", new { access_token = accessToken }, ct);
        return doc.RootElement.GetProperty("accounts").EnumerateArray().Select(ParseAccount).ToList();
    }

    public async Task<IReadOnlyList<PlaidAccount>> GetLiveAccountsAsync(string accessToken, CancellationToken ct = default)
    {
        var body = new
        {
            access_token = accessToken,
            options = new
            {
                min_last_updated_datetime = DateTime.UtcNow.AddDays(-OldestAcceptedBalanceDays)
                    .ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)
            }
        };

        using var doc = await PostAsync("/accounts/balance/get", body, ct);
        return doc.RootElement.GetProperty("accounts").EnumerateArray().Select(ParseAccount).ToList();
    }

    public async Task<IReadOnlyList<PlaidTransaction>> GetTransactionsAsync(
        string accessToken, DateOnly startDate, DateOnly endDate, CancellationToken ct = default)
    {
        var result = new List<PlaidTransaction>();
        var offset = 0;
        int total;

        do
        {
            var body = new
            {
                access_token = accessToken,
                start_date = startDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                end_date = endDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                options = new { count = PageSize, offset }
            };

            using var doc = await PostAsync("/transactions/get", body, ct);
            var root = doc.RootElement;
            total = root.GetProperty("total_transactions").GetInt32();

            var page = root.GetProperty("transactions").EnumerateArray().Select(ParseTransaction).ToList();
            result.AddRange(page);
            offset += page.Count;

            if (page.Count == 0) break; // defensive: never loop forever on an empty page
        }
        while (offset < total);

        return result;
    }

    public async Task RemoveItemAsync(string accessToken, CancellationToken ct = default)
    {
        using var _ = await PostAsync("/item/remove", new { access_token = accessToken }, ct);
    }

    // ── helpers ──────────────────────────────────────────────

    private async Task<JsonDocument> PostAsync(string path, object body, CancellationToken ct)
    {
        if (_baseUrl is null)
            throw new ValidationException("Plaid:Environment must be 'sandbox' or 'production'.");
        if (string.IsNullOrWhiteSpace(_options.ClientId) || string.IsNullOrWhiteSpace(_options.Secret))
            throw new ValidationException("Plaid is not configured. Set Plaid:ClientId and Plaid:Secret.");

        using var request = new HttpRequestMessage(HttpMethod.Post, _baseUrl + path)
        {
            Content = JsonContent.Create(body)
        };
        request.Headers.Add("PLAID-CLIENT-ID", _options.ClientId);
        request.Headers.Add("PLAID-SECRET", _options.Secret);
        request.Headers.Add("Plaid-Version", ApiVersion);

        using var response = await _http.SendAsync(request, ct);
        var json = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
            throw ParseError(json, (int)response.StatusCode);

        return JsonDocument.Parse(json);
    }

    private static PlaidApiException ParseError(string json, int status)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            var message = Str(r, "display_message") ?? Str(r, "error_message") ?? $"Plaid returned HTTP {status}.";
            return new PlaidApiException(message, Str(r, "error_type"), Str(r, "error_code"), Str(r, "request_id"));
        }
        catch (JsonException)
        {
            return new PlaidApiException($"Plaid returned HTTP {status}.");
        }
    }

    private static PlaidAccount ParseAccount(JsonElement a)
    {
        var bal = a.GetProperty("balances");
        return new PlaidAccount(
            a.GetProperty("account_id").GetString()!,
            Str(a, "name") ?? "Account",
            Str(a, "official_name"),
            Str(a, "mask"),
            Str(a, "type") ?? "other",
            Str(a, "subtype"),
            Dec(bal, "current"),
            Dec(bal, "available"),
            Dec(bal, "limit"),
            Str(bal, "iso_currency_code"));
    }

    private static PlaidTransaction ParseTransaction(JsonElement t)
    {
        string? primary = null, detailed = null;
        if (t.TryGetProperty("personal_finance_category", out var pfc) && pfc.ValueKind == JsonValueKind.Object)
        {
            primary = Str(pfc, "primary");
            detailed = Str(pfc, "detailed");
        }

        // Prefer the date the purchase was authorized (what the user remembers) over the posting date.
        var dateText = Str(t, "authorized_date") ?? Str(t, "date")!;

        return new PlaidTransaction(
            t.GetProperty("transaction_id").GetString()!,
            t.GetProperty("account_id").GetString()!,
            t.GetProperty("amount").GetDecimal(),
            Str(t, "merchant_name") ?? Str(t, "name") ?? "Transaction",
            Str(t, "merchant_name"),
            DateOnly.ParseExact(dateText, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            t.TryGetProperty("pending", out var p) && p.ValueKind == JsonValueKind.True,
            primary,
            detailed);
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static decimal? Dec(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDecimal() : null;
}
