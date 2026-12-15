namespace Oficialia.Desktop.Core.Services;

// Any failed call to the API, already translated into something to show the user.
//   StatusCode = HTTP status (0 = the server could not be reached)
//   Message    = Spanish text for the user (from the API, or a generic one)
//   Errors     = field -> messages, for validation errors (400) to show next to inputs
public sealed class ApiException(int statusCode, string message, IReadOnlyDictionary<string, string[]>? errors = null)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors ?? new Dictionary<string, string[]>();

    // First message of all field errors, or the general message.
    public string FirstMessage => Errors.Values.SelectMany(m => m).FirstOrDefault() ?? Message;
}
