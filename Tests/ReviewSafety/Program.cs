using System.Reflection;
using ClientPlugin.Dlss;
using ClientPlugin.RichHud;

static class Program
{
    static object page;
    static int requests;
    public static object Request(string folder, string title) { requests++; return page; }
    static void Check(bool value, string name) { if (!value) throw new Exception(name); Console.WriteLine("PASS " + name); }
    static void Bind(object value)
    {
        AnomalyTerminalHook.Reset();
        typeof(AnomalyTerminalHook).GetField("_failed", BindingFlags.Static|BindingFlags.NonPublic).SetValue(null, false);
        typeof(AnomalyTerminalHook).GetField("_requestFolder", BindingFlags.Static|BindingFlags.NonPublic).SetValue(null, typeof(Program).GetMethod("Request"));
        page=value; requests=0;
    }
    static void Main()
    {
        Bind(null);
        Check(!AnomalyTerminalHook.TryInstall(), "not-ready page is retriable");
        var healthy = new Page(); page=healthy;
        Check(AnomalyTerminalHook.TryInstall() && healthy.Controls==5, "late ready page populates once");
        Check(AnomalyTerminalHook.TryInstall() && requests==2, "installed page is idempotent");
        healthy.ThrowRefresh=true;
        AnomalyTerminalHook.TryRefresh(); AnomalyTerminalHook.TryRefresh();
        Check(!AnomalyTerminalHook.Installed && healthy.Refreshes==1 && !AnomalyTerminalHook.TryInstall(), "refresh exception contained and latched");
        var broken = new Page { ThrowPopulate=true }; Bind(broken);
        Check(!AnomalyTerminalHook.TryInstall(), "populate exception contained");
        for(int i=0;i<20;i++) AnomalyTerminalHook.TryInstall();
        Check(requests==1 && broken.Controls==2, "partial page never duplicated");
        AnomalyTerminalHook.Reset();
        Check(!AnomalyTerminalHook.TryInstall(), "world reset preserves session failure latch");
        Bind(new object());
        Check(!AnomalyTerminalHook.TryInstall() && !AnomalyTerminalHook.Installed, "missing page API fails closed");
        var before=VRage.Utils.MyLog.Default.Lines.Count;
        for(int i=0;i<20;i++) DebugLog.FailureOnce("test repeated failure", new Exception("test"));
        Check(VRage.Utils.MyLog.Default.Lines.Count==before+1, "Release failure logs once");
        Check(VRage.Utils.MyLog.Default.Lines.Any(x=>x.Contains("Anomaly terminal disabled")), "Release HUD failure reaches game log");
        typeof(PeerAntiAliasing).GetField("_getChoice",BindingFlags.Static|BindingFlags.NonPublic).SetValue(null,typeof(Program).GetMethod("ThrowChoice"));
        Check(PeerAntiAliasing.GetChoice()==null, "peer exception contained");
        Check(VRage.Utils.MyLog.Default.Lines.Any(x=>x.Contains("peer GetChoice")), "Release peer failure reaches game log");
    }
    public static string ThrowChoice() => throw new Exception("peer failure");
}
public class Page
{
    public int Controls, Refreshes;
    public bool ThrowPopulate, ThrowRefresh;
    public void Category(string text) { Controls++; }
    public void Dropdown(string text, Type type, Func<object> get, Action<object> set, string help)
    { Controls++; if(ThrowPopulate) throw new Exception("partial population"); }
    public void Slider(string text, float min, float max, Func<float> get, Action<float> set, string help, float step) { Controls++; }
    public void Refresh() { Refreshes++; if(ThrowRefresh) throw new Exception("refresh failure"); }
}
namespace ClientPlugin.Dlss
{
    enum AntiAliasingChoice { DLSS }
    enum DlssMode { Quality }
    enum DlssModel { Latest }
    static class AssemblyDiscovery { public static int Generation=>0; public static Assembly[] Snapshot()=>Array.Empty<Assembly>(); }
}
namespace ClientPlugin.RichHud
{
    static class RichHudOptions
    {
        public static object GetAntiAliasing()=>null; public static void SetAntiAliasing(ClientPlugin.Dlss.AntiAliasingChoice v) { }
        public static object GetMode()=>null; public static void SetMode(ClientPlugin.Dlss.DlssMode v) { }
        public static object GetModel()=>null; public static void SetModel(ClientPlugin.Dlss.DlssModel v) { }
        public static float GetSharpness()=>0; public static void SetSharpness(float v) { }
    }
}
namespace VRage.Utils
{
    class MyLog { public static MyLog Default=new(); public List<string> Lines=new(); public void WriteLine(string s)=>Lines.Add(s); }
}
namespace VRage.FileSystem { static class MyFileSystem { public static string UserDataPath=>Path.GetTempPath(); } }
