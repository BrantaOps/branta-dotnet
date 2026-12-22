namespace Branta;

public class BrantaApiOptions
{
    /// <summary>
    /// The environment the SDK talks to. Unset means <see cref="BrantaEnvironment.Staging"/>. A per-call value wins
    /// over the one the service was built with.
    /// </summary>
    public BrantaEnvironment? Environment { get; set; }

    /// <summary>
    /// A key starts with the environment that issued it: <c>branta_live_</c> (Production), <c>branta_staging_</c>
    /// (Staging), or <c>branta_dev_</c> (Localhost). If the prefix does not match the environment, the call fails before
    /// any request. A key with no prefix is not checked.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Secret from the Secrets tab in Guardrail. Signs <c>POST /v2/payments</c> with
    /// <c>X-HMAC-Signature</c> and <c>X-HMAC-Timestamp</c>. Needed when your platform has Require HMAC on.
    /// Server-side only. See https://developer.branta.pro/setup/receive/hmac-signing
    /// </summary>
    public string? HmacSecret { get; set; }

    /// <summary>
    /// Wall-clock limit for each HTTP call (<c>VerifyAsync</c>, <c>AddPaymentAsync</c>, <c>IsApiKeyValidAsync</c>).
    /// Null, zero, or negative means 30 seconds. A limit longer than about 24.8 days is capped at that. A lookup that
    /// times out is <see cref="VerifyStatus.Incomplete"/>. A post that times out throws <see cref="BrantaPaymentException"/>.
    /// It applies to the service, not to a call: set it in the options you build the service with. A per-call
    /// <see cref="BrantaApiOptions"/> ignores it. To limit one call, pass a <see cref="CancellationToken"/>.
    /// </summary>
    public TimeSpan? Timeout { get; set; }
}
