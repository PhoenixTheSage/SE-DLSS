// Engine/NGX ownership fixtures for production jitter and tonemap patch tests.
// Real D3D11 helpers and baked shaders are exercised separately with WARP.
using System;
using ClientPlugin.Dlss;
using HarmonyLib;
using VRageMath;
using VRage.Render11.Resources;

namespace ClientPlugin.Dlss
{
    public static class DebugLog { public static void Write(string s) {} public static void WriteFrame(string s) {} }
    internal static class NgxApi
    {
        internal static string LastError;
        internal static void SetError(string error) => LastError = error;
    }
    internal static class DlssRuntime
    {
        internal static readonly EvaluationRecovery Recovery = new();
        internal static bool IsLive => !Recovery.Stopped && !Recovery.BypassThisFrame;
        internal static bool WantsHdrEvaluate = true;
        internal static bool EvaluatedThisFrame;
        internal static bool EvaluateSucceeds;
        internal static bool ThrowOnEvaluate;
        internal static int OutputAcquires, Notifications;
        internal static int InternalWidth = 1280, InternalHeight = 720;
        internal static FakeTexture Reconstructed = new();
        internal static Vector2I DesiredInternalResolution() => new(InternalWidth,InternalHeight);
        internal static bool TryEvaluateHdrDisplay()
        {
            if (ThrowOnEvaluate) throw new InvalidOperationException("Injected evaluate exception");
            if (!EvaluateSucceeds) return false;
            EvaluatedThisFrame = true; Recovery.Succeed(); Notifications++;
            return true;
        }
        internal static IBorrowedCustomTexture AcquireHdrOutput() { OutputAcquires++; return Reconstructed; }
        internal static void BypassFailedFrame(bool fatal=false) { Recovery.FailFrame(fatal); AnomalyHook.Claimed=false; }
        internal static IBorrowedCustomTexture AcquireLdrOutput() => Reconstructed;
        internal static bool TryEvaluate(IBorrowedCustomTexture dest,IBorrowedCustomTexture src) => EvaluateSucceeds;
        internal static void NoteLdrEvaluate(IBorrowedCustomTexture dest,IBorrowedCustomTexture src) { }
        internal static void ApplyOutputSpace() { }
    }
    internal static class AnomalyHook
    {
        internal static bool Claimed, DisplayTenant;
        internal static void NotifyUpscaleComplete(object rc,object dest) => DlssRuntime.Notifications++;
    }
    internal sealed class FakeTexture : IBorrowedCustomTexture
    {
        public Vector2I Size => new(1280,720);
        public bool ContainsImage = true;
        public void Release() { }
    }
}
namespace VRage.Render11.Resources
{
    public interface IBorrowedCustomTexture { Vector2I Size { get; } void Release(); }
}
namespace VRage.Utils
{
    public sealed class MyLog { public static MyLog Default=new(); public void Warning(string s) {} }
}
namespace VRageRender
{
    public class MyEnvironmentMatrices
    {
        public Matrix Projection,ProjectionForSkybox,ViewProjectionAt0,InvViewProjectionAt0,InvProjection,ViewAt0;
        public MatrixD ViewProjectionD,InvViewProjectionD,ViewD;
        public Vector3D CameraPosition;
        public float FovV;
    }
    public sealed class TestEnvironment { public MyEnvironmentMatrices Matrices = new(); }
    public sealed class TestContext { public void ClearState() {} }
    public static class MyRender11 { public static TestEnvironment Environment = new(); public static TestContext RC=new(); }
    public static class MyToneMapping
    {
        public static int NativeRuns;
        public static IBorrowedCustomTexture Run() { NativeRuns++; return new FakeTexture(); }
    }
}
[HarmonyPatch(typeof(VRageRender.MyToneMapping),nameof(VRageRender.MyToneMapping.Run))]
internal static class DisplayOwnerFixture
{
    internal static int FallbackRuns;
    [HarmonyPrefix, HarmonyPriority(Priority.Last)]
    static bool Prefix(ref IBorrowedCustomTexture __result)
    {
        if (!AnomalyHook.DisplayTenant || AnomalyHook.Claimed) return true;
        FallbackRuns++; __result=new FakeTexture(); return false;
    }
}
