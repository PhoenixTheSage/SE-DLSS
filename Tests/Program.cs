using System;
using System.Reflection;
using System.IO;
using ClientPlugin.Dlss;
using ClientPlugin.RichHud;

public static class Program
{
    public static object Active { get; set; }
    public static void Main()
    {
        // Inject a reflection boundary, exercising the production consumer without a GPU.
        Set("_activeProperty", typeof(Program).GetProperty("Active"));
        Set("_anomalyConfigCurrent", typeof(ProbeConfig).GetField("Current"));
        Set("_velocityProbe", typeof(ProbeConfig).GetProperty("VelocityProbe"));
        Set("_velocitySource", typeof(ProbeConfig).GetProperty("VelocitySource"));
        var buffer = new Buffer(); Active = buffer;
        Assert(Read(out var ptr) && ptr == new IntPtr(123), "canonical accepted");
        foreach (var flags in new[] { 0, 1, 3, 7, 11, 13, 14, 31 })
        {
            buffer.Convention = flags;
            Assert(!Read(out ptr) && ptr == IntPtr.Zero, "reject convention " + flags);
        }
        buffer.Convention = 15;
        for (int probe = 1; probe <= 4; probe++)
        {
            ProbeConfig.Current.VelocityProbe = probe;
            Assert(!Read(out ptr) && ptr == IntPtr.Zero, "reject probe " + probe);
        }
        ProbeConfig.Current.VelocityProbe = 0;
        Set("_velocityProbe", null);
        Assert(!Read(out ptr), "unknown probe rejected");
        Set("_velocityProbe", typeof(ProbeConfig).GetProperty("VelocityProbe"));
        buffer.Width = 960;
        Assert(!Read(out ptr), "old dimensions rejected on resize");
        buffer.Width = 1280; buffer.NativeResource = new IntPtr(456);
        Assert(Read(out ptr) && ptr == new IntPtr(456), "fresh resource read after resize");
        buffer.HistoryValid = false;
        Assert(AnomalyHook.TryGetLive(1280, 720, out ptr, out var history) && !history, "invalid history propagated");
        buffer.IsAvailable = false; Assert(!Read(out ptr), "unavailable rejected");
        buffer.IsAvailable = true; buffer.NativeResource = IntPtr.Zero; Assert(!Read(out ptr), "null rejected");
        Assert(VelocityAcceptance.ResetReason(false,false,true,false,false,false) == "none", "steady history");
        Assert(VelocityAcceptance.ResetReason(false,false,true,false,false,true) == "camera-cut", "cut resets");
        Assert(VelocityAcceptance.ResetReason(true,false,false,false,false,false).Contains("invalid-history"), "resize resets");
        Assert(VelocityAcceptance.ResetReason(false,false,true,false,true,false) == "source-change", "source switch resets");
        TestNgxSupportClassifier();
        TestDiscovery();
        Console.WriteLine("All consumer contract and reset tests passed. GPU/visual acceptance remains manual.");
    }
    static void TestNgxSupportClassifier()
    {
        const int failDenied = unchecked((int)0xBAD00001);
        var missing = NgxSupportVerdict.MissingDll();
        Assert(!missing.SupportKnown && missing.Recoverable && !missing.IsSupported, "missing dll recoverable");
        var getFailed = NgxSupport.ClassifyCaps(false, 0, false, 0, false, 0, false, 0, false, 0);
        Assert(getFailed.Kind == NgxSupportKind.CapabilityReadFailed && getFailed.Recoverable && !getFailed.SupportKnown,
            "available get failed is pending");
        var driver = NgxSupport.ClassifyCaps(false, 0, true, 1, true, 572, true, 16, false, 0);
        Assert(driver.Kind == NgxSupportKind.NeedsUpdatedDriver && driver.SupportKnown && !driver.Recoverable,
            "needs driver wins over failed available get");
        Assert(driver.Message.Contains("572.16"), "min driver version in message");
        var denied = NgxSupport.ClassifyCaps(true, 0, true, 0, false, 0, false, 0, true, failDenied);
        Assert(denied.Kind == NgxSupportKind.FeatureDenied && denied.SupportKnown && !denied.Recoverable,
            "feature init denied is hard");
        var unavailable = NgxSupport.ClassifyCaps(true, 0, true, 0, false, 0, false, 0, true, 1);
        Assert(unavailable.Kind == NgxSupportKind.SuperSamplingUnavailable && unavailable.SupportKnown && !unavailable.Recoverable,
            "available 0 with dll present is hard");
        var ok = NgxSupport.ClassifyCaps(true, 1, true, 0, false, 0, false, 0, false, 0);
        Assert(ok.Kind == NgxSupportKind.Available && ok.IsSupported && ok.SupportKnown && !ok.Recoverable,
            "available 1 is supported");
        Assert(NgxSupport.IsNgxFail(failDenied) && !NgxSupport.IsNgxFail(1), "ngx fail helper");
    }

    static bool Read(out IntPtr p) => AnomalyHook.TryGetLive(1280,720,out p,out _);
    static void Set(string name, object value) => typeof(AnomalyHook).GetField(name, BindingFlags.NonPublic|BindingFlags.Static).SetValue(null,value);
    static void Assert(bool ok,string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS " + name); }

    static void TestDiscovery()
    {
        AnomalyHook.Reset(); PeerAntiAliasing.Reset(); AnomalyTerminalHook.Reset();
        AnomalyHook.Probe();
        Assert(!AnomalyHook.RegistryFound && !PeerAntiAliasing.Present && !AnomalyTerminalHook.TryInstall(), "optional plugins absent");
        // Warm lazy runtime dependencies before checking steady-state allocation.
        for (int i=0;i<100;i++) AnomalyHook.SyncUpscaleClaim();
        long before=GC.GetAllocatedBytesForCurrentThread();
        for (int i=0;i<1000;i++) AnomalyHook.SyncUpscaleClaim();
        Assert(GC.GetAllocatedBytesForCurrentThread()-before==0, "absent Anomaly repeated claim checks allocate zero");
        var fixture=Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory,"DiscoveryFixture.dll"));
        Assert(AnomalyHook.TryGetLive(1280,720,out var p,out _) && p.ToInt64()==789, "late-loaded Anomaly attaches after negative cache");
        Assert(AnomalyHook.HasDisplayTenant, "late-loaded Display tenant discovered");
        Assert(PeerAntiAliasing.Present && PeerAntiAliasing.CanOffer && PeerAntiAliasing.GetChoice()=="Off", "late-loaded FRS attaches after negative cache");
        var terminal=fixture.GetType("ClientPlugin.RichHud.TerminalConfigRegistry");
        Assert(!AnomalyTerminalHook.TryInstall(), "terminal registry can be loaded before world ready");
        int requests=(int)terminal.GetField("RequestCount").GetValue(null);
        terminal.GetField("Ready").SetValue(null,true);
        Assert(AnomalyTerminalHook.TryInstall() && (int)terminal.GetField("RequestCount").GetValue(null)==requests+1,
            "terminal page retries cached registry when world becomes ready");
        var page=terminal.GetField("LastPage").GetValue(null);
        Assert((int)page.GetType().GetField("Controls").GetValue(page)==5, "late settings page populated once; diagnostics use their own Status page");
        var registry=fixture.GetType("ClientPlugin.Velocity.VelocityRegistry");
        registry.GetField("ThrowOnRead").SetValue(null,true);
        Assert(!AnomalyHook.TryGetLive(1280,720,out _,out _), "transient producer exception fails closed");
        registry.GetField("ThrowOnRead").SetValue(null,false);
        Assert(AnomalyHook.TryGetLive(1280,720,out p,out _) && p.ToInt64()==789, "producer binding recovers without another assembly load");
        AnomalyHook.Reset(); PeerAntiAliasing.Reset(); AnomalyTerminalHook.Reset();
        Assert(AnomalyHook.TryGetLive(1280,720,out _,out _) && PeerAntiAliasing.Present && AnomalyTerminalHook.TryInstall(),
            "explicit reset rediscovers existing optional plugins");
    }
}
public class Buffer
{
    public bool IsAvailable { get; set; } = true;
    public IntPtr NativeResource { get; set; } = new IntPtr(123);
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public int Convention { get; set; } = 15;
    public bool HistoryValid { get; set; } = true;
}
public class ProbeConfig
{
    public static ProbeConfig Current = new();
    public int VelocityProbe { get; set; }
    public string VelocitySource => "GBuffer";
}
namespace ClientPlugin.Dlss
{
    public static class DebugLog { public static void Write(string s) {} public static void FailureOnce(string site, Exception error) {} }
    public static class DlssRuntime
    {
        public static string LastBindingEvidence;
        public static int InternalWidth = 1280, InternalHeight = 720;
        public static bool IsLive;
    }
}
namespace VRage.Utils
{
    public class MyLog { public static MyLog Default=new(); public void WriteLine(string s) {} public void Warning(string s) {} public void Error(string s) {} }
}
namespace VRage.Render11.Resources
{
    public interface ISrvBindable { }
}
namespace ClientPlugin.RichHud
{
    public static class RichHudOptions
    {
        public static AntiAliasingChoice GetAntiAliasing() => AntiAliasingChoice.Off;
        public static DlssMode GetMode() => DlssMode.Quality;
        public static DlssModel GetModel() => DlssModel.LatestModel;
        public static float GetSharpness() => .5f;
        public static void SetAntiAliasing(AntiAliasingChoice value) { }
        public static void SetMode(DlssMode value) { }
        public static void SetModel(DlssModel value) { }
        public static void SetSharpness(float value) { }
        public static void ShowStatus() { }
    }
}
