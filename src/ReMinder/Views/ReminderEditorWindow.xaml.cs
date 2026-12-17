using System.Windows;
using System.Windows.Markup;
using ReMinder.Services;

namespace ReMinder.Views;

public partial class ReminderEditorWindow : Window
{
    public ReminderEditorWindow()
    {
        InitializeComponent();
        // Formats the DatePicker in the app language
        Language = XmlLanguage.GetLanguage(LocalizationService.Instance.Culture.IetfLanguageTag);
    }
}
