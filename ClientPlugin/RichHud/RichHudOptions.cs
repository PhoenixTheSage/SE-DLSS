using ClientPlugin.Dlss;
using ClientPlugin.Settings;

namespace ClientPlugin.RichHud;

/// <summary>
/// Shared get/set/save for Pulsar and Rich HUD controls.
/// </summary>
internal static class RichHudOptions
{
    public static AntiAliasingChoice GetAntiAliasing()
    {
        var choice = Config.Current.AntiAliasing;
        return AnomalyRenderer.AllowDx11Device
            ? Dx11Bridge.Call<AntiAliasingChoice>("DisplayedChoice", choice)
            : PluginAa.Displayed(choice);
    }

    public static void SetAntiAliasing(AntiAliasingChoice value)
    {
        if (AnomalyRenderer.AllowDx11Device)
            Dx11Bridge.Call("ApplyFromUi", value);
        else
            PluginAa.Apply(value);
    }

    public static DlssMode GetMode() => Config.Current.Mode;

    public static void SetMode(DlssMode value)
    {
        Config.Current.Mode = value;
        Save();
    }

    public static DlssModel GetModel() => Config.Current.Model;

    public static void SetModel(DlssModel value)
    {
        Config.Current.Model = value;
        Save();
    }

    public static float GetSharpness() => Config.Current.Sharpness;

    public static void SetSharpness(float value)
    {
        Config.Current.Sharpness = value;
        Save();
    }

    public static void ShowStatus()
    {
        Config.ShowStatus();
    }

    public static void Save()
    {
        ConfigStorage.Save(Config.Current);
    }
}
