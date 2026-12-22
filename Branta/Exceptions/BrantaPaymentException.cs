namespace Branta;

public class BrantaPaymentException : Exception
{
    public BrantaPaymentException(string message) : base(message)
    {
    }

    public BrantaPaymentException(string message, Exception innerException) : base(message, innerException)
    {
    }

    public BrantaPaymentException(string message, BrantaPaymentErrorReason reason) : base(message)
    {
        Reason = reason;
    }

    /// <summary>The named cause, or null when the failure has none. Branch on this, not on <see cref="Exception.Message"/>.</summary>
    public BrantaPaymentErrorReason? Reason { get; }

    /// <summary>
    /// The stable name of <see cref="Reason"/>, the same in every Branta SDK (for example <c>api_key_wrong_environment</c>).
    /// Null when <see cref="Reason"/> is null.
    /// </summary>
    public string? ReasonCode => Reason switch
    {
        BrantaPaymentErrorReason.ApiKeyWrongEnvironment => "api_key_wrong_environment",
        _ => null,
    };
}
