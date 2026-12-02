// Example shop: an ASP.NET Core minimal API that takes payments through Alad.
//
//   GET  /                 product page with a "Pay" button
//   POST /checkout         creates a hosted checkout and redirects to Alad
//   GET  /success          where Alad sends the payer back
//   POST /webhooks/alad    Alad's callback; re-checks the session before fulfilling
//   GET  /verify?bank=cbe&reference=FT...   verify a transfer reference
//
// Run:  ALAD_API_KEY=lk_test_... PUBLIC_URL=https://your-tunnel.example dotnet run --project examples/Shop

using System.Collections.Concurrent;
using System.Net;
using Alad;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHttpClient();
builder.Services.AddSingleton(sp => new AladClient(
    Environment.GetEnvironmentVariable("ALAD_API_KEY") ?? "lk_test_replace_me",
    Environment.GetEnvironmentVariable("ALAD_BASE_URL"),
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("alad")));

var app = builder.Build();
var publicUrl = (Environment.GetEnvironmentVariable("PUBLIC_URL") ?? "http://localhost:5000").TrimEnd('/');
const string productName = "Habesha coffee, 500g";
const decimal productPrice = 250m;
var paidOrders = new ConcurrentDictionary<string, bool>(); // use your database in a real app

app.MapGet("/", () => Results.Content($"""
    <!doctype html><meta charset="utf-8"><title>Alad example shop</title>
    <body style="font-family:system-ui;max-width:32rem;margin:4rem auto">
    <h1>{productName}</h1><p>{productPrice:0.00} ETB</p>
    <form method="post" action="/checkout"><button>Pay with Alad</button></form>
    </body>
    """, "text/html"));

app.MapPost("/checkout", async (AladClient alad) =>
{
    try
    {
        var checkout = await alad.CreateCheckoutAsync(new CheckoutParams
        {
            Amount = productPrice,
            Items = [new CheckoutItem(productName, 1, productPrice)],
            SuccessUrl = $"{publicUrl}/success",
            CancelUrl = $"{publicUrl}/",
            CallbackUrl = $"{publicUrl}/webhooks/alad",
            Nonce = Guid.NewGuid().ToString("N"), // idempotency key
        });
        return Results.Redirect(checkout.PayUrl ?? "/");
    }
    catch (AladException e)
    {
        return Results.Problem($"Could not start checkout: {e.Message}", statusCode: 502);
    }
});

app.MapGet("/success", (string? order_id) =>
    Results.Content($"<p>Thanks! Order {WebUtility.HtmlEncode(order_id)} is being confirmed.</p>", "text/html"));

app.MapPost("/webhooks/alad", async (HttpRequest request, AladClient alad, ILogger<Program> log) =>
{
    using var reader = new StreamReader(request.Body);
    try
    {
        var ev = Webhook.Parse(await reader.ReadToEndAsync());
        // Webhooks are unsigned: always re-check with the API before fulfilling.
        var checkout = await alad.GetCheckoutAsync(ev.OrderId);
        if (checkout.IsPaid && paidOrders.TryAdd(checkout.OrderId, true))
        {
            log.LogInformation("fulfil order {Order}: {Amount} {Currency}", checkout.OrderId, checkout.Amount, checkout.Currency);
        }
        return Results.Ok(new { received = true });
    }
    catch (AladException e)
    {
        return Results.BadRequest(new { error = e.Message });
    }
});

app.MapGet("/verify", async (string? bank, string? reference, string? url, AladClient alad) =>
{
    try
    {
        var r = await alad.VerifyAsync(new VerifyParams { Bank = bank, Reference = reference, Url = url });
        return Results.Json(new { r.Valid, r.Status, r.Bank, data = r.Data });
    }
    catch (AladException e)
    {
        return Results.Json(new { error = e.Message }, statusCode: e.StatusCode == 0 ? 502 : e.StatusCode);
    }
});

app.Run();
