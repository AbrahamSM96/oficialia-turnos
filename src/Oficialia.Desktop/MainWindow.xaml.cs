using System.Windows;

namespace Oficialia.Desktop
{
    // "Code-behind" of MainWindow.xaml. With MVVM it stays almost empty: screen logic lives
    // in ViewModel classes, and the XAML connects to them through data binding.
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            // Generated from the XAML at build time: creates the controls declared there.
            InitializeComponent();
        }
    }
}
