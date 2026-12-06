using Branta;

namespace Branta.Tests.Enums;

public class DestinationTypesTest
{
    [Fact]
    public void EvmTokenRails_CoverFiveNetworksWithOneTypeEach()
    {
        Assert.Equal(10, DestinationTypes.EvmTokenRails.Count);
        Assert.Equal(
            new long[] { 1, 56, 137, 8453, 42161 },
            DestinationTypes.EvmTokenRails.Select(r => r.ChainId).Distinct().OrderBy(c => c).ToArray());
        Assert.Equal(10, DestinationTypes.EvmTokenRails.Select(r => r.Type).Distinct().Count());
        Assert.All(DestinationTypes.EvmTokenRails, rail => Assert.Equal(rail.Contract.ToLowerInvariant(), rail.Contract));
    }

    [Fact]
    public void EvmTokenType_SelectsByChainIdAndContract()
    {
        const string baseUsdc = "0x833589fCD6eDb6E08f4c7C32D4f71b54bdA02913";
        Assert.Equal(DestinationType.UsdcBase, DestinationTypes.EvmTokenType(8453, baseUsdc));
        Assert.Equal(DestinationType.UsdcBase, DestinationTypes.EvmTokenType(8453, baseUsdc.ToLowerInvariant()));
        // Same contract on the wrong chain is not a rail.
        Assert.Null(DestinationTypes.EvmTokenType(1, baseUsdc));
        // Polygon bridged USDC.e is not the native USDC contract.
        Assert.Null(DestinationTypes.EvmTokenType(137, "0x2791bca1f2de4661ed88a30c99a7a9449aa84174"));
        // Arbitrum Nova is not Arbitrum One.
        Assert.Null(DestinationTypes.EvmTokenType(42170, "0xaf88d065e77c8cc2239327c5edb3a432268e5831"));
    }

    [Fact]
    public void SolanaTokenRails_CoverUsdcAndUsdtWithOneTypeEach()
    {
        Assert.Equal(2, DestinationTypes.SolanaTokenRails.Count);
        Assert.Equivalent(
            new[] { DestinationType.UsdcSolana, DestinationType.UsdtSolana },
            DestinationTypes.SolanaTokenRails.Select(r => r.Type).ToArray());
        Assert.Equal(2, DestinationTypes.SolanaTokenRails.Select(r => r.Mint).Distinct().Count());
    }

    [Fact]
    public void SolanaTokenType_SelectsByExactMint()
    {
        const string usdc = "EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v";
        const string usdt = "Es9vMFrzaCERmJfrF4H2FYD4KCoNkY11McCe8BenwNYB";
        Assert.Equal(DestinationType.UsdcSolana, DestinationTypes.SolanaTokenType(usdc));
        Assert.Equal(DestinationType.UsdtSolana, DestinationTypes.SolanaTokenType(usdt));
        // Mints are base58, so they are case-sensitive.
        Assert.Null(DestinationTypes.SolanaTokenType(usdc.ToLowerInvariant()));
        Assert.Null(DestinationTypes.SolanaTokenType(usdt.ToUpperInvariant()));
        Assert.Null(DestinationTypes.SolanaTokenType(""));
        Assert.Null(DestinationTypes.SolanaTokenType("So11111111111111111111111111111111111111112"));
    }

    [Fact]
    public void IsSolanaType_IsOnlyTheTwoSolanaStablecoins()
    {
        Assert.True(DestinationTypes.IsSolanaType(DestinationType.UsdcSolana));
        Assert.True(DestinationTypes.IsSolanaType(DestinationType.UsdtSolana));
        Assert.False(DestinationTypes.IsSolanaType(DestinationType.BitcoinAddress));
        Assert.False(DestinationTypes.IsSolanaType(DestinationType.UsdtTron));
        Assert.False(DestinationTypes.IsSolanaType(DestinationType.UsdcBase));
    }

    [Fact]
    public void TronTokenRails_CoverUsdtWithOneType()
    {
        Assert.Single(DestinationTypes.TronTokenRails);
        Assert.Equal(DestinationType.UsdtTron, DestinationTypes.TronTokenRails[0].Type);
        Assert.Equal("TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t", DestinationTypes.TronTokenRails[0].Contract);
    }

    [Fact]
    public void TronTokenType_SelectsByExactContract()
    {
        const string usdt = "TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t";
        Assert.Equal(DestinationType.UsdtTron, DestinationTypes.TronTokenType(usdt));
        // Contracts are base58, so they are case-sensitive.
        Assert.Null(DestinationTypes.TronTokenType(usdt.ToLowerInvariant()));
        Assert.Null(DestinationTypes.TronTokenType(usdt.ToUpperInvariant()));
        Assert.Null(DestinationTypes.TronTokenType(""));
        Assert.Null(DestinationTypes.TronTokenType("T9yD14Nj9j7xAB4dbGeiX9h8unkKHxuWwb"));
    }

    [Fact]
    public void IsTronType_IsOnlyUsdtTron()
    {
        Assert.True(DestinationTypes.IsTronType(DestinationType.UsdtTron));
        Assert.False(DestinationTypes.IsTronType(DestinationType.UsdtSolana));
        Assert.False(DestinationTypes.IsTronType(DestinationType.UsdtTon));
        Assert.False(DestinationTypes.IsTronType(DestinationType.BitcoinAddress));
        Assert.False(DestinationTypes.IsTronType(DestinationType.UsdtEthereum));
    }

    [Fact]
    public void TonTokenRails_CoverUsdtWithOneType()
    {
        Assert.Single(DestinationTypes.TonTokenRails);
        Assert.Equal(DestinationType.UsdtTon, DestinationTypes.TonTokenRails[0].Type);
        Assert.Equal("EQCxE6mUtQJKFnGfaROTKOt1lZbDiiX1kCixRv7Nw2Id_sDs", DestinationTypes.TonTokenRails[0].Master);
    }

    [Fact]
    public void TonTokenType_SelectsByExactMaster()
    {
        const string usdt = "EQCxE6mUtQJKFnGfaROTKOt1lZbDiiX1kCixRv7Nw2Id_sDs";
        Assert.Equal(DestinationType.UsdtTon, DestinationTypes.TonTokenType(usdt));
        // Masters are base64url, so they are case-sensitive.
        Assert.Null(DestinationTypes.TonTokenType(usdt.ToLowerInvariant()));
        Assert.Null(DestinationTypes.TonTokenType(usdt.ToUpperInvariant()));
        Assert.Null(DestinationTypes.TonTokenType(""));
        Assert.Null(DestinationTypes.TonTokenType("EQDtFpEwcFAEcRe5mLVh2N6C0y-_tur3BYOM93pEZPw390by"));
    }

    [Fact]
    public void IsTonType_IsOnlyUsdtTon()
    {
        Assert.True(DestinationTypes.IsTonType(DestinationType.UsdtTon));
        Assert.False(DestinationTypes.IsTonType(DestinationType.UsdtTron));
        Assert.False(DestinationTypes.IsTonType(DestinationType.UsdtSolana));
        Assert.False(DestinationTypes.IsTonType(DestinationType.BitcoinAddress));
        Assert.False(DestinationTypes.IsTonType(DestinationType.UsdtEthereum));
    }

    [Fact]
    public void EthEthereum_IsNativeAndNotATokenRail()
    {
        Assert.True(DestinationTypes.IsSecretKeyAddress(DestinationType.EthEthereum));
        Assert.DoesNotContain(DestinationTypes.EvmTokenRails, rail => rail.Type == DestinationType.EthEthereum);
        Assert.False(DestinationTypes.IsSolanaType(DestinationType.EthEthereum));
        Assert.False(DestinationTypes.IsTronType(DestinationType.EthEthereum));
        Assert.False(DestinationTypes.IsTonType(DestinationType.EthEthereum));
    }

    [Fact]
    public void IsSecretKeyAddress_CoversBitcoinEvmSolanaTronTonRails()
    {
        Assert.True(DestinationTypes.IsSecretKeyAddress(DestinationType.BitcoinAddress));
        foreach (var rail in DestinationTypes.EvmTokenRails)
            Assert.True(DestinationTypes.IsSecretKeyAddress(rail.Type), rail.Type.ToString());
        foreach (var rail in DestinationTypes.SolanaTokenRails)
            Assert.True(DestinationTypes.IsSecretKeyAddress(rail.Type), rail.Type.ToString());
        foreach (var rail in DestinationTypes.TronTokenRails)
            Assert.True(DestinationTypes.IsSecretKeyAddress(rail.Type), rail.Type.ToString());
        Assert.True(DestinationTypes.IsSecretKeyAddress(DestinationType.UsdtTron));
        foreach (var rail in DestinationTypes.TonTokenRails)
            Assert.True(DestinationTypes.IsSecretKeyAddress(rail.Type), rail.Type.ToString());
        Assert.True(DestinationTypes.IsSecretKeyAddress(DestinationType.UsdtTon));
        Assert.True(DestinationTypes.IsSecretKeyAddress(DestinationType.EthEthereum));
        Assert.False(DestinationTypes.IsSecretKeyAddress(DestinationType.Bolt11));
        Assert.False(DestinationTypes.IsSecretKeyAddress(DestinationType.ArkAddress));
        Assert.False(DestinationTypes.IsSecretKeyAddress(DestinationType.SilentPayment));
        Assert.False(DestinationTypes.IsSecretKeyAddress(DestinationType.SparkInvoice));
    }

    [Fact]
    public void DestinationType_HasTwentyMembers_AndNoUsdcTon()
    {
        Assert.Equal(20, Enum.GetValues<DestinationType>().Length);
        Assert.Equal(DestinationType.SparkInvoice, Enum.Parse<DestinationType>("SparkInvoice"));
        Assert.Null(DestinationTypeConverter.TryParse("usdc_ton"));
    }

    [Theory]
    [InlineData(DestinationType.UsdtEthereum, "usdt_ethereum")]
    [InlineData(DestinationType.UsdcEthereum, "usdc_ethereum")]
    [InlineData(DestinationType.UsdtBsc, "usdt_bsc")]
    [InlineData(DestinationType.UsdcBsc, "usdc_bsc")]
    [InlineData(DestinationType.UsdtBase, "usdt_base")]
    [InlineData(DestinationType.UsdcBase, "usdc_base")]
    [InlineData(DestinationType.UsdtArbitrum, "usdt_arbitrum")]
    [InlineData(DestinationType.UsdcArbitrum, "usdc_arbitrum")]
    [InlineData(DestinationType.UsdtTron, "usdt_tron")]
    [InlineData(DestinationType.UsdtTon, "usdt_ton")]
    [InlineData(DestinationType.UsdtSolana, "usdt_solana")]
    [InlineData(DestinationType.UsdcSolana, "usdc_solana")]
    [InlineData(DestinationType.EthEthereum, "eth_ethereum")]
    public void StableTypes_SerializeToWireNames(DestinationType type, string wire)
    {
        Assert.Equal($"\"{wire}\"", System.Text.Json.JsonSerializer.Serialize(type));
        Assert.Equal(type, System.Text.Json.JsonSerializer.Deserialize<DestinationType>($"\"{wire}\""));
    }
}
