using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using FocusRocket.Core;
using Translation = FocusRocket.Core.Language; // a control has its own property Language

namespace FocusRocket.App.Ui;

/// <summary>All languages of the program with their flags. A list that drops down has room for as many as there will be. A choice works at once.</summary>
public sealed class LanguageBox : ComboBox
{
    bool _following;
    public event Action<string>? Chosen;

    public LanguageBox()
    {
        SetResourceReference(StyleProperty, typeof(ComboBox)); // the look of the other lists
        SetResourceReference(ItemTemplateProperty, "Tongue");
        AutomationProperties.SetAutomationId(this, "Languages");
        ItemsSource = Translation.All;
        Follow();
    }

    /// <summary>Shows the language in use: it may have been changed in another place.</summary>
    public void Follow()
    {
        _following = true;
        SelectedItem = Translation.All.First(l => l.Code == Loc.Now.Code);
        AutomationProperties.SetName(this, Loc.T("set.language"));
        _following = false;
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        base.OnSelectionChanged(e);
        if (!_following && SelectedItem is Translation l) Chosen?.Invoke(l.Code);
    }

    /// <summary>A closed list lets the wheel go to the page: otherwise scrolling would change the language.</summary>
    protected override void OnMouseWheel(MouseWheelEventArgs e) { if (IsDropDownOpen) base.OnMouseWheel(e); }
}
