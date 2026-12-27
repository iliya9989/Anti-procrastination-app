using System.Windows;

namespace FocusRocket.App.Ui;

/// <summary>Asks before a flight is broken on purpose. The safe answer is the main button.</summary>
public partial class AskWindow : Window
{
    public bool LeaveChosen { get; private set; }

    public AskWindow(string title, string text)
    {
        InitializeComponent();
        TitleText.Text = title; Text.Text = text;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
    }

    void OnStay(object s, RoutedEventArgs e) => Close();
    void OnLeave(object s, RoutedEventArgs e) { LeaveChosen = true; Close(); }
}
