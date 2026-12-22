namespace Branta;

/// <summary>
/// The machine-readable cause of a <see cref="BrantaPaymentException"/>. <see cref="BrantaPaymentException.Reason"/>
/// is null for every failure that has no named reason.
/// </summary>
public enum BrantaPaymentErrorReason
{
    /// <summary>
    /// The API key was issued for another environment than the SDK is set to. Nothing was sent.
    /// <see cref="BrantaPaymentException.ReasonCode"/> is <c>api_key_wrong_environment</c>, the same in every Branta SDK.
    /// </summary>
    ApiKeyWrongEnvironment = 1,
}
