using System;
using System.Reflection;
using System.Runtime.InteropServices;
using ClientPlugin.Dlss;
using HarmonyLib;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using VRageMath;
using VRageRender;
using Device = SharpDX.Direct3D11.Device;

internal static class RenderingRegression
{
    static void Main()
    {
        TestHdrHandoff();
        TestCameraOrigins();
        TestMotionShader();
        Console.WriteLine("Rendering regressions passed. NGX/game visual acceptance still requires in-game captures.");
    }
    static void Assert(bool ok,string name)
    {
        if(!ok) throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    static void Near(double actual,double expected,double tolerance,string name) =>
        Assert(Math.Abs(actual-expected)<=tolerance,name+" ("+actual.ToString("0.####")+")");
    static void TestHdrHandoff()
    {
        var harmony=new Harmony("SE-DLSS.RenderingRegression");
        harmony.PatchAll(Assembly.GetExecutingAssembly());
        try
        {
            DlssRuntime.Recovery.Reset();
            AnomalyHook.DisplayTenant=true; AnomalyHook.Claimed=true;
            DlssRuntime.EvaluateSucceeds=false;
            for(int i=1;i<=3;i++)
            {
                DlssRuntime.Recovery.BeginFrame();
                DlssRuntime.EvaluatedThisFrame=false; AnomalyHook.Claimed=true;
                var image=(FakeTexture)MyToneMapping.Run();
                Assert(image.ContainsImage && !AnomalyHook.Claimed && DisplayOwnerFixture.FallbackRuns==i,
                    "HDR failure "+i+" hands off to later Display prefix");
                Assert(DlssRuntime.OutputAcquires==0 && DlssRuntime.Notifications==0 && MyToneMapping.NativeRuns==0,
                    "HDR miss never returns unwritten DLSS target or invokes SDR operator");
            }
            Assert(DlssRuntime.Recovery.Stopped,"three consecutive failures stop evaluate");
            DlssRuntime.Recovery.BeginFrame();
            Assert(!DlssRuntime.IsLive,"terminal failure stays disabled next frame");
            DlssRuntime.Recovery.Reset();
            DlssRuntime.EvaluateSucceeds=true; AnomalyHook.Claimed=true;
            var success=MyToneMapping.Run();
            Assert(ReferenceEquals(success,DlssRuntime.Reconstructed) && DlssRuntime.Notifications==1,
                "successful HDR reconstruction retains target and notifies once");
            MyToneMapping.Run();
            Assert(DlssRuntime.Notifications==1,"second tonemap call reuses successful frame");
            DlssRuntime.Recovery.BeginFrame(); DlssRuntime.EvaluatedThisFrame=false;
            DlssRuntime.ThrowOnEvaluate=true;
            MyToneMapping.Run();
            Assert(DlssRuntime.Recovery.Stopped && !AnomalyHook.Claimed,"HDR exception releases ownership and stops retry");
            DlssRuntime.ThrowOnEvaluate=false; DlssRuntime.Recovery.Reset();
            DlssRuntime.Recovery.FailFrame(); DlssRuntime.Recovery.FailFrame();
            Assert(DlssRuntime.Recovery.ConsecutiveFailures==1,"same failed frame counted once");
            DlssRuntime.Recovery.BeginFrame(); DlssRuntime.Recovery.Succeed();
            Assert(DlssRuntime.Recovery.ConsecutiveFailures==0,"successful retry clears consecutive failures");
        }
        finally { harmony.UnpatchAll(harmony.Id); DlssRuntime.Recovery.Reset(); }
    }
    static MyEnvironmentMatrices Camera(Vector3D position)
    {
        var p=Matrix.CreatePerspectiveFovRhInfiniteComplementary((float)(2*Math.Atan(720d/1280)),1280f/720,.1f);
        return new MyEnvironmentMatrices {
            Projection=p,ProjectionForSkybox=p,ViewAt0=Matrix.Identity,
            ViewProjectionAt0=p,InvViewProjectionAt0=Matrix.Invert(p),InvProjection=Matrix.Invert(p),
            ViewD=MatrixD.CreateTranslation(-position),ViewProjectionD=MatrixD.CreateTranslation(-position)*(MatrixD)p,
            InvViewProjectionD=MatrixD.Invert(MatrixD.CreateTranslation(-position)*(MatrixD)p),
            CameraPosition=position,FovV=(float)(2*Math.Atan(720d/1280))};
    }
    static void TestCameraOrigins()
    {
        Jitter.Reset(); Jitter.BeginFrame();
        Assert(!Jitter.HasPrevious,"first frame has no projection history");
        var c0=Camera(new Vector3D(1e12,0,0));
        Jitter.Apply(c0); Jitter.Restore(c0); Jitter.BeginFrame();
        var c1=Camera(new Vector3D(1e12+1,0,0)); Jitter.Apply(c1);
        var relative=new Vector3(-1,0,-10);
        var current=Project(relative,Jitter.UnjitteredViewProjection);
        var previous=Project(relative,Jitter.PreviousViewProjection);
        Near((previous.X-current.X)*.5*1280,64,.001,"camera origin correction at large world coordinates");
        Jitter.Restore(c1);
        Near(c1.Projection.M31,0,1e-6,"jitter restore preserves native projection");
        Jitter.Apply(c1);
        previous=Project(relative,Jitter.PreviousViewProjection);
        Near((previous.X-current.X)*.5*1280,64,.001,"reapplying within one frame does not compound origin correction");
        Jitter.Restore(c1);
        Jitter.Reset(); Jitter.BeginFrame(); Jitter.BeginFrame();
        Assert(!Jitter.HasPrevious,"skipped scene frames do not invent projection history");
        // Combined rotation and translation agrees with a full world-space projection.
        var priorRotation=Matrix.CreateRotationY(.15f);
        var priorVp=priorRotation*c1.Projection;
        var adjusted=Jitter.PreviousFromCurrentOrigin(priorVp,new Vector3D(2,1,0),new Vector3D(1,-1,0));
        var local=new Vector3(-1,0,-10);
        var projected=Project(local,adjusted);
        var expected=Project(local+new Vector3(1,2,0),priorVp);
        Near((projected-expected).Length(),0,1e-6,"combined rotation and translation reprojection");
        Jitter.Reset();
    }
    static Vector3 Project(Vector3 point,Matrix matrix)
    {
        var clip=Vector4.Transform(new Vector4(point,1),matrix);
        return new Vector3(clip.X,clip.Y,clip.Z)/clip.W;
    }
    static float[] Floats(Matrix matrix)
    {
        var data=new float[16]; Jitter.CopyToArray(matrix,data); return data;
    }
    static void TestMotionShader()
    {
        using var device=new Device(DriverType.Warp,DeviceCreationFlags.None);
        using var context=device.ImmediateContext;
        Jitter.BeginFrame(); var c0=Camera(Vector3D.Zero); Jitter.Apply(c0); Jitter.Restore(c0);
        MyEnvironmentMatrices c1=null;
        var desc=new Texture2DDescription {Width=1280,Height=720,MipLevels=1,ArraySize=1,
            Format=Format.R32_Typeless,SampleDescription=new SampleDescription(1,0),
            BindFlags=BindFlags.ShaderResource|BindFlags.DepthStencil,Usage=ResourceUsage.Default};
        using var data=new SharpDX.DataStream(1280*720*4,true,true);
        for(int i=0;i<1280*720;i++) data.Write(.01f);
        data.Position=0;
        using var depth=new Texture2D(device,desc,new SharpDX.DataRectangle(data.DataPointer,1280*4));
        try
        {
            foreach (var scenario in new[] {
                (Origin:Vector3D.Right, X:64d, Y:0d, Name:"lateral camera translation"),
                (Origin:new Vector3D(1,1,0), X:0d, Y:-64d, Name:"vertical camera translation, Y down"),
                (Origin:new Vector3D(1,1,0), X:0d, Y:0d, Name:"stationary camera with changing jitter") })
            {
                Jitter.BeginFrame(); c1=Camera(scenario.Origin); Jitter.Apply(c1);
                var pointer=DlssD3d.GenerateCameraMotionVectors(device,context,depth,1280,720,
                    Floats(Jitter.JitteredInvViewProjection),Floats(Jitter.UnjitteredViewProjection),Floats(Jitter.PreviousViewProjection));
                Assert(pointer!=IntPtr.Zero,"baked motion shader executes under D3D11 WARP: "+NgxApi.LastError);
                Marshal.AddRef(pointer); // Own only this extra reference, never the producer's pointer.
                using var motion=new Texture2D(pointer);
                var stagingDesc=motion.Description; stagingDesc.BindFlags=BindFlags.None;
                stagingDesc.Usage=ResourceUsage.Staging; stagingDesc.CpuAccessFlags=CpuAccessFlags.Read;
                using var staging=new Texture2D(device,stagingDesc);
                context.CopyResource(motion,staging);
                var mapped=context.MapSubresource(staging,0,MapMode.Read,SharpDX.Direct3D11.MapFlags.None);
                try
                {
                    var sample=IntPtr.Add(mapped.DataPointer,360*mapped.RowPitch+640*4);
                    float x=(float)BitConverter.UInt16BitsToHalf(unchecked((ushort)Marshal.ReadInt16(sample)));
                    float y=(float)BitConverter.UInt16BitsToHalf(unchecked((ushort)Marshal.ReadInt16(sample,2)));
                    Near(x,scenario.X,.05,"real shader "+scenario.Name+" X, internal pixels");
                    Near(y,scenario.Y,.05,"real shader "+scenario.Name+" Y, internal pixels");
                }
                finally { context.UnmapSubresource(staging,0); }
                Jitter.Restore(c1);
            }
        }
        finally { DlssD3d.Release(); Jitter.Restore(c1); Jitter.Reset(); }
    }
}
