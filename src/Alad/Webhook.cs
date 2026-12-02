using System.Text.Json;
using System.Text.Json.Nodes;

namespace Alad;

/// <summary>A webhook Alad POSTs to your callback URL when a checkout changes status.</summary>
public sealed record WebhookEvent
{
    /// <summary>Order / session id.</summary>
    public string OrderId { get; init; } = "";
    /// <summary>New status.</summary>
    public string Status { get; init; } = "";
    /// <summary>Total amount.</summary>
    public decimal Amount { get; init; }
    /// <summary>Currency.</summary>
    public string Currency { get; init; } = "";
    /// <summary>Payment method.</summary>
    public string? PaymentMethod { get; init; }
    /// <summary>Payment reference.</summary>
    public string? PaymentReference { get; init; }
    /// <summary>Your idempotency key.</summary>
    public string? Nonce { get; init; }
    /// <summary>The raw payload.</summary>
    public JsonObject Raw { get; init; } = new();

    /// <summary>True when the event reports a completed payment. Re-check with GetCheckoutAsync before fulfilling.</summary>
    public bool IsPaid => Status is "paid" or "completed";
}

/// <summary>Webhook helpers.</summary>
public static class Webhook
{
    /// <summary>Parse a webhook request body.</summary>
    /// <exception cref="AladException">The body is not a JSON object.</exception>
    public static WebhookEvent Parse(string body)
    {
        JsonObject? m;
        try
        {
            m = JsonNode.Parse(body) as JsonObject;
        }
        catch (JsonException e)
        {
            throw new AladException("Invalid webhook payload", inner: e);
        }
        if (m is null) throw new AladException("Invalid webhook payload");
        return new WebhookEvent
        {
            OrderId = Json.Str(m, "order_id", "sessionId", "order_number") ?? "",
            Status = Json.Str(m, "status") ?? "",
            Amount = Json.Num(m, "amount", "totalAmount"),
            Currency = Json.Str(m, "currency") ?? "",
            PaymentMethod = Json.Str(m, "payment_method"),
            PaymentReference = Json.Str(m, "payment_reference"),
            Nonce = Json.Str(m, "nonce"),
            Raw = m,
        };
    }
}
