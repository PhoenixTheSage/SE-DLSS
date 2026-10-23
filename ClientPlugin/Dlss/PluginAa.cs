using Sandbox.Graphics.GUI;

namespace ClientPlugin.Dlss;

/// <summary>Vulkan settings use the same game/plugin AA controller as DX11.</summary>
internal static class PluginAa
{
    public static bool DenyDlss => !VulkanStatus.CanOffer(VulkanStatus.Read());
    public static AntiAliasingChoice Displayed(AntiAliasingChoice choice) => GameAntiAliasing.DisplayedChoice(choice);
    public static void FillCombo(MyGuiControlCombobox combo) => GameAntiAliasing.FillAndBindPluginCombo(combo);
    public static void Apply(AntiAliasingChoice choice) => GameAntiAliasing.ApplyFromUi(choice);
    public static void ApplyFromPeer(string name) => GameAntiAliasing.ApplyFromPeer(name);
    public static string ChoiceName(AntiAliasingChoice choice) => GameAntiAliasing.ChoiceName(choice);
}