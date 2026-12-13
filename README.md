# Space Engineers DLSS

Pulsar client plugin that adds **NVIDIA DLSS Super Resolution** and **DLAA** to Space Engineers 1 (DX11). Frame Generation is not supported.

Settings live in the Pulsar plugin dialog. When [Anomaly Shader Framework](https://github.com/PhoenixTheSage/Anomaly) and [Rich HUD Master](https://steamcommunity.com/workshop/filedetails/?id=1965654081) are in the world, the same options appear under **Anomaly Shaders → DLSS → Settings**. This plugin does not vendor a Rich HUD client.

## Requirements

- Space Engineers with [Pulsar](https://github.com/SpaceGT/Pulsar) 2.4.0 or later, Windows, NVIDIA RTX, current **Game Ready** driver (laptop OEM branches are often too old for SDK 310.7.0)
- Pulsar downloads NVIDIA's DLSS feature library (SDK 310.7.0) from this repo's GitHub release and places it next to the plugin DLL: `nvngx_dlss.dll` on Windows, `libnvidia-ngx-dlss.so.310.7.0` on Linux (native Linux driver NGX cannot load the Windows DLL, and the Linux driver does not install the `.so`). On first launch that download can finish after the plugin starts; Show Status reports **eligible pending** until NGX Super Sampling is probed. For a local build, put the same file in `Assets/` (gitignored) or next to the plugin DLL in Pulsar's `Local` folder.

## Settings

Plugin config or **Options → Graphics → Anti-aliasing**:

- **Anti-aliasing** — Off, FXAA, DLSS, and FRS when [AMD FRS](https://github.com/PhoenixTheSage/SE-FRS) is loaded. Shared with **Options → Graphics** and with FRS (Pulsar + Rich HUD). Only one upscaler can be selected.
- **Mode** — Quality, Balanced, Performance, Ultra Performance, or DLAA
- **Model** — Latest (transformer K), J / K / L / M, or CNN F. NVIDIA App cannot override this unofficial title.
- **Sharpness** — optional; transformer models may ignore it
- **Show Status** — NGX, GPU, internal vs output resolution, Anomaly velocity / reactive / AfterUpscale

MSAA is not in the current graphics UI and is incompatible with DLSS.

Motion vectors are camera-reprojected from depth unless [Anomaly Shader Framework](https://github.com/PhoenixTheSage/Anomaly) is also loaded. Anomaly is optional: the plugin attaches or detaches at runtime from type detection, with no config or terminal toggle ([shader developer wiki](https://github.com/PhoenixTheSage/Anomaly/wiki)):

- **Velocity** — `VelocityRegistry.Active` (object motion). Camera-from-depth remains the fallback.
- **Reactive mask** — catalog `reactiveMask`, bound as DLSS bias-current-color when a pack marks pixels that must not use history.
- **AfterUpscale** — `ClaimUpscale("se-dlss")` at init; `NotifyUpscaleComplete(rc, dest)` after evaluate. When `HasDisplayTenant`, dest is pre-tonemap HDR.
- **History** — `FrameTemporal.InvalidateHistory()` on camera cuts this plugin owns.

No compile-time Anomaly reference. NVIDIA RTX is required for DLSS; Anomaly itself does not need it.

Optional [Rich HUD Master](https://steamcommunity.com/workshop/filedetails/?id=1965654081) plus Anomaly mirrors the Pulsar dialog as **Anomaly Shaders → DLSS → Settings** via Anomaly's `TerminalConfigRegistry` (no compile-time Anomaly reference, no second Rich HUD client). Without Anomaly, use Pulsar MyGui. No PluginHub `DependencyIds`. See [Terminal config](https://github.com/PhoenixTheSage/Anomaly/wiki/Terminal-config).

## Driver / NGX

This plugin does not use NVIDIA's public NGX SDK shim. On DX11 it loads the driver's private `_nvngx.dll` from System32, the `NGXCore` registry path, or DriverStore `nv*` folders, and calls private exports through an OleAut32 `DispCallFunc` trampoline so the driver sees a native return address. On Vulkan the renderer binds `NVSDK_NGX_VULKAN_*` from that same DLL. The plugin only passes the directory that contains `nvngx_dlss.dll`. Headers stay out of git.

NGX init stays on the render thread, runs only when DLSS is selected, and does not run until `nvngx_dlss.dll` is on a search path. A missing redist is recoverable: Pulsar `LoadAssets` retries the probe. An outdated driver or NGX `FeatureInitResult` denial is a session-hard miss and is reported as such, not as “this GPU cannot do DLSS.”

NGX may log that `nvngx_fgx.dll` is missing. That is Frame Generation, which 30-series GPUs do not support and this plugin does not load.

The code fails closed on NGX error codes and defaults to off. A native access violation during init cannot be caught from .NET Framework and will take the game down.

## Building

- .NET Framework 4.8.1 targeting pack and .NET 10 SDK
- Build `ClientPlugin` (deploys to Pulsar `Legacy\Local` or `Interim\Local`; close the game if the DLL is in use)

The plugin is one assembly on both renderers, as Pulsar compiles it. Its DX11
code is reached by reflection only after the renderer commits DX11, and the
assembly declares `[assembly: SEVulkan.DualRenderer]` so SE-Vulkan accepts it.

Debug with Pulsar `Legacy.exe` / `Interim.exe` and `-sources`.
Initialization regression commands: [Tests/DX11-INITIALIZATION.md](Tests/DX11-INITIALIZATION.md).

## NVIDIA license

`nvngx_dlss.dll` and `libnvidia-ngx-dlss.so.310.7.0` are NVIDIA redistributable software. The NVIDIA RTX SDKs license is in [`Assets/NVIDIA-LICENSE.txt`](Assets/NVIDIA-LICENSE.txt). Do not vendor NVIDIA SDK headers. https://developer.nvidia.com/sw-notification

The binary is served from the [`nvngx-dlss-310.7.0`](https://github.com/PhoenixTheSage/SE-DLSS/releases/tag/nvngx-dlss-310.7.0) release (`nvngx_dlss.dll` SHA-256 `be6e434a94ca32499515eb62ca0e6c274526055d568d0426e4c652dcdfb6ee6e`; the Linux `.so` hash is in `SpaceEngineersDLSS.xml`), not from git.

## Known interactions

These plugins patch the same render-thread surfaces. DLSS and FRS handshake on anti-aliasing: each adds its option to the shared AA list (graphics, Pulsar, Rich HUD) and they keep one exclusive selection. If DLSS is stored but the GPU cannot offer it, the selection falls back (Off, or FRS when FRS is enabled) instead of staying stuck on DLSS.

### FRS

Overlap: anti-aliasing ownership and DRS. Well-known type `ClientPlugin.Dlss.AntiAliasingHandshake` / `ClientPlugin.Frs.AntiAliasingHandshake` (no compile-time reference). Graphics combo keys 100 (DLSS) and 101 (FRS).

- **Safe now:** pick DLSS or FRS as the AA. Changing it in either plugin, Rich HUD, or Options → Graphics updates the other.
- **Leftover DLSS:** unsupported NVIDIA/NGX still showing DLSS is coerced after GPU probe; enabling FRS selects FRS on the DLSS page too.

### HdrRender

Overlap: `MyToneMapping.Run`, `MyCopyToRT.Run`, and emissive billboards. HdrRender replaces Keen's SDR tone-map with an HDR path and owns the scRGB swapchain.

When Anomaly is loaded this plugin claims `ClaimUpscale("se-dlss")` while DLSS is live and **releases** the slot when anti-aliasing is Off or FXAA so a Display tenant can grade `LBuffer` without an upscaler (`CompleteDisplayWithoutUpscale`). If `HasDisplayTenant` (HdrRender-class BT.2390 registered AfterUpscale with `TemporalPolicy.Display`) **or** the swapchain is already scRGB, DLSS skips Keen SDR and does not evaluate HdrRender's scRGB `MyToneMapping.Run` result. It evaluates catalog `hdrColor` (LBuffer) into an output-sized **fp16** dest (`R16G16B16A16_Float`) with NGX `IsHDR`, then calls `NotifyUpscaleComplete(rc, dest)` so AfterUpscale reads `upscaledColor`. `CopyToRT` onto the scRGB swapchain yields when that Display tenant is present. PostPP / LDR billboards still draw onto the output dest without binding internal-res depth (Keen's `RenderPostPP` would pair mismatched DSV+RTV and drop the HUD). Show Status reports the last evaluate **path** (HDR hdrColor / HDR LBuffer / LDR tonemap) and color/dest formats; those persist across the Draw prefix so a pause dialog cannot relabel a successful HDR reconstruct as LDR.

Without a Display tenant, keep using one or the other. A HdrRender fork still has to `Register("hdr.tonemap", "AfterUpscale", …, Display)` and yield its tonemap prefix when `HasUpscaleConsumer`.

### SMAA

Overlap: anti-aliasing ownership. SMAA adds its own AA option; this plugin already shares the game's AA dropdown (Off / FXAA / DLSS).

- **Safe now:** pick DLSS or SMAA as the AA, not both.
- **Later — SMAA after DLSS:** run SMAA at output resolution on the DLSS LDR target (AfterUpscale). SMAA would need a public evaluate entry or an Anomaly-style owned pass.
- **Later — detect and yield:** if SMAA is loaded and selected, keep `WantsDlss` false.

### SmoothFrames

Overlap: render-thread camera interpolation plus this plugin's jitter on `DrawGameScene`. Interpolated camera vs jittered projection fights temporal history.

- **Safe now:** disable SmoothFrames camera interpolation while DLSS is on.
- **Later — one temporal owner:** if SmoothFrames is interpolating, skip jitter; or if DLSS is live, skip SmoothFrames interpolation.
- **Later — detect and yield:** skip `DrawGameSceneJitterPatch` when SmoothFrames types are present.

[Anomaly Shader Framework](https://github.com/PhoenixTheSage/Anomaly) is optional and complementary. It is discovered at runtime by type name (`VelocityRegistry`, `BufferCatalog`, `OwnedPassRegistry`, `FrameTemporal`). Packs that Harmony-patch `MyShader` or leave extra RT/SRV bound will fight Anomaly and can break Rich HUD.

## Bug reports

Open an issue with **Show Status** text, GPU, driver version, `SpaceEngineers.log`, and `SpaceEngineersDLSS.debug.log` (search for `Init search=`, `available=`, `NeedsUpdatedDriver=`).

Anomaly consumer verification and in-game acceptance procedure: [Tests/ANOMALY-ACCEPTANCE.md](Tests/ANOMALY-ACCEPTANCE.md). Numerical reprojection and ghosting acceptance remain pending in-game captures.
