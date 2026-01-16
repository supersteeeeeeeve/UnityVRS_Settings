using UnityEngine;
using UnityEngine.Rendering;
using System.Text;
using System.Linq;
using System.Collections.Generic;

namespace VRS
{
    /// <summary>
    /// Vulkan-specific VRS debugging and capability checking
    /// </summary>
    public static class VulkanVRSDebug
    {
        private static bool s_HasCheckedCapabilities = false;

        /// <summary>
        /// Comprehensive Vulkan VRS capability check
        /// </summary>
        public static void CheckVulkanVRSCapabilities()
        {
            if (s_HasCheckedCapabilities) return;
            s_HasCheckedCapabilities = true;

            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Vulkan)
            {
                Debug.Log("[VulkanVRSDebug] Not running under Vulkan, skipping checks");
                return;
            }

            var report = new StringBuilder();
            report.AppendLine("========== VULKAN VRS CAPABILITY REPORT ==========");

            // 1. Basic System Info
            report.AppendLine("\n=== SYSTEM INFO ===");
            report.AppendLine($"GPU: {SystemInfo.graphicsDeviceName}");
            report.AppendLine($"GPU Vendor: {SystemInfo.graphicsDeviceVendor}");
            report.AppendLine($"GPU Version: {SystemInfo.graphicsDeviceVersion}");
            report.AppendLine($"Graphics API: {SystemInfo.graphicsDeviceType}");
            report.AppendLine($"Operating System: {SystemInfo.operatingSystem}");
            report.AppendLine($"Unity Version: {Application.unityVersion}");

            // 2. VRS Specific Support
            report.AppendLine("\n=== VRS SUPPORT ===");
            report.AppendLine($"SystemInfo.supportsVariableRateShading: {SystemInfo.supportsVariableRateShading}");
            report.AppendLine($"SystemInfo.supportsComputeShaders: {SystemInfo.supportsComputeShaders}");

            // 3. ShadingRateInfo details
            report.AppendLine("\n=== SHADING RATE INFO ===");
            report.AppendLine($"supportsPerImageTile: {ShadingRateInfo.supportsPerImageTile}");
            // Note: Per-vertex and per-primitive shading are not exposed in Unity's current API
            // These would require VK_NV_fragment_shading_rate_enums or similar extensions

            var tileSize = ShadingRateInfo.imageTileSize;
            report.AppendLine($"Image Tile Size: {tileSize.x}x{tileSize.y}");
            report.AppendLine($"Tile Size Valid: {(tileSize.x > 0 && tileSize.y > 0)}");

            var graphicsFormat = ShadingRateInfo.graphicsFormat;
            report.AppendLine($"Graphics Format: {graphicsFormat}");

            // 4. Available Fragment Sizes
            report.AppendLine("\n=== FRAGMENT SIZES ===");
            var fragmentSizes = ShadingRateInfo.availableFragmentSizes;
            if (fragmentSizes != null && fragmentSizes.Length > 0)
            {
                report.AppendLine($"Available Fragment Sizes ({fragmentSizes.Length} total):");
                foreach (var size in fragmentSizes)
                {
                    report.AppendLine($"  - {size}");
                }
            }
            else
            {
                report.AppendLine("  WARNING: No fragment sizes available!");
            }

            // 5. Unity VRS Implementation Status
            report.AppendLine("\n=== UNITY VRS IMPLEMENTATION ===");
            report.AppendLine($"Vrs.IsInitialized: {Vrs.IsInitialized()}");
            report.AppendLine($"Vrs.IsColorMaskTextureConversionSupported: {Vrs.IsColorMaskTextureConversionSupported()}");

            // 6. Check for known issues
            report.AppendLine("\n=== KNOWN ISSUES CHECK ===");

            // AMD RDNA2 check
            if (SystemInfo.graphicsDeviceName.ToLower().Contains("rx 6") ||
                SystemInfo.graphicsDeviceName.ToLower().Contains("radeon 6"))
            {
                report.AppendLine("AMD RDNA2 GPU detected (RX 6xxx series)");
                report.AppendLine("  - This GPU fully supports VRS 2.0 in hardware");

                if (!ShadingRateInfo.supportsPerImageTile)
                {
                    report.AppendLine("  ⚠ WARNING: Per-Image VRS not reported as supported!");
                    report.AppendLine("  ⚠ This may be a Unity Vulkan driver detection issue");
                }
            }

            // Check Vulkan version requirements
            report.AppendLine("\n=== VULKAN VRS REQUIREMENTS ===");
            report.AppendLine("VRS requires one of:");
            report.AppendLine("  - VK_KHR_fragment_shading_rate extension");
            report.AppendLine("  - VK_NV_shading_rate_image extension (NVIDIA)");
            report.AppendLine("  - VK_AMD_fidelityfx_variable_rate_shading (AMD)");

            // 7. Diagnostic Summary
            report.AppendLine("\n=== DIAGNOSTIC SUMMARY ===");

            bool hasBasicSupport = SystemInfo.supportsComputeShaders &&
                                  tileSize.x > 0 && tileSize.y > 0;
            bool hasVRSSupport = ShadingRateInfo.supportsPerImageTile ||
                                SystemInfo.supportsVariableRateShading;
            bool hasFragmentSizes = fragmentSizes != null && fragmentSizes.Length > 0;

            if (hasBasicSupport && hasVRSSupport && hasFragmentSizes)
            {
                report.AppendLine("✓ VRS should be fully functional");
            }
            else
            {
                report.AppendLine("✗ VRS may not work correctly:");
                if (!hasBasicSupport)
                    report.AppendLine("  - Missing basic compute/tile support");
                if (!hasVRSSupport)
                    report.AppendLine("  - VRS not reported as supported");
                if (!hasFragmentSizes)
                    report.AppendLine("  - No fragment sizes available");
            }

            // 8. Workaround suggestions
            if (!hasVRSSupport && SystemInfo.graphicsDeviceName.ToLower().Contains("rx 6"))
            {
                report.AppendLine("\n=== POTENTIAL WORKAROUND ===");
                report.AppendLine("For AMD RDNA2 on Vulkan:");
                report.AppendLine("1. Ensure latest GPU drivers are installed");
                report.AppendLine("2. Check Vulkan instance/device extensions in Unity");
                report.AppendLine("3. Consider forcing VRS enablement (experimental)");
            }

            report.AppendLine("\n========== END REPORT ==========");

            Debug.Log(report.ToString());
        }

        /// <summary>
        /// Try to force-enable VRS on Vulkan (experimental)
        /// </summary>
        public static bool TryForceEnableVRS()
        {
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Vulkan)
            {
                Debug.LogWarning("[VulkanVRSDebug] Can only force-enable on Vulkan");
                return false;
            }

            // Check if it's an AMD RDNA2 GPU that should support VRS
            bool isAMDRDNA2 = SystemInfo.graphicsDeviceName.ToLower().Contains("rx 6") ||
                             SystemInfo.graphicsDeviceName.ToLower().Contains("radeon 6");

            if (!isAMDRDNA2)
            {
                Debug.LogWarning("[VulkanVRSDebug] Force-enable only tested on AMD RDNA2");
                return false;
            }

            // Try to initialize VRS resources even if not reported as supported
            Debug.Log("[VulkanVRSDebug] Attempting to force-enable VRS on AMD RDNA2...");

            try
            {
                Vrs.InitializeResources();

                if (Vrs.IsInitialized())
                {
                    Debug.Log("[VulkanVRSDebug] VRS force-enabled successfully!");
                    return true;
                }
                else
                {
                    Debug.LogError("[VulkanVRSDebug] VRS initialization failed");
                    return false;
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"[VulkanVRSDebug] Exception during force-enable: {e}");
                return false;
            }
        }

        /// <summary>
        /// Create a test texture for VRS debugging
        /// </summary>
        public static Texture2D CreateTestColorMask(int width = 256, int height = 256)
        {
            var texture = new Texture2D(width, height, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm,
                UnityEngine.Experimental.Rendering.TextureCreationFlags.None);

            var lut = VrsLut.CreateDefault();

            // Create a gradient pattern for testing
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float t = Mathf.Sqrt((x - width/2f) * (x - width/2f) + (y - height/2f) * (y - height/2f)) / (width/2f);

                    Color color;
                    if (t < 0.25f)
                        color = lut[ShadingRateFragmentSize.FragmentSize1x1]; // Red - highest quality
                    else if (t < 0.5f)
                        color = lut[ShadingRateFragmentSize.FragmentSize1x2]; // Yellow
                    else if (t < 0.75f)
                        color = lut[ShadingRateFragmentSize.FragmentSize2x2]; // Green
                    else
                        color = lut[ShadingRateFragmentSize.FragmentSize4x4]; // Blue - lowest quality

                    texture.SetPixel(x, y, color);
                }
            }

            texture.Apply();
            texture.name = "VRS_TestColorMask";

            Debug.Log($"[VulkanVRSDebug] Created test color mask: {width}x{height}");
            return texture;
        }
    }
}