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

// Show the document form. DocumentId null = register a new one.
public sealed record OpenDocumentMessage(long? DocumentId);

// The form was closed: go back to the page that opened it.
public sealed record DocumentClosedMessage;

// A document was created or changed: lists showing it are out of date.
public sealed record DocumentSavedMessage;
