using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ReMinder.Views;

/// <summary>Large numeric field (00–Maximum) with arrows, keyboard, wheel and wrap-around. View behaviour only.</summary>
public partial class Spinner : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(int), typeof(Spinner),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((Spinner)d).ShowValue(),
            (d, v) => Math.Clamp((int)v, 0, ((Spinner)d).Maximum)));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(int), typeof(Spinner), new PropertyMetadata(59));

    public static readonly DependencyProperty LargeStepProperty =
        DependencyProperty.Register(nameof(LargeStep), typeof(int), typeof(Spinner), new PropertyMetadata(1));

    private bool _typing;

    public Spinner()
    {
        InitializeComponent();
        ShowValue();
    }

    public int Value { get => (int)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public int Maximum { get => (int)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public int LargeStep { get => (int)GetValue(LargeStepProperty); set => SetValue(LargeStepProperty, value); }

    private void ShowValue()
    {
        if (!_typing) Box.Text = Value.ToString("00", CultureInfo.InvariantCulture);
    }

    // Wraps around, so 59 + 1 = 00
    private void Step(int delta)
    {
        var size = Maximum + 1;
        Value = (Value + delta % size + size) % size;
    }

    private void Up_Click(object sender, RoutedEventArgs e) => Step(1);
    private void Down_Click(object sender, RoutedEventArgs e) => Step(-1);

    private void Box_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var delta = e.Key switch
        {
            Key.Up => 1,
            Key.Down => -1,
            Key.PageUp => LargeStep,
            Key.PageDown => -LargeStep,
            _ => 0
        };
        if (delta == 0) return;
        Step(delta);
        e.Handled = true;
    }

    // Only while focused, so the wheel still scrolls the form otherwise
    private void Box_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!Box.IsKeyboardFocused) return;
        Step(e.Delta > 0 ? 1 : -1);
        e.Handled = true;
    }

    private void Box_PreviewTextInput(object sender, TextCompositionEventArgs e) =>
        e.Handled = !e.Text.All(char.IsAsciiDigit);

    private void Box_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!Box.IsKeyboardFocused || !int.TryParse(Box.Text, out var number) || number > Maximum) return;
        _typing = true; // keeps the caret in place while typing
        Value = number;
        _typing = false;
    }

    private void Box_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) =>
        Dispatcher.BeginInvoke(Box.SelectAll);

    private void Box_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => ShowValue();
}
