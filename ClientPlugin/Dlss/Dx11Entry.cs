using System;
using System.IO;
using System.Reflection;
using ClientPlugin.Patches;
using HarmonyLib;
using Sandbox.Graphics.GUI;
using VRage.Utils;

namespace ClientPlugin.Dlss;

/// <summary>DX11 NGX evaluate. Loaded only beside the main plugin on Windows.</summary>
public static class Dx11Entry
{
    static Harmony harmony;
    static Harmony deviceHarmony;
    static bool routed;
    static bool failed;

    public static void OnUpdate()
    {
        if (failed)
            return;
        try
        {
            if (routed)
            {
                GameAntiAliasing.AlignWithPeer();
                DlssRuntime.NotifyPluginsReady();
                return;
            }
            routed = true;
            NgxHost.AddSearchPath(Path.GetDirectoryName(typeof(Dx11Entry).Assembly.Location));
            GpuSupport.TryProbe();
            GameAntiAliasing.CoerceUnsupported();
            if (GpuSupport.Probed && !GpuSupport.IsNvidia)
            {
                MyLog.Default.WriteLine("DLSS plugin initialized without Harmony patches. GPU: " + GpuSupport.StatusLine);
                return;
            }
            harmony = new Harmony(Plugin.Name);
            harmony.PatchAll(typeof(Dx11Entry).Assembly);
            deviceHarmony = new Harmony(DeviceDisposePatch.HarmonyId);
            DeviceDisposePatch.Apply(deviceHarmony);
            AnomalyHook.Probe();
            AnomalyHook.ClaimUpscale();
            MyLog.Default.WriteLine("DLSS plugin initialized. GPU: " + GpuSupport.StatusLine);
            GameAntiAliasing.AlignWithPeer();
            DlssRuntime.NotifyPluginsReady();
        }
        catch (Exception e)
        {
            failed = true;
            var root = e.GetBaseException();
            MyLog.Default.Error("DLSS DX11 update failed; device path disabled this session: " +
                                root.GetType().Name + ": " + root.Message);
        }
    }

    public static void OnDispose()
    {
        GameAntiAliasing.Reset();
        BillboardOutputPass.Reset();
        DlssRuntime.Shutdown();
        GpuSupport.Reset();
    }

    public static void PrepareConfig()
    {
        GpuSupport.TryProbe();
        GameAntiAliasing.AlignConfigWithGame();
        GameAntiAliasing.AlignWithPeer();
    }

    public static void AddSearchPath(string path) => NgxHost.AddSearchPath(path);

    public static void PrepareStatus() => GpuSupport.TryProbe();

    public static string StatusText() => DlssStatus.CurrentText;

    public static bool CanOffer() => GpuSupport.CanOfferDlss;

    public static bool DenyDlss() => GpuSupport.Probed && !GpuSupport.CanOfferDlss;

    public static void NotifyConfigChanged() => DlssRuntime.NotifyConfigChanged();

    public static void ApplyFromConfig() => GameAntiAliasing.ApplyFromConfig();

    public static AntiAliasingChoice DisplayedChoice(AntiAliasingChoice choice) => GameAntiAliasing.DisplayedChoice(choice);

    public static string ChoiceName(AntiAliasingChoice choice) => GameAntiAliasing.ChoiceName(choice);

    public static void ApplyFromPeer(string choice) => GameAntiAliasing.ApplyFromPeer(choice);

    public static void ApplyFromUi(AntiAliasingChoice choice) => GameAntiAliasing.ApplyFromUi(choice);

    public static void FillCombo(object combo) => GameAntiAliasing.FillAndBindPluginCombo(combo as MyGuiControlCombobox);
}
