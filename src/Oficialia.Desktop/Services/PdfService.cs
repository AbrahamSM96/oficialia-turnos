using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using Oficialia.Desktop.Core.Services;

namespace Oficialia.Desktop.Services;

// Picks PDFs with the Windows file dialog and opens them with the PC's PDF viewer.
// A viewer needs a real file, so downloads are written to a private temporary folder of
// the Windows user, emptied each time the app starts (the PDFs hold personal data).
public sealed class PdfService : IPdfService
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Oficialia", "pdf");

    public string? PickPdf()
    {
        var dialog = new OpenFileDialog { Filter = (string)Application.Current.FindResource("Pdf.Filter") };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    public async Task OpenAsync(string fileName, Func<Stream, Task> write)
    {
        Directory.CreateDirectory(Folder);
        // Unique prefix: the same PDF may still be open in the viewer. The extension is
        // always .pdf, so a wrongly named file can never be run as a program.
        var safeName = Path.GetFileNameWithoutExtension(Path.GetFileName(fileName));
        var path = Path.Combine(Folder, $"{Guid.NewGuid().ToString("N")[..8]}-{safeName}.pdf");

        try
        {
            await using var file = File.Create(path);
            await write(file);
        }
        catch
        {
            File.Delete(path); // do not leave an empty or half-downloaded PDF
            throw;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            // No program is associated with PDF files on this PC.
            throw new IOException(ex.Message, ex);
        }
    }

    // Deletes PDFs left by previous runs. A file still open in a viewer is skipped.
    public static void CleanTemporaryFiles()
    {
        if (!Directory.Exists(Folder))
        {
            return;
        }

        foreach (var path in Directory.GetFiles(Folder))
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // In use: it will be deleted next time.
            }
        }
    }
}
