namespace Oficialia.Desktop.Core.Services;

// Things only Windows can do (message boxes, file pickers, opening a PDF). ViewModels use
// these interfaces so they stay free of WPF and tests can answer "yes"/"no" by themselves.
// The real implementations are in Oficialia.Desktop/Services.

public interface IDialogService
{
    // Asks a yes/no question. true = yes.
    bool Confirm(string message);
}

public interface IPdfService
{
    // Lets the person choose a PDF. null = cancelled.
    string? PickPdf();

    // Opens the content with the PC's default PDF viewer. write = fills the stream it gets.
    Task OpenAsync(string fileName, Func<Stream, Task> write);
}

public interface IThemeService
{
    bool IsDark { get; }

    // Changes every color right away and remembers the choice for the next start.
    void SetDark(bool dark);
}
