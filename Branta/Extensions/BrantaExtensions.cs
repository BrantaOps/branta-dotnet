using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Branta;

internal static class BrantaExtensions
{
    /// <summary>Wall-clock limit for each HTTP call when <see cref="BrantaApiOptions.Timeout"/> is not set.</summary>
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    // The longest limit that HttpClient.Timeout and CancellationTokenSource.CancelAfter both accept.
    private static readonly TimeSpan MaxTimeout = TimeSpan.FromMilliseconds(int.MaxValue);

    internal const string LiveKeyPrefix = "branta_live_";
    internal const string StagingKeyPrefix = "branta_staging_";
    internal const string DevKeyPrefix = "branta_dev_";

    public static string GetUrl(this BrantaEnvironment environment) => environment switch
    {
        BrantaEnvironment.Staging => "https://api.staging.branta.pro",
        BrantaEnvironment.Production => "https://api.branta.pro",
        BrantaEnvironment.Localhost => "http://localhost:3000",
        _ => throw new ArgumentException($"No URL defined for {environment}")
    };

    /// <summary>The name used for the environment in the wrong-environment message.</summary>
    public static string GetLabel(this BrantaEnvironment environment) => environment switch
    {
        BrantaEnvironment.Staging => "Staging",
        BrantaEnvironment.Production => "Production",
        BrantaEnvironment.Localhost => "Localhost",
        _ => throw new ArgumentException($"No label defined for {environment}")
    };

    public static Uri GetUri(this BrantaApiOptions? defaultOptions, BrantaApiOptions? overrideOptions)
    {
        return new Uri(defaultOptions.GetBaseUrl(overrideOptions));
    }

    public static string GetBaseUrl(this BrantaApiOptions? defaultOptions, BrantaApiOptions? overrideOptions)
        => defaultOptions.GetEnvironment(overrideOptions).GetUrl();

    /// <summary>The environment a call goes to. A per-call environment wins, then the default, then staging.</summary>
    public static BrantaEnvironment GetEnvironment(this BrantaApiOptions? defaultOptions, BrantaApiOptions? overrideOptions)
        => overrideOptions?.Environment ?? defaultOptions?.Environment ?? BrantaEnvironment.Staging;

    /// <summary>
    /// The HTTP limit in effect: <see cref="BrantaApiOptions.Timeout"/> when it is positive, otherwise 30 seconds.
    /// A limit longer than the HTTP stack accepts (about 24.8 days) is capped at that.
    /// </summary>
    public static TimeSpan GetTimeout(this BrantaApiOptions? options)
    {
        var timeout = options?.Timeout;
        if (timeout is null || timeout.Value <= TimeSpan.Zero) return DefaultTimeout;
        return timeout.Value > MaxTimeout ? MaxTimeout : timeout.Value;
    }

    /// <summary>
    /// The environment an API key was issued for, from its prefix (ordinal, so case matters).
    /// Null for a key with no recognized prefix, which includes every key issued before prefixes existed.
    /// </summary>
    public static BrantaEnvironment? GetKeyEnvironment(this string apiKey)
    {
        if (apiKey.StartsWith(LiveKeyPrefix, StringComparison.Ordinal)) return BrantaEnvironment.Production;
        if (apiKey.StartsWith(StagingKeyPrefix, StringComparison.Ordinal)) return BrantaEnvironment.Staging;
        if (apiKey.StartsWith(DevKeyPrefix, StringComparison.Ordinal)) return BrantaEnvironment.Localhost;
        return null;
    }

    /// <summary>
    /// The error for a prefixed key that was issued for another environment than the call goes to, or null.
    /// The message names both environments and never contains the key.
    /// </summary>
    public static BrantaPaymentException? CheckApiKeyEnvironment(
        this BrantaApiOptions? defaultOptions, BrantaApiOptions? overrideOptions, string apiKey)
    {
        var keyEnvironment = apiKey.GetKeyEnvironment();
        var environment = defaultOptions.GetEnvironment(overrideOptions);
        if (keyEnvironment is null || keyEnvironment == environment) return null;

        var label = environment.GetLabel();
        return new BrantaPaymentException(
            $"This API key was issued for {keyEnvironment.Value.GetLabel()} but the SDK is set to {label}. Use a {label} key, or change the environment.",
            BrantaPaymentErrorReason.ApiKeyWrongEnvironment);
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
