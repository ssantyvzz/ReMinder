using System.Windows.Data;
using System.Windows.Markup;
using ReMinder.Services;

namespace ReMinder.Views;

/// <summary>XAML usage: {views:Loc Key}. Updates when the language changes.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class LocExtension(string key) : MarkupExtension
{
    [ConstructorArgument("key")]
    public string Key { get; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = LocalizationService.Instance, Mode = BindingMode.OneWay }
            .ProvideValue(serviceProvider);
}
