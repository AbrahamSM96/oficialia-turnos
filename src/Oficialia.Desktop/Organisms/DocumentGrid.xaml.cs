using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Oficialia.Desktop.Core.ViewModels.Pages;

namespace Oficialia.Desktop.Organisms;

// View-only code: DataGrid has no bindable "sort" command, so this passes header clicks to
// the ViewModel and draws the arrow on the sorted column.
public partial class DocumentGrid : UserControl
{
    public DocumentGrid() => InitializeComponent();

    private void OnSorting(object sender, DataGridSortingEventArgs e)
    {
        // Handled = stop WPF from sorting only the 50 rows on screen; the server sorts all.
        e.Handled = true;
        (DataContext as DocumentsPageViewModel)?.SortCommand.Execute(e.Column.SortMemberPath);
    }

    // Double click or Enter on a row opens that document. Clicks on the header or the
    // scroll bar are not inside a row, so they are ignored.
    private void OnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left
            && ItemsControl.ContainerFromElement(Table, (DependencyObject)e.OriginalSource) is DataGridRow row)
        {
            Open(row.Item);
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Table.SelectedItem is not null && Keyboard.FocusedElement is DataGridCell)
        {
            e.Handled = true;
            Open(Table.SelectedItem);
        }
    }

    private void Open(object row) => (DataContext as DocumentsPageViewModel)?.OpenDocumentCommand.Execute(row as DocumentRow);

    // Runs each time new rows arrive. WPF clears every column's arrow at that moment, so it
    // has to be drawn again.
    private void OnRowsUpdated(object? sender, DataTransferEventArgs e)
    {
        if (DataContext is not DocumentsPageViewModel page)
        {
            return;
        }

        foreach (var column in Table.Columns)
        {
            column.SortDirection = column.SortMemberPath != page.SortBy ? null
                : page.SortDescending ? ListSortDirection.Descending : ListSortDirection.Ascending;
        }
    }
}
