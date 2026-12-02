using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Alad;

/// <summary>
/// Client for the Alad payments API: hosted checkout and payment verification
/// for Ethiopian banks and wallets.
/// </summary>
/// <example>
/// <code>
/// var alad = new AladClient("lk_live_...");
/// var co = await alad.CreateCheckoutAsync(new CheckoutParams { Amount = 250, SuccessUrl = "https://shop/ok" });
/// // redirect the payer to co.PayUrl
/// </code>
/// </example>
public sealed class AladClient
{
    /// <summary>SDK version.</summary>
    public const string Version = "0.1.0";

    /// <summary>Production API base URL.</summary>
    public const string DefaultBaseUrl = "https://api.alad.et";

    private readonly string _apiKey;
    private readonly string _baseUrl;
    private readonly HttpClient _http;

    /// <summary>Create a client.</summary>
    /// <param name="apiKey">Your API key.</param>
    /// <param name="baseUrl">Override the API base URL (e.g. a sandbox).</param>
    /// <param name="httpClient">Bring your own HttpClient (e.g. from IHttpClientFactory).</param>
    public AladClient(string apiKey, string? baseUrl = null, HttpClient? httpClient = null)
    {
        if (string.IsNullOrEmpty(apiKey)) throw new ArgumentException("apiKey is required", nameof(apiKey));
        _apiKey = apiKey;
        _baseUrl = (baseUrl ?? DefaultBaseUrl).TrimEnd('/');
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

    /// <summary>Create a hosted checkout session. Direct the payer to <see cref="Checkout.PayUrl"/>.</summary>
    public async Task<Checkout> CreateCheckoutAsync(CheckoutParams parameters, CancellationToken ct = default)
    {
        var env = await RequestAsync(HttpMethod.Post, "/api/v1/checkout/session", null, parameters.ToJson(), ct)
            .ConfigureAwait(false);
        var data = Json.Obj(env, "data").DeepClone().AsObject();
        foreach (var k in new[] { "order_id", "pay_url" })
        {
            if (!data.ContainsKey(k) && env[k] is { } v) data[k] = v.DeepClone();
        }
        return Checkout.From(data);
    }

    /// <summary>Fetch a checkout session by its public token or order id.</summary>
    public async Task<Checkout> GetCheckoutAsync(string token, CancellationToken ct = default)
    {
        var env = await RequestAsync(HttpMethod.Get, "/api/v1/checkouts/" + Uri.EscapeDataString(token), null, null, ct)
            .ConfigureAwait(false);
        return Checkout.From(Json.Obj(env, "checkout", "data"));
    }

    /// <summary>Cancel an open checkout session.</summary>
    public async Task<Checkout> CancelCheckoutAsync(string token, CancellationToken ct = default)
    {
        var path = $"/api/v1/checkouts/{Uri.EscapeDataString(token)}/cancel";
        var env = await RequestAsync(HttpMethod.Post, path, null, null, ct).ConfigureAwait(false);
        return Checkout.From(Json.Obj(env, "checkout", "data"));
    }

    /// <summary>Submit a payment reference against a session.</summary>
    public async Task<Checkout> ConfirmCheckoutAsync(string token, ConfirmParams parameters, CancellationToken ct = default)
    {
        var path = $"/api/v1/checkouts/{Uri.EscapeDataString(token)}/confirm";
        var env = await RequestAsync(HttpMethod.Post, path, null, parameters.ToJson(), ct).ConfigureAwait(false);
        return Checkout.From(Json.Obj(env, "checkout", "data"));
    }

    /// <summary>Verify a payment at the source.</summary>
    public async Task<VerifyResult> VerifyAsync(VerifyParams parameters, CancellationToken ct = default) =>
        VerifyResult.From(await RequestAsync(HttpMethod.Get, "/api/v2/verify", parameters.ToQuery(), null, ct)
            .ConfigureAwait(false));

    /// <summary>List supported banks and wallets.</summary>
    public async Task<JsonArray> ListInstitutionsAsync(CancellationToken ct = default) =>
        (await RequestAsync(HttpMethod.Get, "/api/v1/institutions", null, null, ct).ConfigureAwait(false))["data"]
            as JsonArray ?? new JsonArray();

    /// <summary>List public pricing plans.</summary>
    public async Task<JsonArray> ListPlansAsync(CancellationToken ct = default) =>
        (await RequestAsync(HttpMethod.Get, "/api/v1/plans", null, null, ct).ConfigureAwait(false))["data"]
            as JsonArray ?? new JsonArray();

    /// <summary>Current platform status.</summary>
    public Task<JsonObject> GetStatusAsync(CancellationToken ct = default) =>
        RequestAsync(HttpMethod.Get, "/api/v1/status", null, null, ct);

    private async Task<JsonObject> RequestAsync(
        HttpMethod method,
        string path,
        IEnumerable<KeyValuePair<string, string?>>? query,
        JsonObject? body,
        CancellationToken ct)
    {
        var url = new StringBuilder(_baseUrl).Append(path);
        if (query is not null)
        {
            var sep = '?';
            foreach (var kv in query)
            {
                if (string.IsNullOrEmpty(kv.Value)) continue;
                url.Append(sep).Append(Uri.EscapeDataString(kv.Key)).Append('=').Append(Uri.EscapeDataString(kv.Value));
                sep = '&';
            }
        }

        using var req = new HttpRequestMessage(method, url.ToString());
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.UserAgent.ParseAdd("alad-dotnet/" + Version);
        if (body is not null)
        {
            req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        }

        int status;
        string text;
        try
        {
            using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
            status = (int)res.StatusCode;
            text = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        }
        catch (HttpRequestException e)
        {
            throw new AladException("Network error: " + e.Message, inner: e);
        }

        var decoded = new JsonObject();
        if (!string.IsNullOrEmpty(text))
        {
            try
            {
                if (JsonNode.Parse(text) is JsonObject o) decoded = o;
            }
            catch (JsonException)
            {
                // Non-JSON body: keep the empty object.
            }
        }

        if (status < 200 || status >= 300)
        {
            throw new AladException(Json.Str(decoded, "msg", "error", "message") ?? $"HTTP {status}", status, decoded);
        }
        return decoded;
    }
}
