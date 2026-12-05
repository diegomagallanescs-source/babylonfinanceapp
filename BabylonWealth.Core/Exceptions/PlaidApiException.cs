namespace BabylonWealth.Core.Exceptions;

/// <summary>Raised when Plaid's API rejects a call. Carries Plaid's error_code so callers can react (e.g. ITEM_LOGIN_REQUIRED).</summary>
public class PlaidApiException : Exception
{
    public string? ErrorType { get; }
    public string? ErrorCode { get; }
    public string? RequestId { get; }

    public PlaidApiException(string message, string? errorType = null, string? errorCode = null, string? requestId = null)
        : base(message)
    {
        ErrorType = errorType;
        ErrorCode = errorCode;
        RequestId = requestId;
    }
}
