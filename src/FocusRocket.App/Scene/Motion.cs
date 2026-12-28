using System.Windows;

namespace FocusRocket.App.Scene;

/// <summary>Whether things move. It can be switched off here, and in Windows for all programs at once.</summary>
static class Motion
{
    public static bool Allowed { get; set; } = true;
    public static bool On => Allowed && SystemParameters.ClientAreaAnimation;
}
