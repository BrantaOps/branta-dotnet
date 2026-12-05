using System.Net;
using System.Text;
using System.Text.Json;
using Branta;
using Moq;

namespace Branta.Tests.Services;

/// <summary>
/// Verify of a shared-key brand lookup. The cases in Fixtures/brand-lookups.json are shared by every
/// Branta SDK: the raw lookup body for a brand and what the wallet must be able to read after verify.
/// A null expectation means the field is absent.
/// </summary>
public class BrandLookupTests
{
    private sealed class FixedResponseHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
    }

    private static JsonElement[] Cases()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "brand-lookups.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.GetProperty("cases").EnumerateArray().Select(c => c.Clone()).ToArray();
    }

    public static IEnumerable<object[]> CaseNames() => Cases().Select(c => new object[] { c.GetProperty("name").GetString()! });

    private static string? Text(JsonElement element, string name) =>
        element.GetProperty(name).ValueKind == JsonValueKind.String ? element.GetProperty(name).GetString() : null;

    [Theory]
    [MemberData(nameof(CaseNames))]
    public async Task VerifyAsync_BrandLookup_ExposesTheBrandAndTheParent(string name)
    {
        var brandCase = Cases().Single(c => c.GetProperty("name").GetString() == name);
        var factoryMock = new Mock<IHttpClientFactory>();
        factoryMock.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(new HttpClient(new FixedResponseHandler(brandCase.GetProperty("response").GetRawText())));
        // Staging, so the logo urls in the fixture are the same origin as the API.
        var service = new BrantaService(
            new BrantaApiOptions { Environment = BrantaEnvironment.Staging },
            factoryMock.Object);

        var result = await service.VerifyAsync(brandCase.GetProperty("uri").GetString()!);

        Assert.Equal(VerifyStatus.Match, result.Status);
        var payment = Assert.Single(result.Payments!);
        var expected = brandCase.GetProperty("expected");

        // The brand arrives as the main card, in the same fields as any platform.
        Assert.Equal(Text(expected, "platform"), payment.Platform);
        Assert.Equal(Text(expected, "platformLogoUrl"), payment.PlatformLogoUrl);
        Assert.Equal(Text(expected, "platformLogoLightUrl"), payment.PlatformLogoLightUrl);

        var parent = expected.GetProperty("parentPlatform");
        if (parent.ValueKind == JsonValueKind.Null)
        {
            Assert.Null(payment.ParentPlatform);
        }
        else
        {
            Assert.NotNull(payment.ParentPlatform);
            Assert.Equal(Text(parent, "name"), payment.ParentPlatform!.Name);
            Assert.Equal(Text(parent, "logoUrl"), payment.ParentPlatform.LogoUrl);
            Assert.Equal(Text(parent, "logoLightUrl"), payment.ParentPlatform.LogoLightUrl);
        }

        // A lookup carries the brand as the platform, never as a separate brand.
        Assert.Null(payment.Brand);
#pragma warning disable CS0618
        Assert.Null(payment.ChildPlatform);
#pragma warning restore CS0618
        var matched = Assert.Single(result.MatchedDestinations!);
        Assert.Equal("bc1qgw3dzmhnyvcswc9r0v0z0ajtp8ulm4nuyeahwr", matched.Value);
    }
}
