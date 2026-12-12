# DX11 initialization regression

Build the plugin normally. It is one assembly for Legacy (net48) and Interim
(net10.0), built the same way by MSBuild and by Pulsar from the hub manifest's
source directories. Its DX11 code is inside and runs only on the DX11 route.

Run from the repository root after a Debug build, with Bin64 set to the game:

```powershell
foreach ($tfm in @('net48', 'net10.0')) {
    foreach ($mode in @('local', 'sources')) {
        dotnet run --project Tests/Dx11Initialization.csproj -f $tfm -- "ClientPlugin/bin/Debug/$tfm" $bin64 SpaceEngineersDLSS $mode
        if ($LASTEXITCODE -ne 0) { throw "DX11 initialization regression failed" }
    }
}
```

The harness inspects and loads the actual built DLL. The sources mode gives it
a generated assembly identity, matching Pulsar's source compilation. Checks
cover empty Publicizer access attributes, the `[assembly: SEVulkan.DualRenderer]`
opt-in, live enum identity and internal calls, early native asset paths,
readable initialization failures, and that pending/Vulkan routes neither
resolve the DX11 entry nor load SharpDX or VRage.Render11.

The original failure was reproduced on CoreCLR by loading the pre-fix net48 DLLs:
an empty IgnoresAccessChecksTo attribute caused ArgumentException at JIT access
checks. The plugin declares its VRage.Render11 access explicitly, including when
the input is already publicized.

These checks do not start Space Engineers, initialize NGX/FSR on a GPU, or prove
the visible Pulsar/Rich HUD controls. After restarting Pulsar, check DLSS's AA
selection, Show Status, shared peer selection, and Rich HUD selection on DX11.
Check the Vulkan guest status/selection separately in a Vulkan session.
