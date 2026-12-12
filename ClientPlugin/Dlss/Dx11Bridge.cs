using System;
using System.IO;
using System.Reflection;

namespace ClientPlugin.Dlss;

/// <summary>
/// Reaches the DX11 entry only when the DX11 device is the renderer. The entry and
/// everything that touches SharpDX or VRage.Render11 share this assembly; Vulkan never runs them.
/// </summary>
static class Dx11Bridge
{
    static Type entry;
    static bool failed;
    static string lastError;
    static readonly object Gate = new();

    public static string StatusText => Call<string>("StatusText") ??
        "DLSS DX11 is unavailable.\n" + (lastError ?? "Waiting for the DX11 renderer.") +
        "\nRenderer: " + AnomalyRenderer.ActiveName;

    public static void Ensure()
    {
        lock (Gate)
            EnsureLocked();
    }

    static void EnsureLocked()
    {
        if (entry != null || failed || !AnomalyRenderer.AllowDx11Device)
            return;
        try
        {
            // The DX11 entry shares this assembly. It is reached only by reflection
            // after AllowDx11Device, so Vulkan never JITs SharpDX or VRage.Render11 code.
            entry = typeof(Dx11Bridge).Assembly.GetType("ClientPlugin.Dlss.Dx11Entry", true);
            lastError = null;
        }
        catch (Exception e)
        {
            lastError = "DX11 entry failed: " + e.GetBaseException();
            failed = true;
            VRage.Utils.MyLog.Default.WriteLine("DLSS: " + lastError);
        }
    }

    public static bool Ready
    {
        get
        {
            Ensure();
            return AnomalyRenderer.AllowDx11Device && entry != null && !failed;
        }
    }

    public static void Call(string name, params object[] args)
    {
        Invoke(name, args);
    }

    public static T Call<T>(string name, params object[] args)
    {
        object value = Invoke(name, args);
        return value is T typed ? typed : default;
    }

    static object Invoke(string name, object[] args)
    {
        if (failed || !AnomalyRenderer.AllowDx11Device)
            return null;
        Ensure();
        try
        {
            if (entry == null)
                return null;
            var method = entry.GetMethod(name) ?? throw new MissingMethodException(entry.FullName, name);
            return method.Invoke(null, args == null || args.Length == 0 ? null : args);
        }
        catch (Exception e)
        {
            failed = true;
            var root = e.GetBaseException();
            lastError = "DX11 " + name + " failed: " + root;
            VRage.Utils.MyLog.Default.WriteLine("DLSS: DX11 " + name +
                                            " failed; satellite disabled this session: " +
                                            root.GetType().Name + ": " + root.Message);
            return null;
        }
    }
}
