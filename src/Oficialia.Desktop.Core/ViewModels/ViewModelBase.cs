using CommunityToolkit.Mvvm.ComponentModel;
using Oficialia.Desktop.Core.Services;

namespace Oficialia.Desktop.Core.ViewModels;

// Base for every ViewModel. A ViewModel holds the state and actions of one screen;
// the XAML view only displays it through data binding (MVVM).
//
// [ObservableProperty] on a field generates a public property that notifies the view
// when it changes: "_isBusy" -> "IsBusy". "partial" lets the generator add that code.
public abstract partial class ViewModelBase : ObservableObject
{
    // True while waiting for the server: the view shows a loading indicator and
    // disables buttons.
    [ObservableProperty]
    private bool _isBusy;

    // What the person is waiting for; shown next to the spinner while IsBusy.
    [ObservableProperty]
    private string _busyText = UiText.Loading;

    // Message shown in red on the screen; null = nothing to show.
    [ObservableProperty]
    private string? _errorMessage;

    // Runs a server call with the standard behavior: clear old error, show loading,
    // turn ApiException into a message for the user. Other exceptions are real bugs
    // and bubble up to the global error handler in App.xaml.cs.
    protected async Task RunAsync(Func<Task> action, string busyText = UiText.Loading)
    {
        ErrorMessage = null;
        BusyText = busyText;
        IsBusy = true;
        try
        {
            await action();
        }
        catch (ApiException ex)
        {
            ErrorMessage = ex.FirstMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
