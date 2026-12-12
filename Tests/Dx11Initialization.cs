using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Mono.Cecil;

internal static class Dx11Initialization
{
    static int Main(string[] args)
    {
        string scratch = Path.Combine(Path.GetTempPath(), "SeDx11-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            string directory = Path.GetFullPath(args[0]);
            string game = Path.GetFullPath(args[1]);
            string name = args[2];
            string ns = name == "SpaceEngineersDLSS" ? "Dlss" : "Frs";
            bool sources = args.Length > 3 && args[3] == "sources";
            AppDomain.CurrentDomain.AssemblyResolve += (_, e) => {
                string file = new AssemblyName(e.Name).Name + ".dll";
                foreach (string root in new[] { directory, game, AppDomain.CurrentDomain.BaseDirectory })
                {
                    string path = Path.Combine(root, file);
                    if (File.Exists(path)) return Assembly.LoadFrom(path);
                }
                return null;
            };
            string corePath = Path.Combine(directory, name + ".dll");
            using (var resolver = new DefaultAssemblyResolver())
            {
                resolver.AddSearchDirectory(directory);
                resolver.AddSearchDirectory(game);
                using (var module = ModuleDefinition.ReadModule(corePath, new ReaderParameters { AssemblyResolver = resolver }))
                {
                    Check(!module.Assembly.CustomAttributes.Any(a =>
                        a.AttributeType.Name == "IgnoresAccessChecksToAttribute" &&
                        string.IsNullOrWhiteSpace(a.ConstructorArguments[0].Value as string)),
                        Path.GetFileName(corePath) + " has no empty access-check attribute");
                    // One assembly for Pulsar and MSBuild: DX11 code is inside it, gated by
                    // the renderer route, and SE-Vulkan accepts it through the opt-in.
                    Check(!module.AssemblyReferences.Any(r => r.Name == "VRage.Render11" || r.Name.StartsWith("SharpDX")) ||
                        module.Assembly.CustomAttributes.Any(a => a.AttributeType.FullName == "SEVulkan.DualRendererAttribute"),
                        "DX11 references are declared with [assembly: SEVulkan.DualRenderer]");
                    if (sources)
                    {
                        module.Assembly.Name.Name = name + ".PulsarRegression";
                        corePath = Path.Combine(scratch, "plugin.dll");
                        module.Write(corePath);
                    }
                }
            }
            var core = Assembly.LoadFrom(corePath);
            var bridge = core.GetType("ClientPlugin." + ns + ".Dx11Bridge", true);
            var call = bridge.GetMethods().Single(m => m.Name == "Call" && !m.IsGenericMethod);
            var bridgeEntry = bridge.GetField("entry", BindingFlags.NonPublic | BindingFlags.Static);
            foreach (int route in new[] { 0, 2 })
            {
                ClientPlugin.Backend.RendererRoute.Active = route;
                call.Invoke(null, new object[] { "OnUpdate", new object[0] });
                Check(!(bool)bridge.GetProperty("Ready").GetValue(null), "route " + route + " keeps device bridge closed");
                string status = bridge.GetProperty("StatusText").GetValue(null) as string;
                Check(!string.IsNullOrWhiteSpace(status), "closed bridge has readable status");
                Check(bridgeEntry.GetValue(null) == null, "route " + route + " never resolves the DX11 entry");
            }
            Check(!AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name.StartsWith("SharpDX") || a.GetName().Name == "VRage.Render11"),
                "pending and Vulkan routes load neither SharpDX nor VRage.Render11");
            var graphicsHost = core.GetType("ClientPlugin." + ns + ".GraphicsAaHost", true);
            graphicsHost.GetMethod("TryInstall").Invoke(null, null);
            Check(graphicsHost.GetField("harmony", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null) != null,
                "shared Graphics AA hooks bind actual game methods on Vulkan");
            graphicsHost.GetMethod("Reset").Invoke(null, null);
            Check(bridgeEntry.GetValue(null) == null, "shared Graphics AA installation never resolves the DX11 entry");
            ClientPlugin.Backend.RendererRoute.Active = 1;
            Check((bool)bridge.GetProperty("Ready").GetValue(null), "DX11 route opens the bridge in the same assembly");
            var device = core;
            var entry = (Type)bridgeEntry.GetValue(null);
            Check(entry != null && entry.Assembly == core, "DX11 entry is resolved from the plugin assembly");
            var choice = core.GetType("ClientPlugin." + ns + ".AntiAliasingChoice", true);
            var displayed = entry.GetMethod("DisplayedChoice");
            Check(displayed.GetParameters()[0].ParameterType == choice,
                "DX11 entry binds the live core enum (" + (sources ? "Pulsar generated name" : "local name") + ")");
            object off = Enum.ToObject(choice, 0);
            Check(displayed.Invoke(null, new[] { off }).Equals(off), "DX11 selection executes across internal access checks");
            Check(!(bool)entry.GetMethod("FillCombo").Invoke(null, new object[] { null }), "unavailable combo is reported to the UI");
            var paths = (System.Collections.Generic.List<string>)core.GetType("ClientPlugin.Plugin", true)
                .GetField("FeaturePaths", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            paths.Add(scratch);
            entry.GetMethod("AddPaths", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            var nativePaths = (System.Collections.Generic.List<string>)device.GetType("ClientPlugin." + ns + ".NgxHost", true)
                .GetField("SearchPaths", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            Check(nativePaths.Contains(scratch, StringComparer.OrdinalIgnoreCase), "early native asset callback is replayed to the DX11 host");
            Check(nativePaths.Contains(Path.GetDirectoryName(core.Location), StringComparer.OrdinalIgnoreCase), "native assets resolve beside the live core");
            entry.GetField("failed", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, true);
            entry.GetField("initializationError", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, "fixture startup failure");
            Check(((string)entry.GetMethod("StatusText").Invoke(null, null)).Contains("fixture startup failure"),
                "initialization failure remains readable in Show Status");
            entry.GetField("failed", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, false);
            device.GetType("ClientPlugin." + ns + ".AnomalyHook", true).GetMethod("SyncUpscaleClaim").Invoke(null, null);
            Check(!AppDomain.CurrentDomain.GetAssemblies().Any(a => sources && a.GetName().Name == name),
                "Pulsar path never loads a second disk core");
            // A cached entry must still be refused after the host closes DX11.
            bridge.GetField("entry", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, entry);
            ClientPlugin.Backend.RendererRoute.Active = 2;
            Check(!(bool)bridge.GetProperty("Ready").GetValue(null), "cached bridge reports closed on Vulkan");
            call.Invoke(null, new object[] { "OnUpdate", new object[0] });
            Check(!(bool)entry.GetField("routed", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null),
                "closed route cannot initialize an already resolved DX11 entry");
            Console.WriteLine("DX11 initialization regressions passed.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally
        {
            // Loaded assemblies remain locked on Windows until process exit.
            // Delete only this fixture, and only if its canonical path is in Temp.
            string root = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (Path.GetFullPath(scratch).StartsWith(root, StringComparison.OrdinalIgnoreCase))
                try { Directory.Delete(scratch, true); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
        }
    }
    static void Check(bool value, string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }
}

namespace ClientPlugin.Backend
{
    public static class RendererRoute
    {
        public static int Active { get; set; }
        public static string ActiveName => Active == 1 ? "DX11" : Active == 2 ? "Vulkan" : "pending";
        public static bool UseDx11Device => Active == 1;
        public static bool UseGuestImages => Active == 2;
    }
}
