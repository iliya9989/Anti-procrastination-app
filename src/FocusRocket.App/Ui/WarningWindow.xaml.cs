using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using FocusRocket.App.Platform;
using FocusRocket.Core;

namespace FocusRocket.App.Ui;

/// <summary>The countdown over the screen with the forbidden window. It shows all of them at once and never takes the keyboard.</summary>
public partial class WarningWindow : Window
{
    sealed record Row(string Key, string Name, string Why, string PermitText, Visibility PermitVisible, Visibility ServiceVisible);

    readonly Controller _c;
    IntPtr _handle;
    IntPtr _monitor;

    public event Action? PauseAsked;
    public bool HotkeyWorks { get; init; }

    public WarningWindow(Controller c)
    {
        InitializeComponent();
        _c = c;
        SourceInitialized += (_, _) => { _handle = new WindowInteropHelper(this).Handle; Native.MakeNoActivate(_handle); };
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Place, DispatcherPriority.Loaded);
        SizeChanged += (_, _) => Place();
    }

    public void Appear()
    {
        if (_c.Flight is not { } f) return;
        if (_c.Screen.Findings.FirstOrDefault(x => f.Violators.Any(v => v.Key == x.Violator.Key)) is { } first) _monitor = first.Windows[0].Window.Monitor;
        Windows.ItemsSource = f.Violators.Select(v => new Row(v.Key, v.Name, v.Why, $"Это для учёбы · {f.Data.PermitsLeft}",
            v.Permit is not null && f.Data.PermitsLeft > 0 ? Visibility.Visible : Visibility.Collapsed, f.Data.Trial && v.Permit is not null && v.Key.StartsWith("app:", StringComparison.Ordinal) ? Visibility.Visible : Visibility.Collapsed)).ToList();
        TitleText.Text = f.Violators.Count > 1 ? "На экране лишние окна" : "На экране лишнее окно";
        PauseButton.Visibility = f.Data.PausesLeft > 0 ? Visibility.Visible : Visibility.Collapsed;
        PauseButton.Content = $"Пауза · {f.Data.PausesLeft}";
        Refresh();
        if (!IsVisible) Show();
        Place();
    }

    void Place()
    {
        if (_handle == 0 || _monitor == 0) return;
        var work = Native.WorkArea(_monitor);
        double k = Native.ScaleOf(_monitor);
        Native.SetWindowPos(_handle, -1, work.Left + (work.Width - (int)(ActualWidth * k)) / 2, work.Top + (int)(40 * k), 0, 0, 0x1 | 0x10);
    }

    public void Refresh()
    {
        if (_c.Flight is not { } f) return;
        int left = Math.Max(0, (int)Math.Ceiling(f.Data.CountdownLeft.TotalSeconds - 1e-6));
        Count.Text = left.ToString();
        string end = f.Data.Trial ? "иначе настоящий полёт сорвался бы." : "иначе полёт сорвётся и останется 30 % очков.";
        Text.Text = $"Убери {(f.Violators.Count > 1 ? "их" : "его")} за {Texts.Count(left, "секунду", "секунды", "секунд")}, {end}";
        Hint.Text = _c.Stuck ? "Окно не сворачивается: похоже, программа запущена с правами администратора. Сверни его вручную или возьми паузу." : HotkeyWorks ? "Клавиши Ctrl + Alt + Backspace тоже вернут к учёбе." : "";
        Hint.Visibility = Hint.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void OnBack(object s, RoutedEventArgs e) => _c.BackToStudy();
    void OnPause(object s, RoutedEventArgs e) => PauseAsked?.Invoke();
    void OnPermit(object s, RoutedEventArgs e) => _c.Permit(((Row)((FrameworkElement)s).DataContext).Key);
    void OnService(object s, RoutedEventArgs e) => _c.MarkAsService(((Row)((FrameworkElement)s).DataContext).Key);
}
