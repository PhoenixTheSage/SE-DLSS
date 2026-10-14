using ClientPlugin.RichHud;
using ClientPlugin.Settings;
using Sandbox.Graphics.GUI;

namespace ClientPlugin.Dlss;

/// <summary>
/// Anti-aliasing combo for the Vulkan route. The DX11 satellite owns the same
/// list when the D3D11 device is live.
/// </summary>
internal static class PluginAa
{
    static MyGuiControlCombobox _combo;
    static bool _suppress;

    public static bool DenyDlss => !VulkanStatus.CanOffer(VulkanStatus.Read());

    public static AntiAliasingChoice Displayed(AntiAliasingChoice choice)
    {
        if (choice == AntiAliasingChoice.DLSS && DenyDlss)
            return AntiAliasingChoice.Off;
        if (choice == AntiAliasingChoice.FRS && PeerAntiAliasing.Present && !PeerAntiAliasing.CanOffer)
            return AntiAliasingChoice.Off;
        return choice;
    }

    public static void FillCombo(MyGuiControlCombobox combo)
    {
        if (combo == null)
            return;
        Add(combo, (long)AntiAliasingChoice.Off, "Off");
        Add(combo, (long)AntiAliasingChoice.FXAA, "FXAA");
        if (!DenyDlss)
            Add(combo, (long)AntiAliasingChoice.DLSS, "DLSS");
        if (PeerAntiAliasing.Present && PeerAntiAliasing.CanOffer)
            Add(combo, (long)AntiAliasingChoice.FRS, "FRS");

        _combo = combo;
        Select(combo, (long)Displayed(Config.Current.AntiAliasing));
        combo.ItemSelected += OnSelected;
    }

    public static void Apply(AntiAliasingChoice choice) => Set(choice, syncPeer: true);

    public static void ApplyFromPeer(string name) => Set(FromName(name), syncPeer: false);

    public static string ChoiceName(AntiAliasingChoice choice)
    {
        switch (choice)
        {
            case AntiAliasingChoice.FXAA: return AntiAliasingHandshake.ChoiceFxaa;
            case AntiAliasingChoice.DLSS: return AntiAliasingHandshake.ChoiceDlss;
            case AntiAliasingChoice.FRS: return AntiAliasingHandshake.ChoiceFrs;
            default: return AntiAliasingHandshake.ChoiceOff;
        }
    }

    static void OnSelected()
    {
        if (_suppress || _combo == null)
            return;
        Set(FromKey(_combo.GetSelectedKey()), syncPeer: true);
    }

    static void Set(AntiAliasingChoice choice, bool syncPeer)
    {
        choice = Displayed(choice);
        if (Config.Current.AntiAliasing != choice)
            Config.Current.AntiAliasing = choice;
        Select(_combo, (long)choice);
        AnomalyTerminalHook.TryRefresh();
        ConfigStorage.Save(Config.Current);
        if (syncPeer && PeerAntiAliasing.Present)
            PeerAntiAliasing.ApplyChoice(ChoiceName(choice));
    }

    static void Add(MyGuiControlCombobox combo, long key, string name)
    {
        if (combo.TryGetItemByKey(key) == null)
            combo.AddItem(key, name);
    }

    static void Select(MyGuiControlCombobox combo, long key)
    {
        if (combo == null || combo.TryGetItemByKey(key) == null || combo.GetSelectedKey() == key)
            return;
        _suppress = true;
        try
        {
            combo.SelectItemByKey(key, false);
        }
        finally
        {
            _suppress = false;
        }
    }

    static AntiAliasingChoice FromKey(long key)
    {
        if (key == (long)AntiAliasingChoice.DLSS)
            return AntiAliasingChoice.DLSS;
        if (key == (long)AntiAliasingChoice.FRS)
            return AntiAliasingChoice.FRS;
        if (key == (long)AntiAliasingChoice.FXAA)
            return AntiAliasingChoice.FXAA;
        return AntiAliasingChoice.Off;
    }

    static AntiAliasingChoice FromName(string name)
    {
        if (name == AntiAliasingHandshake.ChoiceDlss)
            return AntiAliasingChoice.DLSS;
        if (name == AntiAliasingHandshake.ChoiceFrs)
            return AntiAliasingChoice.FRS;
        if (name == AntiAliasingHandshake.ChoiceFxaa)
            return AntiAliasingChoice.FXAA;
        return AntiAliasingChoice.Off;
    }
}
