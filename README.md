# alad-dotnet

Official .NET client for the [Alad](https://alad.et) payments API — hosted
checkout and payment verification for Ethiopian banks and wallets.

Targets .NET 8 and .NET 10. No dependencies beyond the BCL.

```bash
dotnet add package Alad
```

## Usage

```csharp
using Alad;

var alad = new AladClient("lk_live_..."); // your API key

var checkout = await alad.CreateCheckoutAsync(new CheckoutParams
{
    Amount = 250, // ETB
    SuccessUrl = "https://shop.example/success",
    CallbackUrl = "https://shop.example/webhooks/alad",
    Name = "Abebe",
    Phone = "0911000000",
});
Console.WriteLine($"Send the payer to: {checkout.PayUrl}");
```

Point at a sandbox with `new AladClient(key, "https://sandbox.api.alad.et")`. Pass your own
`HttpClient` (for example from `IHttpClientFactory`) as the third argument.

## API

| Method | Description |
|---|---|
| `CreateCheckoutAsync(params)` | Create a hosted checkout; redirect to `checkout.PayUrl`. |
| `GetCheckoutAsync(token)` | Fetch a session by token or order id. |
| `CancelCheckoutAsync(token)` | Cancel an open session. |
| `ConfirmCheckoutAsync(token, params)` | Submit a payment reference. |
| `VerifyAsync(params)` | Verify a payment at the source (bank + reference, or receipt URL). |
| `ListInstitutionsAsync()` | Supported banks and wallets. |
| `ListPlansAsync()` | Public pricing plans. |
| `GetStatusAsync()` | Platform status. |

Non-2xx responses throw `AladException` (`StatusCode`, `Message`, `Body`).

## Webhooks

```csharp
var ev = Webhook.Parse(requestBody);
if (ev.IsPaid)
{
    var checkout = await alad.GetCheckoutAsync(ev.OrderId); // webhooks are unsigned: re-check
    if (checkout.IsPaid) Fulfil(checkout.OrderId);
}
```

## Examples

- [`examples/Quickstart`](examples/Quickstart/Program.cs) — create, fetch and verify from a console app.
- [`examples/Shop`](examples/Shop/Program.cs) — an ASP.NET Core minimal API shop with a pay button,
  success page, webhook handler and a `/verify` endpoint.

```bash
ALAD_API_KEY=lk_test_... PUBLIC_URL=https://your-tunnel.example dotnet run --project examples/Shop
```

## License

MIT
