using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Branta;

internal static class BrantaExtensions
{
    public static string GetUrl(this BrantaEnvironment environment) => environment switch
    {
        BrantaEnvironment.Staging => "https://staging.guardrail.branta.pro",
        BrantaEnvironment.Production => "https://guardrail.branta.pro",
        BrantaEnvironment.Localhost => "http://localhost:3000",
        _ => throw new ArgumentException($"No URL defined for {environment}")
    };

    public static Uri GetUri(this BrantaApiOptions? defaultOptions, BrantaApiOptions? overrideOptions)
    {
        return new Uri(defaultOptions.GetBaseUrl(overrideOptions));
    }

    public static string GetBaseUrl(this BrantaApiOptions? defaultOptions, BrantaApiOptions? overrideOptions)
    {
        var environment = overrideOptions?.Environment ?? defaultOptions?.Environment
            ?? throw new Exception("Branta: Environment is a required option.");

        return environment.GetUrl();
    }

    public static string? GetApiKey(this BrantaApiOptions? defaultOptions, BrantaApiOptions? overrideOptions)
        => overrideOptions?.ApiKey ?? defaultOptions?.ApiKey;

    public static string? GetHmacSecret(this BrantaApiOptions? defaultOptions, BrantaApiOptions? overrideOptions)
        => overrideOptions?.HmacSecret ?? defaultOptions?.HmacSecret;

    public static bool IsBolt11(this string value) =>
        value.StartsWith("lnbc", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("lntb", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("lnbcrt", StringComparison.OrdinalIgnoreCase);

    public static bool IsArk(this string value) =>
        value.StartsWith("ark1", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("tark1", StringComparison.OrdinalIgnoreCase);

    public static bool IsSilentPayment(this string value) =>
        value.StartsWith("sp1", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("tsp1", StringComparison.OrdinalIgnoreCase);

    // One of the five Spark network prefixes, then only Bech32 characters. Letter case is ignored. Checksum and signature
    // are the wallet's job, so they are not checked here.
    private static readonly Regex SparkInvoicePattern = new(
        "^spark(?:rt|t|s|l)?1[qpzry9x8gf2tvdw0s3jn54khce6mua7l]+$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    // A Spark address is 68 to 70 characters and has no signature. The shortest signed invoice is well over 150.
    private const int SparkInvoiceMinLength = 101;

    /// <summary>A signed Spark invoice (sats or a Spark token). A Spark address, which is only an identity key, is not one.</summary>
    public static bool IsSparkInvoice(this string value) =>
        value.Length >= SparkInvoiceMinLength && SparkInvoicePattern.IsMatch(value);

    /// <summary>bolt11, Ark, silent payments, and Spark invoices encrypt with a key derived from the value.</summary>
    public static DestinationType? GetDerivedKeyType(this string value)
    {
        if (value.IsBolt11()) return DestinationType.Bolt11;
        if (value.IsArk()) return DestinationType.ArkAddress;
        if (value.IsSilentPayment()) return DestinationType.SilentPayment;
        if (value.IsSparkInvoice()) return DestinationType.SparkInvoice;
        return null;
    }

    public static string ToNormalizedHash(this string value)
    {
        var normalized = value.ToLowerInvariant();

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized)));
    }

    public static string ToUrlFragment(this Dictionary<string, string> keys)
    {
        var fragments = keys.Select(key => $"k-{key.Key}={key.Value}");

        return "#" + string.Join("&", fragments);
    }
}
