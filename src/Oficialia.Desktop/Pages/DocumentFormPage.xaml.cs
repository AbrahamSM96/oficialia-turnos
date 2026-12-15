using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Oficialia.Desktop.Core.ViewModels.Forms;

namespace Oficialia.Desktop.Pages;

// View-only code: the Ctrl+S shortcut and the scroll position.
public partial class DocumentFormPage : UserControl
{
    public DocumentFormPage() => InitializeComponent();

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            // A typed date only reaches the ViewModel when its box loses the focus.
            SaveButton.Focus();
            (DataContext as DocumentFormViewModel)?.SaveCommand.Execute(null);
        }
    }

    // WPF reuses this page when "Nuevo oficio" opens another form: start at the top again.
    private void OnDocumentChanged(object sender, DependencyPropertyChangedEventArgs e) => Scroller.ScrollToTop();
}
