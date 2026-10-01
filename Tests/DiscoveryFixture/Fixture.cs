using System;

namespace ClientPlugin
{
    public class Config
    {
        public static Config Current = new();
        public int VelocityProbe => 0;
        public string VelocitySource => "GBuffer";
    }
}
namespace ClientPlugin.Velocity
{
    public static class VelocityRegistry
    {
        public static bool ThrowOnRead;
        public static object Active => ThrowOnRead ? throw new InvalidOperationException("Transient producer miss") : new Buffer();
    }
    public class Buffer
    {
        public bool IsAvailable => true;
        public IntPtr NativeResource => new(789);
        public int Width => 1280;
        public int Height => 720;
        public int Convention => 15;
        public bool HistoryValid => true;
    }
}
namespace ClientPlugin.Buffers
{
    public static class BufferCatalog { public static object Active(string name) => null; }
}
namespace ClientPlugin.Shaders
{
    public static class OwnedPassRegistry
    {
        public static bool HasDisplayTenant => true;
        public static void NotifyUpscaleComplete(object rc,object color) { }
        public static bool ClaimUpscale(string id) => true;
        public static void ReleaseUpscale(string id) { }
    }
    public static class FrameTemporal { public static void InvalidateHistory() { } }
}
namespace ClientPlugin.Frs
{
    public static class AntiAliasingHandshake
    {
        public const long GraphicsComboKey = 101;
        public static bool CanOffer() => true;
        public static string GetChoice() => "Off";
        public static void ApplyChoice(string value) { }
    }
}
namespace ClientPlugin.RichHud
{
    public static class TerminalConfigRegistry
    {
        public static bool Ready;
        public static int RequestCount;
        public static Page LastPage;
        public static object RequestFolderPage(string folder,string title)
        {
            RequestCount++;
            return Ready ? LastPage = new Page() : null;
        }
    }
    public class Page
    {
        public int Controls;
        public void Category(string name) => Controls++;
        public void Dropdown(string name,Type type,Func<object> get,Action<object> set,string description) => Controls++;
        public void Slider(string name,float min,float max,Func<float> get,Action<float> set,string description,float step) => Controls++;
        public void Button(string name,Action action,string description) => Controls++;
    }
}
