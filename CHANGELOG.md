# SE-DLSS changelog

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
