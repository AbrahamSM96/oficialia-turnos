namespace Oficialia.Desktop.Core.ViewModels.Pages;

// Base for the pages shown inside the shell (right side of the window).
public abstract class PageViewModel : ViewModelBase
{
    public abstract string Title { get; }

    // Called every time the page is opened from the sidebar.
    public virtual Task LoadAsync() => Task.CompletedTask;

    // Asked before opening another page or closing the app. false = stay here
    // (e.g. the person does not want to lose unsaved changes).
    public virtual bool CanLeave() => true;
}
