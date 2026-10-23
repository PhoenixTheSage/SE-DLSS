namespace ClientPlugin.Dlss;

/// <summary>
/// Well-known AA handshake. FRS resolves this type by name:
/// <c>ClientPlugin.Dlss.AntiAliasingHandshake</c>. No compile-time reference.
/// Choice names: Off, FXAA, DLSS, FRS. Graphics combo key 100 is DLSS; FRS uses 101.
/// </summary>
public static class AntiAliasingHandshake
{
    public const string ChoiceOff = "Off";
    public const string ChoiceFxaa = "FXAA";
    public const string ChoiceDlss = "DLSS";
    public const string ChoiceFrs = "FRS";
    public const long GraphicsComboKey = 100;

    public static bool CanOffer() =>
        AnomalyRenderer.AllowDx11Device
            ? Dx11Bridge.Call<bool>("CanOffer")
            : AnomalyRenderer.AllowGuestWork && !PluginAa.DenyDlss;

    public static string GetChoice()
    {
        var config = Config.Current;
        var choice = config == null ? AntiAliasingChoice.Off : config.AntiAliasing;
        if (!AnomalyRenderer.AllowDx11Device)
            return PluginAa.ChoiceName(PluginAa.Displayed(choice));
        var displayed = Dx11Bridge.Call<AntiAliasingChoice>("DisplayedChoice", choice);
        return Dx11Bridge.Call<string>("ChoiceName", displayed) ?? PluginAa.ChoiceName(choice);
    }

    public static void ApplyChoice(string choice)
    {
        if (AnomalyRenderer.AllowDx11Device)
        {
            Dx11Bridge.Call("ApplyFromPeer", choice);
            return;
        }
        PluginAa.ApplyFromPeer(choice);
    }
}
