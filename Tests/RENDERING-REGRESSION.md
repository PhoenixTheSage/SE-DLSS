# Rendering regression checks

Run from the repository root on Windows with the .NET 10 SDK and the configured
Space Engineers Bin64 references:

```powershell
dotnet run --project Tests/AnomalyAcceptance.csproj -c Release
dotnet run --project Tests/RenderingRegression.csproj -c Release
dotnet build ClientPlugin/ClientPlugin.csproj -c Release -p:RunPostBuildEvent=Never
dotnet build ClientPlugin/ClientPlugin.csproj -c Debug -p:RunPostBuildEvent=Never
```

These commands do not deploy the plugin or launch the game. Override Bin64 with
`-p:Bin64="<game Bin64 path>"` if it is not set in Directory.Build.props.user.

The rendering harness links the production tonemap prefix, jitter code, failure
policy, D3D helper and baked shaders. Harmony patches an engine fixture alongside
a lower-priority Display-owner fixture. This verifies that failed HDR evaluation
yields a valid fallback image, releases ownership, counts failures once per frame,
stops after three consecutive failures, and resumes after reset. Successful HDR
evaluation still reuses the reconstructed target and notifies once.

The camera checks use the installed VRage.Math projection at large world
coordinates, translation with rotation, repeated application, projection restore
and skipped scene frames. The D3D11 WARP checks execute the actual baked shader
offscreen and read its RG16F output. At 1280x720, a one-unit lateral camera movement
past geometry ten units away must produce (+64,0) internal pixels. Upward camera
movement must produce (0,-64), and changing jitter with a stationary camera must
produce (0,0). Motion remains unjittered, Y down, current-to-previous.

The October 1 implementation corrected the camera-origin matrix and rebuilt MvPs:
the old baked shader computed current-minus-previous even though Mv.hlsl already
specified previous-minus-current. Rebuild individual arrays on Windows with
`./Tools/BakeShaders.ps1 -Shader MvPs` (also FullscreenVs or DepthUpsamplePs), then
rerun the rendering harness. D3DCompiler is used only by that developer tool;
the plugin continues to use embedded DXBC.

The first LDR billboard bucket now obtains its output depth before setting its
viewport and premultiplied blend state. The depth pass clears the native pipeline
and Keen state cache; setting these afterwards preserves them for the first draw.
This ordering was checked against the installed game's decompiled renderer.

## Remaining game acceptance

WARP exercises shader math, not NGX or game rendering. Check the first LDR/HUD
bucket after a fresh depth upsample, HDR failure/retry at internal and output
resolutions, native-resolution recovery on the next scene after terminal failure,
and all [motion/ghosting acceptance captures](ANOMALY-ACCEPTANCE.md). Compare actual
GPU frame times and visual output in the same scene and settings; the reflection
microbenchmark is not an FPS measurement. Rich HUD save debounce and worker saves
are unchanged.
