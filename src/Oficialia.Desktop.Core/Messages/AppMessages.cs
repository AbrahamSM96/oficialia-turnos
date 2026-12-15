using Oficialia.Shared.Auth;

namespace Oficialia.Desktop.Core.Messages;

// Messages sent through the messenger (IMessenger) between parts of the app that do not
// know each other. Observer pattern: the sender publishes, whoever registered for that
// message type reacts. E.g. LoginViewModel sends LoggedIn; MainViewModel hears it and
// switches to the main screen. Neither holds a reference to the other.

public sealed record LoggedInMessage(LoginResponse Login);

public sealed record PasswordChangedMessage;

public sealed record LoggedOutMessage;

// The API answered 401 to a logged-in user: the token expired or was revoked.
public sealed record SessionExpiredMessage;
