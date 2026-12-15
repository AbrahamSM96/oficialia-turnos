using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Oficialia.Desktop.Molecules;

// Code-behind of KpiCard: only declares its bindable properties ("dependency
// properties"), which is a pure view concern allowed by MVVM. No logic here.
public partial class KpiCard : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(KpiCard), new PropertyMetadata(""));

    // Must be string, not object: a binding's StringFormat (e.g. N0 -> 1,387) is only applied
    // when the target property is a string.
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(KpiCard), new PropertyMetadata(null));

    public static readonly DependencyProperty CardBackgroundProperty =
        DependencyProperty.Register(nameof(CardBackground), typeof(Brush), typeof(KpiCard), new PropertyMetadata(null));

    public KpiCard() => InitializeComponent();

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Value
    {
        get => (string?)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public Brush? CardBackground
    {
        get => (Brush?)GetValue(CardBackgroundProperty);
        set => SetValue(CardBackgroundProperty, value);
    }
}
