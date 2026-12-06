using Branta;
using System.Text.Json;

namespace Branta.Tests.Classes;

public class PaymentBuilderTests
{
    [Fact]
    public void AddDestination_WithType_SetsTypeOnDestination()
    {
        var payment = new PaymentBuilder()
            .AddDestination("addr1", type: DestinationType.BitcoinAddress)
            .Build();

        Assert.Equal(DestinationType.BitcoinAddress, payment.Destinations[0].Type);
    }

    [Fact]
    public void AddDestination_WithoutType_TypeIsNull()
    {
        var payment = new PaymentBuilder()
            .AddDestination("addr1")
            .Build();

        Assert.Null(payment.Destinations[0].Type);
    }

    [Fact]
    public void AddDestination_AssignsId()
    {
        var payment = new PaymentBuilder()
            .AddDestination("addr1", type: DestinationType.BitcoinAddress)
            .Build();

        Assert.False(string.IsNullOrEmpty(payment.Destinations[0].Id));
    }

    [Theory]
    [InlineData(DestinationType.BitcoinAddress, "bitcoin_address")]
    [InlineData(DestinationType.Bolt11, "bolt11")]
    [InlineData(DestinationType.ArkAddress, "ark_address")]
    [InlineData(DestinationType.SilentPayment, "silent_payment")]
    [InlineData(DestinationType.SparkInvoice, "spark_invoice")]
    [InlineData(DestinationType.UsdtPolygon, "usdt_polygon")]
    [InlineData(DestinationType.UsdcPolygon, "usdc_polygon")]
    [InlineData(DestinationType.UsdtBase, "usdt_base")]
    [InlineData(DestinationType.UsdcBase, "usdc_base")]
    [InlineData(DestinationType.UsdtArbitrum, "usdt_arbitrum")]
    [InlineData(DestinationType.UsdcArbitrum, "usdc_arbitrum")]
    public void DestinationType_SerializesToCorrectJsonString(DestinationType type, string expected)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var destination = new Destination { Value = "addr", Type = type };
        var json = JsonSerializer.Serialize(destination, options);
        var doc = JsonDocument.Parse(json);

        Assert.Equal(expected, doc.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public void DestinationType_NullOmittedFromJson()
    {
        var destination = new Destination { Value = "addr" };
        var json = JsonSerializer.Serialize(destination);
        var doc = JsonDocument.Parse(json);

        Assert.False(doc.RootElement.TryGetProperty("type", out var typeProp) && typeProp.ValueKind != JsonValueKind.Null);
    }

    [Fact]
    public void Destination_SerializesZkTrueAndId()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var destination = new Destination { Value = "addr", Id = "id-1" };
        var json = JsonSerializer.Serialize(destination, options);
        var doc = JsonDocument.Parse(json);

        Assert.True(doc.RootElement.GetProperty("zk").GetBoolean());
        Assert.Equal("id-1", doc.RootElement.GetProperty("zk_id").GetString());
    }

    [Fact]
    public void Destination_DeserializesZkFalseAsNotEncrypted()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var destination = JsonSerializer.Deserialize<Destination>("""{"value":"addr","zk":false}""", options);

        Assert.False(destination!.IsEncrypted);
    }

    [Fact]
    public void Destination_UnknownType_IsOmitted()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var destination = JsonSerializer.Deserialize<Destination>(
            """{"value":"addr","type":"not_a_destination_type","zk":true}""", options);

        Assert.Null(destination!.Type);
    }

    [Fact]
    public void Payment_DefaultTtlAndCreatedAt_AreOmittedFromJson()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var payment = new Payment { Destinations = [] };
        var json = JsonSerializer.Serialize(payment, options);
        var doc = JsonDocument.Parse(json);

        Assert.False(doc.RootElement.TryGetProperty("ttl", out _));
        Assert.False(doc.RootElement.TryGetProperty("created_at", out _));
    }

    [Fact]
    public void SetDescription_WritesMetadataDescription()
    {
        var payment = new PaymentBuilder()
            .AddDestination("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa")
            .SetDescription("test desc")
            .Build();

        Assert.Null(payment.Description);
        Assert.Equal("{\"description\":\"test desc\"}", payment.Metadata);
    }

    [Fact]
    public void Payment_Description_OmittedFromJson()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var payment = new Payment { Destinations = [], Description = "plaintext" };
        var json = JsonSerializer.Serialize(payment, options);
        var doc = JsonDocument.Parse(json);

        Assert.False(doc.RootElement.TryGetProperty("description", out _));
    }

    [Fact]
    public void Payment_Description_IgnoredOnDeserialize()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var payment = JsonSerializer.Deserialize<Payment>(
            """{"destinations":[],"description":"plaintext"}""",
            options);

        Assert.Null(payment!.Description);
    }

    [Fact]
    public void SetTtl_SetsTtl()
    {
        var payment = new PaymentBuilder()
            .AddDestination("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa")
            .SetTtl(3600)
            .Build();

        Assert.Equal(3600, payment.Ttl);
    }

    [Fact]
    public void AddMetadata_AddsKeyValuePairToMetadataJson()
    {
        var payment = new PaymentBuilder()
            .AddDestination("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa")
            .AddMetadata("orderId", "123")
            .Build();

        Assert.Contains("\"orderId\"", payment.Metadata);
        Assert.Contains("\"123\"", payment.Metadata);
    }

    [Fact]
    public void SetBrand_SetsName()
    {
        var payment = new PaymentBuilder()
            .AddDestination("bc1qtest")
            .SetBrand("Acme")
            .Build();

        Assert.Equal("Acme", payment.Brand!.Name);
    }

    [Fact]
    public void SetBrand_OptionalUrlsDefaultNull()
    {
        var payment = new PaymentBuilder()
            .AddDestination("bc1qtest")
            .SetBrand("Acme")
            .Build();

        Assert.Null(payment.Brand!.LogoUrl);
        Assert.Null(payment.Brand.LogoLightUrl);
    }

    [Fact]
    public void SetBrand_WithUrls_SetsUrls()
    {
        var payment = new PaymentBuilder()
            .AddDestination("bc1qtest")
            .SetBrand("Acme", logoUrl: "https://example.com/logo.png", logoLightUrl: "https://example.com/logo-light.png")
            .Build();

        Assert.Equal("https://example.com/logo.png", payment.Brand!.LogoUrl);
        Assert.Equal("https://example.com/logo-light.png", payment.Brand.LogoLightUrl);
    }

    [Fact]
    public void SetBrand_ReturnsBuilder()
    {
        var builder = new PaymentBuilder().AddDestination("bc1qtest");
        var result = builder.SetBrand("Acme");

        Assert.Same(builder, result);
    }

#pragma warning disable CS0618 // SetChildPlatform / ChildPlatform are the deprecated aliases under test.
    [Fact]
    public void SetChildPlatform_SetsName()
    {
        var payment = new PaymentBuilder()
            .AddDestination("bc1qtest")
            .SetChildPlatform("Acme")
            .Build();

        Assert.Equal("Acme", payment.ChildPlatform!.Name);
    }

    [Fact]
    public void SetChildPlatform_OptionalUrlsDefaultNull()
    {
        var payment = new PaymentBuilder()
            .AddDestination("bc1qtest")
            .SetChildPlatform("Acme")
            .Build();

        Assert.Null(payment.ChildPlatform!.LogoUrl);
        Assert.Null(payment.ChildPlatform.LogoLightUrl);
    }

    [Fact]
    public void SetChildPlatform_WithUrls_SetsUrls()
    {
        var payment = new PaymentBuilder()
            .AddDestination("bc1qtest")
            .SetChildPlatform("Acme", logoUrl: "https://example.com/logo.png", logoLightUrl: "https://example.com/logo-light.png")
            .Build();

        Assert.Equal("https://example.com/logo.png", payment.ChildPlatform!.LogoUrl);
        Assert.Equal("https://example.com/logo-light.png", payment.ChildPlatform.LogoLightUrl);
    }

    [Fact]
    public void SetChildPlatform_ReturnsBuilder()
    {
        var builder = new PaymentBuilder().AddDestination("bc1qtest");
        var result = builder.SetChildPlatform("Acme");

        Assert.Same(builder, result);
    }

    [Fact]
    public void SetChildPlatform_WritesBrand()
    {
        var payment = new PaymentBuilder()
            .AddDestination("bc1qtest")
            .SetChildPlatform("Acme", "https://example.com/a.png", "https://example.com/b.png")
            .Build();

        Assert.Equal("Acme", payment.Brand!.Name);
        Assert.Equal("https://example.com/a.png", payment.Brand.LogoUrl);
        Assert.Equal("https://example.com/b.png", payment.Brand.LogoLightUrl);
    }

    [Fact]
    public void SetBrandAfterSetChildPlatform_BrandWins()
    {
        var payment = new PaymentBuilder()
            .AddDestination("bc1qtest")
            .SetChildPlatform("Old")
            .SetBrand("New")
            .Build();

        Assert.Equal("New", payment.Brand!.Name);
        Assert.Equal("New", payment.ChildPlatform!.Name);
    }

#pragma warning restore CS0618

    [Fact]
    public void SetBtcPayServerPluginVersion_SetsVersion()
    {
        var payment = new PaymentBuilder()
            .AddDestination("bc1qtest")
            .SetBtcPayServerPluginVersion("1.2.3")
            .Build();

        Assert.Equal("1.2.3", payment.BtcPayServerPluginVersion);
    }

    [Fact]
    public void BtcPayServerPluginVersion_SerializesToSnakeCase()
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        var payment = new Payment
        {
            Destinations = [],
            BtcPayServerPluginVersion = "1.2.3"
        };
        var json = JsonSerializer.Serialize(payment, options);
        var doc = JsonDocument.Parse(json);

        Assert.Equal("1.2.3", doc.RootElement.GetProperty("btc_pay_server_plugin_version").GetString());
    }
}
