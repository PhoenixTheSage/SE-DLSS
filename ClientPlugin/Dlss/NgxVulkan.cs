using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ClientPlugin.Dlss;

/// <summary>
/// Tells the Vulkan renderer where the NGX feature library lives.
/// The renderer binds driver <c>NVSDK_NGX_VULKAN_*</c> exports itself.
/// </summary>
internal static class NgxVulkan
{
    const string FeatureFile = "nvngx_dlss.dll";

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int ConfigureFn(uint enabled, uint mode, uint preset, IntPtr directory);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int StatusFn(IntPtr text, uint capacity);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate int SharpnessFn(float sharpness);

    static ConfigureFn _configure;
    static SharpnessFn _sharpness;
    static StatusFn _status;
    static StatusFn _debug;
    static bool _missing;
    static string _lastStatus = "";

    internal static string ShortStatus => _lastStatus ?? "";

    /// <summary>True when the renderer takes the sharpness setting (older renderers lack the export).</summary>
    internal static bool SharpnessApplied => _sharpness != null;

    internal static void Publish(bool enabled, DlssMode mode, DlssModel model, float sharpness, IReadOnlyList<string> directories)
    {
        if (!TryResolve())
            return;
        _sharpness?.Invoke(Math.Max(0f, Math.Min(1f, sharpness)));
        var directory = enabled ? FindFeatureDirectory(directories) : null;
        var preset = Preset(model);
        var native = directory == null ? IntPtr.Zero : Marshal.StringToHGlobalAnsi(directory);
        try
        {
            _configure(enabled && directory != null ? 1u : 0u, (uint)mode, preset, native);
        }
        finally
        {
            if (native != IntPtr.Zero)
                Marshal.FreeHGlobal(native);
        }

        var status = ReadStatus();
        if (status == _lastStatus)
            return;
        _lastStatus = status;
        try { VRage.Utils.MyLog.Default.WriteLine("DLSS: " + status); }
        catch { }
        DebugLog.Write("NGX vulkan " + status);
    }

    static bool TryResolve()
    {
        if (_configure != null)
            return true;
        if (_missing)
            return false;
        var module = Module();
        if (module == IntPtr.Zero)
            return false;
        var configure = GetExport(module, "sevk_ngx_configure");
        var status = GetExport(module, "sevk_ngx_status");
        if (configure == IntPtr.Zero || status == IntPtr.Zero)
        {
            _missing = true;
            return false;
        }
        _configure = Marshal.GetDelegateForFunctionPointer<ConfigureFn>(configure);
        _status = Marshal.GetDelegateForFunctionPointer<StatusFn>(status);
        var sharpness = GetExport(module, "sevk_ngx_set_sharpness");
        if (sharpness != IntPtr.Zero)
            _sharpness = Marshal.GetDelegateForFunctionPointer<SharpnessFn>(sharpness);
        var debug = GetExport(module, "sevk_ngx_debug");
        if (debug != IntPtr.Zero)
            _debug = Marshal.GetDelegateForFunctionPointer<StatusFn>(debug);
        return true;
    }

    static IntPtr Module()
    {
        try
        {
            var module = GetModuleHandle("se_vulkan_native.dll");
            if (module != IntPtr.Zero)
                return module;
        }
        catch
        {
            // kernel32 is absent on Linux. The loaded renderer exports the symbol.
        }

#if NET
        if (!OperatingSystem.IsWindows() && Dlsym(IntPtr.Zero, "sevk_ngx_configure") != IntPtr.Zero)
            return new IntPtr(1);
#endif
        return IntPtr.Zero;
    }

    static IntPtr GetExport(IntPtr module, string name)
    {
        if (module == new IntPtr(1))
            return Dlsym(IntPtr.Zero, name);
        var exported = GetProcAddress(module, name);
        return exported != IntPtr.Zero ? exported : Dlsym(IntPtr.Zero, name);
    }

    /// <summary>
    /// Name of the feature library this platform's driver NGX loads: the Windows
    /// redist DLL, or the SDK's Linux_x86_64 shared object for native Linux NGX.
    /// </summary>
    internal static string FeatureFileName => AnomalyRenderer.RunsOnWindows ? FeatureFile : LinuxFeaturePattern;

    const string LinuxFeaturePattern = "libnvidia-ngx-dlss.so*";

    internal static string FindFeatureDirectory(IReadOnlyList<string> directories)
    {
        var file = FindFeatureFile(directories);
        return file == null ? null : Path.GetDirectoryName(file);
    }

    /// <summary>Full path of the feature library, or null when no search path holds it.</summary>
    internal static string FindFeatureFile(IReadOnlyList<string> directories)
    {
        if (directories != null)
        {
            foreach (var directory in directories)
            {
                var file = FeatureIn(directory);
                if (file != null)
                    return file;
            }
        }

        return FeatureIn(Path.GetDirectoryName(typeof(NgxVulkan).Assembly.Location));
    }

    // Linux driver NGX cannot load the Windows PE redist, so nvngx_dlss.dll alone
    // does not count there; the renderer dlopens libnvidia-ngx-dlss.so.<version>.
    static string FeatureIn(string directory)
    {
        if (string.IsNullOrEmpty(directory))
            return null;
        try
        {
            if (AnomalyRenderer.RunsOnWindows)
            {
                var dll = Path.Combine(directory, FeatureFile);
                return File.Exists(dll) ? dll : null;
            }

            foreach (var so in Directory.EnumerateFiles(directory, LinuxFeaturePattern))
                return so;
        }
        catch
        {
            return null;
        }

        return null;
    }

    static uint Preset(DlssModel model)
    {
        switch (model)
        {
            case DlssModel.TransformerJ: return 10;
            case DlssModel.TransformerL: return 12;
            case DlssModel.TransformerM: return 13;
            case DlssModel.CnnF: return 6;
            default: return 11;
        }
    }

    internal static string ReadDebug()
    {
        if (!TryResolve() || _debug == null)
            return null;
        return ReadText(_debug, 2048);
    }

    static string ReadStatus()
    {
        if (_status == null)
            return "";
        return ReadText(_status, 192);
    }

    static string ReadText(StatusFn fn, int bytes)
    {
        var buffer = Marshal.AllocHGlobal(bytes);
        try
        {
            for (var i = 0; i < bytes; i++)
                Marshal.WriteByte(buffer, i, 0);
            if (fn(buffer, (uint)bytes) != 0)
                return "";
            var copy = new byte[bytes];
            Marshal.Copy(buffer, copy, 0, bytes);
            var end = Array.IndexOf(copy, (byte)0);
            if (end < 0)
                end = copy.Length;
            return Encoding.UTF8.GetString(copy, 0, end);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr GetModuleHandle(string name);

    [DllImport("kernel32", CharSet = CharSet.Ansi, SetLastError = true)]
    static extern IntPtr GetProcAddress(IntPtr module, string name);

    [DllImport("libdl.so.2")]
    static extern IntPtr dlsym(IntPtr handle, string symbol);

    static IntPtr Dlsym(IntPtr handle, string symbol)
    {
        try { return dlsym(handle, symbol); }
        catch { return IntPtr.Zero; }
    }
}
