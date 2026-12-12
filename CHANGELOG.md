# SE-DLSS changelog

## 1.6.6 — 2026-12-12

- Build the DX11 code into the plugin assembly instead of a separate `*.Dx11.dll`. Pulsar compiles one assembly per hub entry, so PluginHub installs never received the satellite; DX11 hub users now get the full DX11 path. The DX11 code is reached only by reflection after Anomaly commits DX11, so Vulkan sessions never load SharpDX or `VRage.Render11`.
- Declare `[assembly: SEVulkan.DualRenderer]` so SE-Vulkan accepts the plugin's DX11 references. Deploy removes a satellite left by an older build.
- Align the source (PluginHub) and MSBuild assembly versions with the release version.

## 1.6.5 — 2026-12-09

- Declare Anomaly owned-product demand (velocity, depth, Hi-Z, history, reactive mask) while enabled and release it on disposal, so Anomaly can skip producers nobody needs; older Anomaly hosts keep their existing behavior.

## 1.6.4 — 2026-10-24

- Forward clamped saved sharpness to the optional Vulkan renderer export and report whether the active renderer supports it.
- Release the plugin's retained display demand on disposal.

## 1.6.3 — 2026-10-23

- Share the game Graphics and plugin AA controller across renderers; Vulkan selections now apply native Off/FXAA settings, synchronize the FSR peer, and preserve the existing preview/cancel/commit behavior.
- Install the Graphics UI hooks from the shared plugin; renderer capability checks still refuse the DX11 companion on Vulkan. Keep a single controller when the companion calls back under Pulsar's generated assembly identity.
- Disable the Vulkan NGX request and release the named upscale claim on disposal.
- Identify the saved sharpness value as unapplied in Vulkan status while its renderer configuration contract is missing.
- Add both-runtime controller regressions and real game-method hook checks. Vendor evaluation and visible in-game acceptance remain separate.

## 1.6.2 — 2026-10-15

- Remove eager render-thread NGX warm probing so native initialization occurs only when DLSS is selected.
- Contain terminal population, missing API, request, and refresh exceptions with a session failure latch.
- Log optional peer, RenderTrace, draw, and completed-frame failures once per site in Release builds without letting logging escape recovery paths.
- Document private NGX native crash boundaries and HDR, SMAA, and SmoothFrames compatibility expectations.
- Add controlled Release safety regressions and update consumer acceptance stubs.

## 1.6.1 — 2026-10-14

- Rebind the DX11 companion to the live shared core in Pulsar source mode and reset assembly resolution on disposal.
- Serialize companion initialization, refuse device calls on pending/Vulkan routes, and retain readable missing-companion and invocation failures.
- Build and deploy matching Windows companions with isolated intermediates; remove unnecessary shared Publicizer access and preserve explicit device access grants.
- Add a dedicated renderer-neutral Status page, correct enum dropdown identity, and add local/source initialization regression coverage for Legacy and Interim.

## 1.6.0 — previous release

Release 1.6.0 Vulkan NGX evaluate path

Version: 1.5.1 -> 1.6.0 (minor). DX11 Super Sampling stays on the satellite.

Changelog:
- Move SharpDX and VRage.Render11 work into SpaceEngineersDLSS.Dx11.dll. The Pulsar plugin can load during a Vulkan session without those references.
- On Vulkan, ask the renderer to evaluate driver NGX when nvngx_dlss.dll sits beside the plugin. The renderer temporal upscale remains the fallback.
- Route registration, uniforms, and history through Anomaly RendererRoute. DX11 device work waits for UseDx11Device.
- Keep the anti-aliasing handshake and quality dropdown on the shared plugin.

Co-authored-by: Cursor <cursoragent@cursor.com>
