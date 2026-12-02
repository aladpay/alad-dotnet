using System.Net;
using System.Text;
using Alad;
using Xunit;

public class AladClientTests
{
    private sealed class FakeHandler(int status, string body) : HttpMessageHandler
    {
        public HttpRequestMessage? Last;
        public string? LastBody;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Last = request;
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            return new HttpResponseMessage((HttpStatusCode)status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
        }
    }

    private static (AladClient, FakeHandler) Client(int status, string body)
    {
        var h = new FakeHandler(status, body);
        return (new AladClient("lk_test_key", "https://api.test", new HttpClient(h)), h);
    }

    [Fact]
    public async Task CreateCheckout_MapsFields()
    {
        var (alad, h) = Client(201, """
            {"success":true,"order_id":"LK123","pay_url":"https://pay.alad.et/LK123",
             "data":{"sessionId":"LK123","token":"tok_1","totalAmount":250,"currency":"ETB"}}
            """);
        var co = await alad.CreateCheckoutAsync(new CheckoutParams { Amount = 250, SuccessUrl = "https://shop/ok" });

        Assert.Equal("LK123", co.OrderId);
        Assert.Equal("tok_1", co.Token);
        Assert.Equal(250m, co.Amount);
        Assert.Equal("https://pay.alad.et/LK123", co.PayUrl);
        Assert.Equal(HttpMethod.Post, h.Last!.Method);
        Assert.Equal("https://api.test/api/v1/checkout/session", h.Last.RequestUri!.ToString());
        Assert.Equal("Bearer lk_test_key", h.Last.Headers.Authorization!.ToString());
        Assert.Contains("\"success_url\":\"https://shop/ok\"", h.LastBody);
        Assert.DoesNotContain("cancel_url", h.LastBody);
    }

    [Fact]
    public async Task Verify_UsesV2Query()
    {
        var (alad, h) = Client(200, """{"valid":true,"status":"verified","bank":"cbe","data":{"amount":100}}""");
        var r = await alad.VerifyAsync(new VerifyParams { Bank = "cbe", Reference = "FT1", ExpectedAmount = 100.5m });

        Assert.True(r.Valid);
        Assert.Equal("cbe", r.Bank);
        Assert.NotNull(r.Data);
        Assert.Equal(
            "https://api.test/api/v2/verify?bank=cbe&reference=FT1&expected_amount=100.5",
            h.Last!.RequestUri!.ToString());
    }

    [Fact]
    public async Task ApiError_Throws()
    {
        var (alad, _) = Client(401, """{"error":true,"msg":"invalid api key"}""");
        var e = await Assert.ThrowsAsync<AladException>(() => alad.GetCheckoutAsync("x"));
        Assert.Equal(401, e.StatusCode);
        Assert.Equal("invalid api key", e.Message);
    }

    [Fact]
    public async Task GetCheckout_ReadsCheckoutObject()
    {
        var (alad, _) = Client(200, """{"checkout":{"order_id":"LK9","status":"completed","amount":50}}""");
        var co = await alad.GetCheckoutAsync("tok");
        Assert.True(co.IsPaid);
        Assert.Equal("LK9", co.OrderId);
    }

    [Fact]
    public void Webhook_Parses()
    {
        var ev = Webhook.Parse("""{"order_id":"LK1","status":"paid","amount":250}""");
        Assert.Equal("LK1", ev.OrderId);
        Assert.True(ev.IsPaid);
        Assert.Equal(250m, ev.Amount);
        Assert.Throws<AladException>(() => Webhook.Parse("not json"));
    }
}
