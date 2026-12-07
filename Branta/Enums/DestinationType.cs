using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Branta;

internal class DestinationTypeConverter : JsonConverter<DestinationType>
{
    public static DestinationType? TryParse(string? value)
    {
        if (value == null) return null;
        foreach (var field in typeof(DestinationType).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var attr = field.GetCustomAttribute<JsonPropertyNameAttribute>();
            if ((attr?.Name ?? field.Name) == value)
                return (DestinationType)field.GetValue(null)!;
        }
        return null;
    }

    public static void WriteValue(Utf8JsonWriter writer, DestinationType value)
    {
        var field = typeof(DestinationType).GetField(value.ToString())!;
        var attr = field.GetCustomAttribute<JsonPropertyNameAttribute>();
        writer.WriteStringValue(attr?.Name ?? value.ToString());
    }

    public override DestinationType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        return TryParse(value) ?? throw new JsonException($"Unknown DestinationType: {value}");
    }

    public override void Write(Utf8JsonWriter writer, DestinationType value, JsonSerializerOptions options)
        => WriteValue(writer, value);
}

internal class NullableDestinationTypeConverter : JsonConverter<DestinationType?>
{
    public override DestinationType? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        return DestinationTypeConverter.TryParse(reader.GetString());
    }

    public override void Write(Utf8JsonWriter writer, DestinationType? value, JsonSerializerOptions options)
    {
        if (value == null)
        {
            writer.WriteNullValue();
            return;
        }
        DestinationTypeConverter.WriteValue(writer, value.Value);
    }
}

[JsonConverter(typeof(DestinationTypeConverter))]
public enum DestinationType
{
    [JsonPropertyName("bitcoin_address")]
    BitcoinAddress,
    [JsonPropertyName("bolt11")]
    Bolt11,
    [JsonPropertyName("ark_address")]
    ArkAddress,
    [JsonPropertyName("silent_payment")]
    SilentPayment,
    [JsonPropertyName("spark_invoice")]
    SparkInvoice,
    [JsonPropertyName("usdt_polygon")]
    UsdtPolygon,
    [JsonPropertyName("usdc_polygon")]
    UsdcPolygon,
    [JsonPropertyName("usdt_ethereum")]
    UsdtEthereum,
    [JsonPropertyName("usdc_ethereum")]
    UsdcEthereum,
    [JsonPropertyName("usdt_bsc")]
    UsdtBsc,
    [JsonPropertyName("usdc_bsc")]
    UsdcBsc,
    [JsonPropertyName("usdt_tron")]
    UsdtTron,
    [JsonPropertyName("usdt_ton")]
    UsdtTon,
    [JsonPropertyName("usdt_solana")]
    UsdtSolana,
    [JsonPropertyName("usdc_solana")]
    UsdcSolana,
    [JsonPropertyName("usdt_base")]
    UsdtBase,
    [JsonPropertyName("usdc_base")]
    UsdcBase,
    [JsonPropertyName("usdt_arbitrum")]
    UsdtArbitrum,
    [JsonPropertyName("usdc_arbitrum")]
    UsdcArbitrum,
    [JsonPropertyName("eth_ethereum")]
    EthEthereum
}

/// <summary>An ERC-681 <c>ethereum:&lt;contract&gt;@&lt;chainId&gt;/transfer</c> rail.</summary>
internal sealed record EvmTokenRail(long ChainId, string Contract, DestinationType Type);

/// <summary>A Solana Pay <c>solana:&lt;recipient&gt;?spl-token=&lt;mint&gt;</c> rail.</summary>
internal sealed record SolanaTokenRail(string Mint, DestinationType Type);

/// <summary>A <c>tron:&lt;recipient&gt;?token=&lt;contract&gt;</c> rail.</summary>
internal sealed record TronTokenRail(string Contract, DestinationType Type);

/// <summary>A <c>ton://transfer/&lt;recipient&gt;?jetton=&lt;master&gt;</c> rail.</summary>
internal sealed record TonTokenRail(string Master, DestinationType Type);

/// <summary>
/// Internal helpers for destination types used by verify and encrypt.
/// </summary>
internal static class DestinationTypes
{
    /// <summary>
    /// Chain id plus token contract select exactly one destination type.
    /// Contracts are lowercase so lookup is case-insensitive.
    /// </summary>
    internal static readonly IReadOnlyList<EvmTokenRail> EvmTokenRails =
    [
        new(1, "0xa0b86991c6218b36c1d19d4a2e9eb0ce3606eb48", DestinationType.UsdcEthereum),
        new(1, "0xdac17f958d2ee523a2206206994597c13d831ec7", DestinationType.UsdtEthereum),
        new(137, "0x3c499c542cef5e3811e1192ce70d8cc03d5c3359", DestinationType.UsdcPolygon),
        new(137, "0xc2132d05d31c914a87c6611c10748aeb04b58e8f", DestinationType.UsdtPolygon),
        new(8453, "0x833589fcd6edb6e08f4c7c32d4f71b54bda02913", DestinationType.UsdcBase),
        new(8453, "0xfde4c96c8593536e31f229ea8f37b2ada2699bb2", DestinationType.UsdtBase),
        new(42161, "0xaf88d065e77c8cc2239327c5edb3a432268e5831", DestinationType.UsdcArbitrum),
        new(42161, "0xfd086bc7cd5c481dcc9c85ebe478a1c0b69fcbb9", DestinationType.UsdtArbitrum),
        new(56, "0x8ac76a51cc950d9822d68b83fe1ad97b32cd580d", DestinationType.UsdcBsc),
        new(56, "0x55d398326f99059ff775485246999027b3197955", DestinationType.UsdtBsc),
    ];

    /// <summary>The destination type for a chain id and token contract, if they name a rail.</summary>
    internal static DestinationType? EvmTokenType(long chainId, string contract)
    {
        var needle = contract.ToLowerInvariant();
        foreach (var rail in EvmTokenRails)
        {
            if (rail.ChainId == chainId && rail.Contract == needle) return rail.Type;
        }
        return null;
    }

    /// <summary>
    /// Solana Pay <c>spl-token</c> mint selects exactly one destination type.
    /// Mints are base58, so they are case-sensitive.
    /// </summary>
    internal static readonly IReadOnlyList<SolanaTokenRail> SolanaTokenRails =
    [
        new("EPjFWdd5AufqSSqeM2qN1xzybapC8G4wEGGkZwyTDt1v", DestinationType.UsdcSolana),
        new("Es9vMFrzaCERmJfrF4H2FYD4KCoNkY11McCe8BenwNYB", DestinationType.UsdtSolana),
    ];

    /// <summary>The destination type for a Solana Pay <c>spl-token</c> mint, if it names a rail.</summary>
    internal static DestinationType? SolanaTokenType(string mint)
    {
        foreach (var rail in SolanaTokenRails)
        {
            if (rail.Mint == mint) return rail.Type;
        }
        return null;
    }

    /// <summary>Solana addresses are case-sensitive base58.</summary>
    internal static bool IsSolanaType(DestinationType type) =>
        SolanaTokenRails.Any(rail => rail.Type == type);

    /// <summary>
    /// <c>tron:</c> <c>token</c> contract selects exactly one destination type.
    /// Contracts are base58, so they are case-sensitive.
    /// </summary>
    internal static readonly IReadOnlyList<TronTokenRail> TronTokenRails =
    [
        new("TR7NHqjeKQxGTCi8q8ZY4pL8otSzgjLj6t", DestinationType.UsdtTron),
    ];

    /// <summary>The destination type for a <c>tron:</c> <c>token</c> contract, if it names a rail.</summary>
    internal static DestinationType? TronTokenType(string contract)
    {
        foreach (var rail in TronTokenRails)
        {
            if (rail.Contract == contract) return rail.Type;
        }
        return null;
    }

    /// <summary>Tron addresses are case-sensitive base58.</summary>
    internal static bool IsTronType(DestinationType type) =>
        TronTokenRails.Any(rail => rail.Type == type);

    /// <summary>
    /// <c>ton://transfer</c> <c>jetton</c> master selects exactly one destination type.
    /// Masters are base64url, so they are case-sensitive.
    /// </summary>
    internal static readonly IReadOnlyList<TonTokenRail> TonTokenRails =
    [
        new("EQCxE6mUtQJKFnGfaROTKOt1lZbDiiX1kCixRv7Nw2Id_sDs", DestinationType.UsdtTon),
    ];

    /// <summary>The destination type for a <c>ton://transfer</c> <c>jetton</c> master, if it names a rail.</summary>
    internal static DestinationType? TonTokenType(string master)
    {
        foreach (var rail in TonTokenRails)
        {
            if (rail.Master == master) return rail.Type;
        }
        return null;
    }

    /// <summary>TON addresses are case-sensitive base64url, and one wallet has several string forms.</summary>
    internal static bool IsTonType(DestinationType type) =>
        TonTokenRails.Any(rail => rail.Type == type);

    private static readonly HashSet<DestinationType> UuidSecretTypes =
    [
        DestinationType.BitcoinAddress,
        // Native ETH on mainnet. There is no token contract, so the chain id alone selects the type.
        DestinationType.EthEthereum,
    ];

    /// <summary>Address rails encrypted with one random UUID secret (not a derived key).</summary>
    internal static bool IsSecretKeyAddress(DestinationType type) =>
        UuidSecretTypes.Contains(type)
        || EvmTokenRails.Any(rail => rail.Type == type)
        || IsSolanaType(type)
        || IsTronType(type)
        || IsTonType(type);
}
