using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Oficialia.Desktop.Behaviors;

// By default, turning the mouse wheel over a closed ComboBox changes its value. In a long
// form that silently alters data while the person only wants to scroll. This sends the
// wheel to the page instead. Applies to every ComboBox of the app (see App.xaml.cs).
public static class ComboBoxWheelGuard
{
    public static void Register() =>
        EventManager.RegisterClassHandler(typeof(ComboBox), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnWheel));

    private static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var box = (ComboBox)sender;
        if (box.IsDropDownOpen || box.Parent is not UIElement parent)
        {
            return;
        }

        e.Handled = true;
        parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
        {
            RoutedEvent = UIElement.MouseWheelEvent,
            Source = box,
        });
    }
}
