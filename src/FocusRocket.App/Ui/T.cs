using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using FocusRocket.Core;

namespace FocusRocket.App.Ui;

/// <summary>A text from the language files in XAML: {ui:T home.start}. It changes at once when another language is chosen.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class T(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider services) => new Binding($"[{key}]") { Source = Source.Texts, Mode = BindingMode.OneWay }.ProvideValue(services);

    sealed class Source : INotifyPropertyChanged
    {
        public static readonly Source Texts = new();
        Source() => Loc.Changed += () => PropertyChanged?.Invoke(this, new(Binding.IndexerName));
        public string this[string key] => Loc.T(key);
        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
