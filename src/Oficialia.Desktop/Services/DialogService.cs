using System.Windows;
using Oficialia.Desktop.Core.Services;

namespace Oficialia.Desktop.Services;

// Real yes/no questions, using the standard Windows message box.
public sealed class DialogService : IDialogService
{
    // "No" is the default button: pressing Enter by accident never confirms anything.
    public bool Confirm(string message) =>
        MessageBox.Show(Application.Current.MainWindow!, message, (string)Application.Current.FindResource("App.Title"),
            MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;
}
