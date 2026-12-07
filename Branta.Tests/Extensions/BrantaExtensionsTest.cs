using Branta;
using System.Text.RegularExpressions;

namespace Branta.Tests.Extensions;

public class BrantaExtensionsTest
{
    // GetUrl

    [Fact]
    public void GetUrl_Localhost()
    {
        Assert.Equal("http://localhost:3000", BrantaEnvironment.Localhost.GetUrl());
    }

    [Fact]
    public void GetUrl_Production()
    {
        Assert.Equal("https://guardrail.branta.pro", BrantaEnvironment.Production.GetUrl());
    }

    [Fact]
    public void GetUrl_Staging()
    {
        Assert.Equal("https://staging.guardrail.branta.pro", BrantaEnvironment.Staging.GetUrl());
    }

    // IsBolt11

    [Fact]
    public void IsBolt11_ReturnsTrue_ForLnbcPrefix()
    {
        Assert.True("lnbc100n1ptest".IsBolt11());
    }

    [Fact]
    public void IsBolt11_ReturnsTrue_ForLntbPrefix()
    {
        Assert.True("lntb100n1ptest".IsBolt11());
    }

    [Fact]
    public void IsBolt11_ReturnsTrue_ForLnbcrtPrefix()
    {
        Assert.True("lnbcrt100n1ptest".IsBolt11());
    }

    [Fact]
    public void IsBolt11_IsCaseInsensitive()
    {
        Assert.True("LNBC100N1PTEST".IsBolt11());
    }

    [Fact]
    public void IsBolt11_ReturnsFalse_ForNonBolt11Values()
    {
        Assert.False("bc1qabc".IsBolt11());
        Assert.False("ark1qqjqtest".IsBolt11());
    }

    // IsArk

    [Fact]
    public void IsArk_ReturnsTrue_ForArk1Prefix()
    {
        Assert.True("ark1qqjqtest".IsArk());
    }

    [Fact]
    public void IsArk_IsCaseInsensitive()
    {
        Assert.True("ARK1QQJQTEST".IsArk());
    }

    [Fact]
    public void IsArk_ReturnsTrue_ForTark1Prefix()
    {
        Assert.True("tark1qqjqtest".IsArk());
        Assert.True("TARK1QQJQTEST".IsArk());
    }

    [Fact]
    public void IsArk_ReturnsFalse_ForNonArkValues()
    {
        Assert.False("bc1qabc".IsArk());
    }

    // IsSilentPayment

    [Fact]
    public void IsSilentPayment_ReturnsTrue_ForSp1Prefix()
    {
        Assert.True("sp1qqwl5p9jhz0000h5zkvlf9gfqv9dl9qjp5ggq5x3fw".IsSilentPayment());
    }

    [Fact]
    public void IsSilentPayment_ReturnsTrue_ForTsp1Prefix()
    {
        Assert.True("tsp1qqwl5p9jhz0000h5zkvlf9gfqv9dl9qjp5ggq5x3fw".IsSilentPayment());
    }

    [Fact]
    public void IsSilentPayment_IsCaseInsensitive()
    {
        Assert.True("SP1QQWL5P9JHZ".IsSilentPayment());
    }

    [Fact]
    public void IsSilentPayment_ReturnsFalse_ForNonSpValues()
    {
        Assert.False("bc1qabc".IsSilentPayment());
        Assert.False("ark1qqjqtest".IsSilentPayment());
    }

    // GetDerivedKeyType

    [Fact]
    public void GetDerivedKeyType_ReturnsBolt11_ForBolt11Invoice()
    {
        Assert.Equal(DestinationType.Bolt11, "lnbc100n1ptest".GetDerivedKeyType());
    }

    [Fact]
    public void GetDerivedKeyType_ReturnsArkAddress_ForArkAddress()
    {
        Assert.Equal(DestinationType.ArkAddress, "ark1qqjqtest".GetDerivedKeyType());
        Assert.Equal(DestinationType.ArkAddress, "tark1qqjqtest".GetDerivedKeyType());
    }

    [Fact]
    public void GetDerivedKeyType_ReturnsSilentPayment_ForSilentPaymentAddress()
    {
        Assert.Equal(DestinationType.SilentPayment, "sp1qqwl5p9jhz0000h5zkvlf9gfqv9dl9qjp5ggq5x3fw".GetDerivedKeyType());
    }

    [Fact]
    public void GetDerivedKeyType_ReturnsSparkInvoice_ForSparkInvoice()
    {
        var invoice = "spark1p" + new string('q', 150);
        Assert.Equal(DestinationType.SparkInvoice, invoice.GetDerivedKeyType());
        Assert.Equal(DestinationType.SparkInvoice, invoice.ToUpperInvariant().GetDerivedKeyType());
    }

    [Fact]
    public void GetDerivedKeyType_ReturnsNull_ForSparkAddress()
    {
        Assert.Null("spark1pgssyuuuhnrrdjswal5c3s3rafw9w3y5dd4cjy3duxlf7hjzkp0rqx6dj6mrhu".GetDerivedKeyType());
    }

    // IsSparkInvoice

    [Fact]
    public void IsSparkInvoice_AcceptsAllFiveNetworkPrefixes()
    {
        foreach (var prefix in new[] { "spark1", "sparkrt1", "sparkt1", "sparks1", "sparkl1" })
            Assert.True((prefix + new string('q', 120)).IsSparkInvoice());
    }

    [Fact]
    public void IsSparkInvoice_NeedsMoreThan100Characters()
    {
        Assert.False(("spark1" + new string('q', 94)).IsSparkInvoice());
        Assert.True(("spark1" + new string('q', 95)).IsSparkInvoice());
    }

    [Fact]
    public void IsSparkInvoice_RejectsCharactersOutsideBech32AndUnlistedPrefixes()
    {
        Assert.False(("spark1" + new string('q', 120) + "b").IsSparkInvoice());
        Assert.False(("sparkx1" + new string('q', 120)).IsSparkInvoice());
        Assert.False(("spark" + new string('q', 120)).IsSparkInvoice());
        Assert.False("".IsSparkInvoice());
    }

    [Fact]
    public void GetDerivedKeyType_ReturnsNull_ForBitcoinAddress()
    {
        Assert.Null("1A1zP1eP5QGefi2DMPTfTL5SLmv7DivfNa".GetDerivedKeyType());
    }

    // ToNormalizedHash

    [Fact]
    public void ToNormalizedHash_Returns64CharUppercaseHex()
    {
        var hash = "lnbc100n1ptest".ToNormalizedHash();
        Assert.Matches(new Regex("^[0-9A-F]{64}$"), hash);
    }

    // Fixed vectors, asserted by every Branta SDK.
    [Fact]
    public void ToNormalizedHash_FixedVector_MatchesEverySdk()
    {
        Assert.Equal("9F86D081884C7D659A2FEAA0C55AD015A3BF4F1B2B0B822CD15D6C15B0F00A08", "test".ToNormalizedHash());
        Assert.Equal("9F86D081884C7D659A2FEAA0C55AD015A3BF4F1B2B0B822CD15D6C15B0F00A08", "TEST".ToNormalizedHash());
        Assert.Equal(
            "261D7974DC0541402A222AC17973D3FF412878C1C179FCD4D866094D610B4496",
            "LNBC10U1PTestInvoice".ToNormalizedHash());
    }

    [Fact]
    public void ToNormalizedHash_IsCaseInsensitive()
    {
        Assert.Equal("lnbc100n1ptest".ToNormalizedHash(), "LNBC100N1PTEST".ToNormalizedHash());
    }

    // ToUrlFragment

    [Fact]
    public void ToUrlFragment_FormatsPairsWithKPrefix()
    {
        var fragment = new Dictionary<string, string> { { "zkId1", "secret1" } }.ToUrlFragment();
        Assert.Equal("#k-zkId1=secret1", fragment);
    }

    [Fact]
    public void ToUrlFragment_JoinsMultiplePairsWithAmpersand()
    {
        var fragment = new Dictionary<string, string> { { "a", "1" }, { "b", "2" } }.ToUrlFragment();
        Assert.Equal("#k-a=1&k-b=2", fragment);
    }
}
