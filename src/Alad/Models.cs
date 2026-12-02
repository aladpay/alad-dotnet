using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Alad;

/// <summary>A hosted checkout session.</summary>
public sealed record Checkout
{
    /// <summary>Order / session id (e.g. LK123).</summary>
    public string OrderId { get; init; } = "";
    /// <summary>Public token used in pay URLs.</summary>
    public string Token { get; init; } = "";
    /// <summary>Session status: pending, paid, completed, failed, cancelled, expired.</summary>
    public string Status { get; init; } = "";
    /// <summary>Total amount.</summary>
    public decimal Amount { get; init; }
    /// <summary>ISO currency, usually ETB.</summary>
    public string Currency { get; init; } = "";
    /// <summary>Payment method used, once paid.</summary>
    public string? PaymentMethod { get; init; }
    /// <summary>Payment reference submitted, once paid.</summary>
    public string? PaymentReference { get; init; }
    /// <summary>Hosted page to send the payer to.</summary>
    public string? PayUrl { get; init; }
    /// <summary>Expiry timestamp.</summary>
    public string? ExpiresAt { get; init; }
    /// <summary>The raw JSON object.</summary>
    public JsonObject Raw { get; init; } = new();

    /// <summary>True when the session has been paid.</summary>
    public bool IsPaid => Status is "paid" or "completed";

    internal static Checkout From(JsonObject m) => new()
    {
        OrderId = Json.Str(m, "order_id", "sessionId", "session_id") ?? "",
        Token = Json.Str(m, "token") ?? "",
        Status = Json.Str(m, "status") ?? "",
        Amount = Json.Num(m, "amount", "totalAmount", "total_amount"),
        Currency = Json.Str(m, "currency") ?? "",
        PaymentMethod = Json.Str(m, "payment_method"),
        PaymentReference = Json.Str(m, "payment_reference"),
        PayUrl = Json.Str(m, "pay_url", "paymentUrl", "payment_url"),
        ExpiresAt = Json.Str(m, "expires_at"),
        Raw = m,
    };
}

/// <summary>The outcome of a payment verification.</summary>
public sealed record VerifyResult
{
    /// <summary>True when the payment was confirmed at the source.</summary>
    public bool Valid { get; init; }
    /// <summary>Verification status.</summary>
    public string Status { get; init; } = "";
    /// <summary>Institution code.</summary>
    public string? Bank { get; init; }
    /// <summary>Whether the result was served from cache.</summary>
    public bool Cached { get; init; }
    /// <summary>Transaction details from the institution.</summary>
    public JsonObject? Data { get; init; }
    /// <summary>Error description when not valid.</summary>
    public string? Error { get; init; }
    /// <summary>The raw JSON object.</summary>
    public JsonObject Raw { get; init; } = new();

    internal static VerifyResult From(JsonObject m) => new()
    {
        Valid = Json.True(m, "valid"),
        Status = Json.Str(m, "status") ?? "",
        Bank = Json.Str(m, "bank"),
        Cached = Json.True(m, "cached"),
        Data = m["data"] as JsonObject,
        Error = Json.Str(m, "error"),
        Raw = m,
    };
}

/// <summary>A line item on a checkout.</summary>
/// <param name="Name">Item name.</param>
/// <param name="Quantity">Quantity.</param>
/// <param name="Price">Unit price in ETB.</param>
public sealed record CheckoutItem(string Name, int Quantity, decimal Price);

/// <summary>A bank or wallet account that funds settle into.</summary>
/// <param name="Bank">Institution code.</param>
/// <param name="AccountNumber">Account number or wallet phone.</param>
/// <param name="AccountName">Account holder name.</param>
public sealed record SettlementAccount(string Bank, string AccountNumber, string? AccountName = null);

/// <summary>Inputs to <see cref="AladClient.CreateCheckoutAsync"/>.</summary>
public sealed class CheckoutParams
{
    /// <summary>Amount in ETB. Required unless Items are priced.</summary>
    public decimal? Amount { get; init; }
    /// <summary>Line items.</summary>
    public IReadOnlyList<CheckoutItem>? Items { get; init; }
    /// <summary>Where the payer returns after paying.</summary>
    public string? SuccessUrl { get; init; }
    /// <summary>Where the payer returns after a failure.</summary>
    public string? FailureUrl { get; init; }
    /// <summary>Where the payer returns after cancelling.</summary>
    public string? CancelUrl { get; init; }
    /// <summary>Receives the webhook when the session changes status.</summary>
    public string? CallbackUrl { get; init; }
    /// <summary>Idempotency key.</summary>
    public string? Nonce { get; init; }
    /// <summary>Session lifetime in minutes.</summary>
    public int? ExpiresMinutes { get; init; }
    /// <summary>Payer name.</summary>
    public string? Name { get; init; }
    /// <summary>Payer phone.</summary>
    public string? Phone { get; init; }
    /// <summary>Payer email.</summary>
    public string? Email { get; init; }
    /// <summary>Free-form metadata echoed back in webhooks.</summary>
    public IDictionary<string, object?>? Metadata { get; init; }
    /// <summary>Accounts the payment settles into.</summary>
    public IReadOnlyList<SettlementAccount>? SettlementAccounts { get; init; }

    internal JsonObject ToJson()
    {
        var o = new JsonObject();
        if (Amount is { } a) o["amount"] = a;
        if (Items is { Count: > 0 })
        {
            var arr = new JsonArray();
            foreach (var i in Items)
            {
                arr.Add(new JsonObject { ["name"] = i.Name, ["quantity"] = i.Quantity, ["price"] = i.Price });
            }
            o["items"] = arr;
        }
        Put(o, "success_url", SuccessUrl);
        Put(o, "failure_url", FailureUrl);
        Put(o, "cancel_url", CancelUrl);
        Put(o, "callback_url", CallbackUrl);
        Put(o, "nonce", Nonce);
        if (ExpiresMinutes is { } e) o["expires_minutes"] = e;
        Put(o, "name", Name);
        Put(o, "phone", Phone);
        Put(o, "email", Email);
        if (Metadata is { Count: > 0 })
        {
            o["metadata"] = JsonSerializer.SerializeToNode(Metadata);
        }
        if (SettlementAccounts is { Count: > 0 })
        {
            var arr = new JsonArray();
            foreach (var s in SettlementAccounts)
            {
                var so = new JsonObject { ["bank"] = s.Bank, ["account_number"] = s.AccountNumber };
                Put(so, "account_name", s.AccountName);
                arr.Add(so);
            }
            o["settlement_accounts"] = arr;
        }
        return o;
    }

    internal static void Put(JsonObject o, string k, string? v)
    {
        if (!string.IsNullOrEmpty(v)) o[k] = v;
    }
}

/// <summary>Inputs to <see cref="AladClient.ConfirmCheckoutAsync"/>.</summary>
public sealed class ConfirmParams
{
    /// <summary>Institution code, e.g. telebirr or cbe.</summary>
    public string? PaymentMethod { get; init; }
    /// <summary>The transaction reference.</summary>
    public string? PaymentReference { get; init; }
    /// <summary>Payer phone (wallets).</summary>
    public string? Phone { get; init; }
    /// <summary>Payer account number (banks).</summary>
    public string? AccountNumber { get; init; }

    internal JsonObject ToJson()
    {
        var o = new JsonObject();
        CheckoutParams.Put(o, "payment_method", PaymentMethod);
        CheckoutParams.Put(o, "payment_reference", PaymentReference);
        CheckoutParams.Put(o, "phone", Phone);
        CheckoutParams.Put(o, "account_number", AccountNumber);
        return o;
    }
}

/// <summary>Inputs to <see cref="AladClient.VerifyAsync"/>. Give a receipt Url, or Bank + Reference.</summary>
public sealed class VerifyParams
{
    /// <summary>Receipt URL.</summary>
    public string? Url { get; init; }
    /// <summary>Institution code.</summary>
    public string? Bank { get; init; }
    /// <summary>Transaction reference.</summary>
    public string? Reference { get; init; }
    /// <summary>Payer phone.</summary>
    public string? Phone { get; init; }
    /// <summary>Payer account number.</summary>
    public string? AccountNumber { get; init; }
    /// <summary>The account that should have received the funds.</summary>
    public string? SettlementAccount { get; init; }
    /// <summary>Amount the transfer must match.</summary>
    public decimal? ExpectedAmount { get; init; }

    internal IEnumerable<KeyValuePair<string, string?>> ToQuery() => new List<KeyValuePair<string, string?>>
    {
        new("url", Url),
        new("bank", Bank),
        new("reference", Reference),
        new("phone", Phone),
        new("account_number", AccountNumber),
        new("settlement_account", SettlementAccount),
        new("expected_amount", ExpectedAmount?.ToString(CultureInfo.InvariantCulture)),
    };
}
