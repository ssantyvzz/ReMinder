using System.Windows;

namespace ReMinder.Views;

public partial class ReminderEditorWindow : Window
{
    public ReminderEditorWindow() => InitializeComponent();

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        DarkTitleBar.Apply(this);
    }
}
