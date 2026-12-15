using System.Printing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Oficialia.Desktop.Core.Services;
using Oficialia.Desktop.Organisms;

namespace Oficialia.Desktop.Pages;

// View-only code: sending the sheet to a printer. Both buttons do the same thing; the only
// difference is which printer is used.
public partial class VolanteWindow : Window
{
    // Printer included in Windows 10/11 that asks for a file name and writes a PDF.
    private const string PdfPrinter = "Microsoft Print to PDF";

    public VolanteWindow() => InitializeComponent();

    private void OnPrint(object sender, RoutedEventArgs e)
    {
        var dialog = new PrintDialog();
        if (dialog.ShowDialog() == true)
        {
            Print(dialog);
        }
    }

    private void OnSavePdf(object sender, RoutedEventArgs e)
    {
        try
        {
            using var server = new LocalPrintServer();
            Print(new PrintDialog { PrintQueue = server.GetPrintQueue(PdfPrinter) });
        }
        catch (PrintQueueException)
        {
            ShowError("Volante.NoPdfPrinter");
        }
    }

    private void Print(PrintDialog dialog)
    {
        var volante = (Volante)DataContext;
        dialog.PrintTicket.PageMediaSize = new PageMediaSize(PageMediaSizeName.NorthAmericaLetter);
        dialog.PrintTicket.PageOrientation = PageOrientation.Portrait;

        // A separate sheet: the one on screen belongs to the window and may be scrolled.
        var sheet = new VolanteSheet { DataContext = volante };
        var size = new Size(sheet.Width, sheet.Height);
        sheet.Measure(size);
        sheet.Arrange(new Rect(size));
        sheet.UpdateLayout();

        try
        {
            dialog.PrintVisual(sheet, $"Volante {volante.Folio}");
        }
        catch (PrintingCanceledException)
        {
            // The person closed the "save as" dialog.
        }
        catch (Exception ex) when (ex is PrintSystemException or COMException)
        {
            ShowError("Volante.PrintError");
        }
    }

    private void ShowError(string key) =>
        MessageBox.Show(this, (string)FindResource(key), Title, MessageBoxButton.OK, MessageBoxImage.Warning);
}
