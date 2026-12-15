using System.Windows;
using System.Windows.Controls;

namespace Oficialia.Desktop.Behaviors;

// WPF does not let a PasswordBox bind its password (on purpose, for security). This
// "attached property" adds that ability so the ViewModel can read what was typed and
// clear the box, keeping MVVM (no code in the page's code-behind):
//   <PasswordBox b:PasswordBoxAssistant.BoundPassword="{Binding Password, Mode=TwoWay}" />
public static class PasswordBoxAssistant
{
    // The default must be null, NOT "": WPF only calls OnBoundPasswordChanged when the value
    // changes. ViewModels start with "", so null -> "" triggers the first call, which is what
    // subscribes to PasswordChanged. With a "" default the typed password was never read.
    public static readonly DependencyProperty BoundPasswordProperty =
        DependencyProperty.RegisterAttached("BoundPassword", typeof(string), typeof(PasswordBoxAssistant),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBoundPasswordChanged));

    // Guards against an endless loop: box -> property -> box -> ...
    private static readonly DependencyProperty IsUpdatingProperty =
        DependencyProperty.RegisterAttached("IsUpdating", typeof(bool), typeof(PasswordBoxAssistant));

    public static string? GetBoundPassword(DependencyObject d) => (string?)d.GetValue(BoundPasswordProperty);

    public static void SetBoundPassword(DependencyObject d, string? value) => d.SetValue(BoundPasswordProperty, value);

    // ViewModel -> box (e.g. the ViewModel cleared the password after login).
    private static void OnBoundPasswordChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not PasswordBox box)
        {
            return;
        }

        box.PasswordChanged -= OnPasswordChanged;
        if (!(bool)box.GetValue(IsUpdatingProperty))
        {
            box.Password = (string?)e.NewValue ?? "";
        }

        box.PasswordChanged += OnPasswordChanged;
    }

    // Box -> ViewModel (the user typed).
    private static void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        var box = (PasswordBox)sender;
        box.SetValue(IsUpdatingProperty, true);
        SetBoundPassword(box, box.Password);
        box.SetValue(IsUpdatingProperty, false);
    }
}
