using System.Reflection;
using Branta;

namespace Branta.Tests;

/// <summary>
/// Consumer-surface lock. Family helpers and HTTP/crypto internals stay internal.
/// </summary>
public class PublicApiTests
{
    private static readonly HashSet<string> AllowedExported =
    [
        "Branta.AddPaymentResult",
        "Branta.BrantaApiOptions",
        "Branta.BrantaEnvironment",
        "Branta.BrantaPaymentErrorReason",
        "Branta.BrantaPaymentException",
        "Branta.BrantaService",
        "Branta.Destination",
        "Branta.DestinationType",
        "Branta.IBrantaService",
        "Branta.Payment",
        "Branta.PaymentBuilder",
        "Branta.Platform",
        "Branta.VerifyResult",
        "Branta.VerifyStatus",
        "Microsoft.Extensions.DependencyInjection.BrantaServiceCollectionExtensions",
    ];

    [Fact]
    public void ExportedTypes_MatchConsumerSurface()
    {
        var exported = typeof(BrantaService).Assembly
            .GetExportedTypes()
            .Select(t => t.FullName!)
            .OrderBy(n => n)
            .ToArray();

        Assert.Equal(AllowedExported.OrderBy(n => n).ToArray(), exported);
    }

    [Fact]
    public void Internals_AreNotExported()
    {
        var exported = typeof(BrantaService).Assembly.GetExportedTypes().Select(t => t.Name).ToHashSet();
        Assert.DoesNotContain("DestinationTypes", exported);
        Assert.DoesNotContain("EvmTokenRail", exported);
        Assert.DoesNotContain("SolanaTokenRail", exported);
        Assert.DoesNotContain("TronTokenRail", exported);
        Assert.DoesNotContain("TonTokenRail", exported);
        Assert.DoesNotContain("BrantaClient", exported);
        Assert.DoesNotContain("QRParser", exported);
        Assert.DoesNotContain("AesEncryption", exported);
        Assert.DoesNotContain("IncompleteError", exported);
        Assert.DoesNotContain("TamperedError", exported);
    }

    [Fact]
    public void DestinationType_HasTwentyMembers_AndNoUsdcTon()
    {
        Assert.Equal(20, Enum.GetValues<DestinationType>().Length);
        Assert.Equal(DestinationType.UsdtTon, Enum.Parse<DestinationType>("UsdtTon"));
        Assert.Equal(DestinationType.EthEthereum, Enum.Parse<DestinationType>("EthEthereum"));
        Assert.Equal(DestinationType.SparkInvoice, Enum.Parse<DestinationType>("SparkInvoice"));
        Assert.Throws<ArgumentException>(() => Enum.Parse<DestinationType>("UsdcTon"));
        Assert.Null(DestinationTypeConverter.TryParse("usdc_ton"));
    }

    [Fact]
    public void ConsumerTypes_AreReachable()
    {
        var options = new BrantaApiOptions { Environment = BrantaEnvironment.Staging, ApiKey = "k" };
        Assert.Equal("k", options.ApiKey);

        var service = new BrantaService(BrantaEnvironment.Staging);
        Assert.NotNull(service);

        var payment = new PaymentBuilder()
            .AddDestination("bc1qexample", DestinationType.BitcoinAddress)
            .Build();
        Assert.Single(payment.Destinations);

        var verify = new VerifyResult { Status = VerifyStatus.Unknown, VerifyUrl = "https://example/v2/verify/x" };
        Assert.Equal(VerifyStatus.Unknown, verify.Status);
        Assert.Null(verify.MatchedDestinations);

        var error = new BrantaPaymentException("platformLogoUrl domain does not match the configured API domain");
        Assert.Contains("platformLogoUrl", error.Message);
    }

    [Fact]
    public void DestinationTypes_IsInternal()
    {
        var type = typeof(BrantaService).Assembly.GetType("Branta.DestinationTypes");
        Assert.NotNull(type);
        Assert.False(type!.IsPublic);
        Assert.True(type.IsNotPublic);
        // The rail table and its helpers stay internal.
        Assert.Null(type.GetMethod("EvmTokenType", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetField("EvmTokenRails", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetField("SolanaTokenRails", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetMethod("SolanaTokenType", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetMethod("IsSolanaType", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetField("TronTokenRails", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetMethod("TronTokenType", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetMethod("IsTronType", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetField("TonTokenRails", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetMethod("TonTokenType", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetMethod("IsTonType", BindingFlags.Public | BindingFlags.Static));
        Assert.Null(type.GetMethod("IsSecretKeyAddress", BindingFlags.Public | BindingFlags.Static));
    }

    [Fact]
    public void Brand_IsPublic_AndChildPlatformIsGone()
    {
        var builder = typeof(PaymentBuilder);
        var setBrand = builder.GetMethod("SetBrand", [typeof(string), typeof(string), typeof(string)]);
        Assert.NotNull(setBrand);
        Assert.Equal(typeof(PaymentBuilder), setBrand!.ReturnType);
        Assert.Null(setBrand.GetCustomAttribute<ObsoleteAttribute>());

        var brand = typeof(Payment).GetProperty("Brand");
        Assert.NotNull(brand);
        Assert.Equal(typeof(Platform), brand!.PropertyType);
        Assert.Null(brand.GetCustomAttribute<ObsoleteAttribute>());

        Assert.Null(builder.GetMethod("SetChildPlatform"));
        Assert.Null(typeof(Payment).GetProperty("ChildPlatform"));
        Assert.DoesNotContain(
            typeof(Payment).GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance),
            m => m.Name.Contains("ChildPlatform", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ReasonAndTimeout_AreOnThePublicSurface()
    {
        var timeout = typeof(BrantaApiOptions).GetProperty("Timeout");
        Assert.NotNull(timeout);
        Assert.Equal(typeof(TimeSpan?), timeout!.PropertyType);

        var reason = typeof(BrantaPaymentException).GetProperty("Reason");
        Assert.NotNull(reason);
        Assert.Equal(typeof(BrantaPaymentErrorReason?), reason!.PropertyType);
        Assert.Equal(typeof(string), typeof(BrantaPaymentException).GetProperty("ReasonCode")!.PropertyType);
        Assert.Equal(["ApiKeyWrongEnvironment"], Enum.GetNames<BrantaPaymentErrorReason>());
    }
}
