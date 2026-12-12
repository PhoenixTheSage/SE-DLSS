using System;

// SE-Vulkan opt-in: this assembly references VRage.Render11 and SharpDX, but every
// use sits behind AnomalyRenderer.AllowDx11Device and is not run on Vulkan. SE-Vulkan
// matches the attribute by full name, so each plugin declares its own copy.
[assembly: SEVulkan.DualRenderer]

namespace SEVulkan
{
    [AttributeUsage(AttributeTargets.Assembly)]
    internal sealed class DualRendererAttribute : Attribute
    {
    }
}
