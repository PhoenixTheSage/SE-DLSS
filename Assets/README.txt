Pulsar 2.4.0+ downloads the DLSS feature library from the GitHub release named
in SpaceEngineersDLSS.xml (Url + Sha256, Placement=Bin, Platforms) and calls
Plugin.LoadAssets with the resolved file path.

- nvngx_dlss.dll (Windows)
  NVIDIA DLSS Super Resolution redistributable (NVIDIA/DLSS SDK 310.7.0,
  lib/Windows_x86_64/rel/).

- libnvidia-ngx-dlss.so.310.7.0 (Linux)
  The same redistributable for native Linux driver NGX (NVIDIA/DLSS SDK
  310.7.0, lib/Linux_x86_64/rel/). The NVIDIA Linux driver does not install
  it, and Linux NGX cannot load the Windows DLL.

Neither file is committed to git. For a local build, drop the release asset
here or next to the plugin DLL. After replacing a file, update its Sha256
(and release tag) in SpaceEngineersDLSS.xml.

- NVIDIA-LICENSE.txt
  NVIDIA RTX SDKs license shipped next to the redistributable.
