// Minimal end-to-end example for the Alad .NET SDK.
// Run:  ALAD_API_KEY=lk_live_... dotnet run --project examples/Quickstart

using Alad;

var alad = new AladClient(Environment.GetEnvironmentVariable("ALAD_API_KEY") ?? "lk_live_...");

// 1. Create a hosted checkout and send the payer to PayUrl.
var checkout = await alad.CreateCheckoutAsync(new CheckoutParams
{
    Amount = 250, // ETB
    SuccessUrl = "https://shop.example/success",
    CallbackUrl = "https://shop.example/webhooks/alad",
    Name = "Abebe",
    Phone = "0911000000",
});
Console.WriteLine($"Pay URL: {checkout.PayUrl}");
Console.WriteLine($"Order: {checkout.OrderId} status: {checkout.Status}");

// 2. Later, confirm status (poll or from your webhook).
var latest = await alad.GetCheckoutAsync(checkout.Token);
Console.WriteLine($"Latest status: {latest.Status} paid: {latest.IsPaid}");

// 3. Verify a bank reference directly.
var result = await alad.VerifyAsync(new VerifyParams { Bank = "cbe", Reference = "FT25ABC123" });
Console.WriteLine($"Verify: {result.Status} valid: {result.Valid}");
