using System.Windows.Controls;

namespace FocusRocket.App.Ui;

/// <summary>What the introduction shows: which page it opens and what the arrow points at.</summary>
public partial class MainWindow
{
    TourStep[] TourSteps() =>
    [
        new("hello", OpenHome),
        new("lists", OpenHome, () => [NavLists]),
        new("apps", OpenOwnList, () => [AddAppPanel]),
        new("sites", OpenOwnList, () => [AddSitePanel], () => OpenSite),
        new("tree", OpenOwnList, () => [SiteArea]),
        new("stop", OpenStopList, () => [TabPanel.Children.OfType<RadioButton>().FirstOrDefault(t => t.Tag is null)]),
        new("chrome", () => NavSettings.IsChecked = true, () => [SettingsPage.ChromeLine], () => SettingsPage.ChromeButton),
        new("awards", OpenHome, () => [NavAwards, NavStats]),
        new("flight", OpenHome),
        new("start", OpenHome, () => [Dock], () => StartButton),
    ];

    void OpenHome() => NavFlight.IsChecked = true;

    void OpenOwnList()
    {
        NavLists.IsChecked = true;
        if (Current is null) OpenTab(_c.Store.Subjects().FirstOrDefault()?.Id);
    }

    void OpenStopList()
    {
        NavLists.IsChecked = true;
        if (_tab is not null) OpenTab(null);
    }

    void OpenTab(long? id) { Rename(); _tab = id; StopEditing(); LoadLists(); }
}
