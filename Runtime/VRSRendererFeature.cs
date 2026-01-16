using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Experimental.Rendering;

namespace VRS
{
    /// <summary>
    /// Variable Rate Shading Renderer Feature for Universal Render Pipeline
    /// </summary>
    public class VRSRendererFeature : ScriptableRendererFeature
    {
        [SerializeField]
        [Tooltip("When to inject the VRS pass in the rendering pipeline")]
        private RenderPassEvent m_InjectionPoint = RenderPassEvent.AfterRenderingPrePasses;

        [SerializeField]
        [Tooltip("Enable debug visualization of VRS pattern")]
        private bool m_DebugVisualization = false;

        [SerializeField]
        [Tooltip("Use simple debug shader for testing (red box in corner)")]
        private bool m_UseSimpleDebugShader = false;

        [SerializeField]
        [Tooltip("Heatmap Mode: Replace scene with VRS colors (not just overlay)")]
        private bool m_HeatmapMode = false;

        [SerializeField]
        [Tooltip("Size of debug overlay (0.0 - 1.0, where 0.5 = half screen)")]
        [Range(0.1f, 1.0f)]
        private float m_OverlaySize = 0.25f;

        public enum OverlayPosition
        {
            BottomRight,
            TopRight,
            TopLeft,
            BottomLeft
        }

        [SerializeField]
        [Tooltip("Position of debug overlay")]
        private OverlayPosition m_OverlayPosition = OverlayPosition.TopRight;

        private VRSGenerationPass m_VRSPass;
        private VRSDebugPass m_DebugPass;

        private static bool s_HasLoggedSupport = false;

        /// <summary>
        /// Enable/disable verbose debug logging (can be toggled from VRS Debug Window)
        /// </summary>
        public static bool EnableVerboseLogs = false;

        /// <summary>
        /// Check if VRS is supported on the current platform
        /// </summary>
        public static bool IsVRSSupported(bool logDetails = false)
        {
            bool computeShaders = SystemInfo.supportsComputeShaders;
            bool perImageTile = ShadingRateInfo.supportsPerImageTile;
            bool vrsInitialized = Vrs.IsInitialized();
            bool colorMaskConversion = Vrs.IsColorMaskTextureConversionSupported();

            // Additional Vulkan-specific checks
            bool isVulkan = SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan;
            string vulkanInfo = "";

            if (isVulkan)
            {
                // Check Vulkan-specific capabilities
                var graphicsFormat = ShadingRateInfo.graphicsFormat;
                var tileSize = ShadingRateInfo.imageTileSize;
                var fragmentSizes = ShadingRateInfo.availableFragmentSizes;

                vulkanInfo = $"\n  === VULKAN VRS DEBUG ===\n" +
                            $"  Graphics Format: {graphicsFormat}\n" +
                            $"  Tile Size Valid: {tileSize.x > 0 && tileSize.y > 0}\n" +
                            $"  Fragment Sizes Detail: {(fragmentSizes != null ? string.Join(", ", fragmentSizes) : "null")}\n" +
                            $"  SystemInfo.supportsVariableRateShading: {SystemInfo.supportsVariableRateShading}\n";

                // Extra Vulkan validation
                if (fragmentSizes != null && fragmentSizes.Length > 0)
                {
                    vulkanInfo += $"  Fragment Size Details:\n";
                    foreach (var size in fragmentSizes)
                    {
                        vulkanInfo += $"    - {size}\n";
                    }
                }
            }

            // Debug logging (only once or when explicitly requested)
            if (EnableVerboseLogs && logDetails && !s_HasLoggedSupport)
            {
                Debug.Log($"VRS Support Check:\n" +
                          $"  GPU: {SystemInfo.graphicsDeviceName}\n" +
                          $"  API: {SystemInfo.graphicsDeviceType}\n" +
                          $"  Compute Shaders: {computeShaders}\n" +
                          $"  Per-Image Tile Support: {perImageTile}\n" +
                          $"  VRS Initialized: {vrsInitialized}\n" +
                          $"  Color Mask Conversion: {colorMaskConversion}\n" +
                          $"  Image Tile Size: {ShadingRateInfo.imageTileSize}\n" +
                          $"  Available Fragment Sizes: {ShadingRateInfo.availableFragmentSizes?.Length ?? 0}" +
                          vulkanInfo);
                s_HasLoggedSupport = true;
            }

            return colorMaskConversion && perImageTile;
        }

        public override void Create()
        {
            // Initialize VRS resources FIRST
            Vrs.InitializeResources();

            // Vulkan-specific debugging
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
            {
                if (EnableVerboseLogs)
                {
                    VulkanVRSDebug.CheckVulkanVRSCapabilities();
                }

                // Try force-enable for AMD RDNA2 if needed
                if (!ShadingRateInfo.supportsPerImageTile &&
                    (SystemInfo.graphicsDeviceName.ToLower().Contains("rx 6") ||
                     SystemInfo.graphicsDeviceName.ToLower().Contains("radeon 6")))
                {
                    if (EnableVerboseLogs)
                        Debug.LogWarning("[VRS] AMD RDNA2 detected but VRS not reported - attempting force-enable...");
                    VulkanVRSDebug.TryForceEnableVRS();
                }
            }

            // Then check if supported (with detailed logging)
            if (!IsVRSSupported(logDetails: EnableVerboseLogs))
            {
                if (EnableVerboseLogs)
                    Debug.LogWarning("VRS Renderer Feature: Variable Rate Shading is not supported on this platform/hardware.");
                return;
            }

            if (EnableVerboseLogs)
                Debug.Log("VRS Renderer Feature: Variable Rate Shading is ACTIVE and supported!");

            m_VRSPass = new VRSGenerationPass();
            m_VRSPass.renderPassEvent = m_InjectionPoint;

            if (m_DebugVisualization)
            {
                m_DebugPass = new VRSDebugPass(m_VRSPass, m_UseSimpleDebugShader, m_HeatmapMode, m_OverlaySize, m_OverlayPosition);
                // Render AFTER everything else to ensure it's not overwritten
                m_DebugPass.renderPassEvent = RenderPassEvent.AfterRendering;
                if (EnableVerboseLogs)
                    Debug.Log($"[VRS Debug] Debug pass created - Heatmap: {m_HeatmapMode}, Size: {m_OverlaySize}, Position: {m_OverlayPosition}");
            }
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!IsVRSSupported() || m_VRSPass == null)
                return;

            // Get VRS volume component
            var vrsVolume = VolumeManager.instance.stack.GetComponent<VRSVolumeComponent>();
            if (vrsVolume == null || !vrsVolume.IsActive())
                return;

            renderer.EnqueuePass(m_VRSPass);

            // Debug visualization check - ONLY for Game/SceneView cameras, not for Reflection Probes, Previews, etc.
            bool isMainCamera = renderingData.cameraData.cameraType == CameraType.Game ||
                               renderingData.cameraData.cameraType == CameraType.SceneView;
            bool shouldEnqueueDebug = m_DebugVisualization && m_DebugPass != null && vrsVolume.debugVisualization.value && isMainCamera;

            if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
            {
                Debug.Log($"[VRS Vulkan] Debug Pass Check - Camera: {renderingData.cameraData.cameraType}, Feature: {m_DebugVisualization}, Pass: {m_DebugPass != null}, Volume: {vrsVolume.debugVisualization.value}, Should Enqueue: {shouldEnqueueDebug}");
            }

            if (shouldEnqueueDebug)
            {
                if (EnableVerboseLogs)
                    Debug.Log($"[VRS Vulkan] Enqueueing debug pass for {renderingData.cameraData.cameraType}!");
                renderer.EnqueuePass(m_DebugPass);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                m_VRSPass?.Dispose();
                m_DebugPass?.Dispose();
                Vrs.DisposeResources();
            }
        }

        /// <summary>
        /// VRS Generation Render Pass
        /// </summary>
        class VRSGenerationPass : ScriptableRenderPass
        {
            private const string k_PassName = "Variable Rate Shading Generation";
            private ProfilingSampler m_ProfilingSampler;

            private RTHandle m_SRI;
            private RTHandle m_TempColorMask;
            private Texture2D m_GeneratedColorMask;
            private VRSQuality m_LastQuality = VRSQuality.Off;
            private Material m_DistanceBasedMaterial;

            public VRSGenerationPass()
            {
                m_ProfilingSampler = new ProfilingSampler(k_PassName);

                // Load distance-based shader
                Shader distanceShader = Shader.Find("Hidden/VRS/DistanceBased");
                if (distanceShader != null)
                {
                    m_DistanceBasedMaterial = new Material(distanceShader);
                }
            }

            // RenderGraph API (Unity 6+)
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var vrsVolume = VolumeManager.instance.stack.GetComponent<VRSVolumeComponent>();
                if (vrsVolume == null || !vrsVolume.IsActive())
                {
                    if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
                        Debug.LogWarning("[VRS Vulkan] VRSGenerationPass skipped - Volume not active");
                    return;
                }

                // Get camera descriptor
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                var descriptor = cameraData.cameraTargetDescriptor;
                var tileSize = ShadingRateInfo.imageTileSize;

                // Vulkan debug logging
                if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
                {
                    Debug.Log($"[VRS Vulkan] RecordRenderGraph called - Tile Size: {tileSize}, Descriptor: {descriptor.width}x{descriptor.height}");
                }

                int sriWidth = Mathf.CeilToInt(descriptor.width / (float)tileSize.x);
                int sriHeight = Mathf.CeilToInt(descriptor.height / (float)tileSize.y);

                // Allocate or reuse SRI RTHandle
                if (m_SRI == null || m_SRI.rt == null || m_SRI.rt.width != sriWidth || m_SRI.rt.height != sriHeight)
                {
                    m_SRI?.Release();
                    m_SRI = RTHandles.Alloc(
                        sriWidth,
                        sriHeight,
                        slices: 1,
                        depthBufferBits: DepthBits.None,
                        colorFormat: ShadingRateInfo.graphicsFormat,
                        dimension: TextureDimension.Tex2D,
                        enableRandomWrite: true,
                        useMipMap: false,
                        name: "_ShadingRateImage"
                    );
                }

                Texture colorMask = null;

                // Determine color mask based on VRS mode
                switch (vrsVolume.mode.value)
                {
                    case VRSMode.Uniform:
                        if (m_GeneratedColorMask == null || m_LastQuality != vrsVolume.quality.value)
                        {
                            CreateColorMaskForQuality(vrsVolume.quality.value);
                            m_LastQuality = vrsVolume.quality.value;
                        }
                        colorMask = m_GeneratedColorMask;
                        break;

                    case VRSMode.DistanceBased:
                        // Generate distance-based color mask via shader
                        colorMask = GenerateDistanceBasedColorMask(renderGraph, frameData, descriptor);
                        break;

                    case VRSMode.ColorMask:
                        colorMask = vrsVolume.colorMask.value;
                        break;
                }

                if (colorMask == null)
                    return;

                // Vulkan: Log before conversion
                if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
                {
                    Debug.Log($"[VRS Vulkan] Converting color mask to SRI - ColorMask: {colorMask}, SRI: {m_SRI.rt?.name}");
                }

                // Import textures into RenderGraph
                TextureHandle colorMaskHandle = renderGraph.ImportTexture(RTHandles.Alloc(colorMask));
                TextureHandle sriHandle = renderGraph.ImportShadingRateImageTexture(m_SRI);

                // Use RenderGraph-native VRS conversion
                Vrs.ColorMaskTextureToShadingRateImage(renderGraph, sriHandle, colorMaskHandle, colorMask.dimension, yFlip: true);

                // Vulkan: Log after conversion
                if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
                {
                    Debug.Log($"[VRS Vulkan] VRS conversion dispatched successfully");
                }
            }

            private Texture GenerateDistanceBasedColorMask(RenderGraph renderGraph, ContextContainer frameData, RenderTextureDescriptor descriptor)
            {
                if (m_DistanceBasedMaterial == null)
                    return null;

                var vrsVolume = VolumeManager.instance.stack.GetComponent<VRSVolumeComponent>();
                if (vrsVolume == null)
                    return null;

                // Allocate temp RT for distance-based color mask
                if (m_TempColorMask == null || m_TempColorMask.rt == null ||
                    m_TempColorMask.rt.width != descriptor.width || m_TempColorMask.rt.height != descriptor.height)
                {
                    m_TempColorMask?.Release();
                    m_TempColorMask = RTHandles.Alloc(
                        descriptor.width,
                        descriptor.height,
                        colorFormat: GraphicsFormat.R8G8B8A8_UNorm,
                        dimension: TextureDimension.Tex2D,
                        useMipMap: false,
                        name: "_VRSDistanceColorMask"
                    );
                }

                // Set shader parameters
                m_DistanceBasedMaterial.SetFloat("_Distance1", vrsVolume.distanceQuality1.value);
                m_DistanceBasedMaterial.SetFloat("_Distance2", vrsVolume.distanceQuality2.value);
                m_DistanceBasedMaterial.SetFloat("_Distance3", vrsVolume.distanceQuality3.value);
                m_DistanceBasedMaterial.SetFloat("_Distance4", vrsVolume.distanceQuality4.value);

                // Manual blit pass using RenderGraph
                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();

                using (var builder = renderGraph.AddRasterRenderPass<DistanceBasedPassData>("VRS Distance-Based Generation", out var passData))
                {
                    passData.material = m_DistanceBasedMaterial;
                    passData.depthTexture = resourceData.cameraDepthTexture;
                    passData.colorMaskHandle = renderGraph.ImportTexture(m_TempColorMask);

                    builder.UseTexture(passData.depthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(passData.colorMaskHandle, 0, AccessFlags.Write);
                    builder.AllowPassCulling(false);

                    builder.SetRenderFunc((DistanceBasedPassData data, RasterGraphContext context) =>
                    {
                        Blitter.BlitTexture(context.cmd, data.depthTexture, new Vector4(1, 1, 0, 0), data.material, 0);
                    });
                }

                return m_TempColorMask;
            }

            private class DistanceBasedPassData
            {
                public Material material;
                public TextureHandle depthTexture;
                public TextureHandle colorMaskHandle;
            }

            [System.Obsolete]
            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                var descriptor = renderingData.cameraData.cameraTargetDescriptor;

                // Get tile size from ShadingRateInfo
                var tileSize = ShadingRateInfo.imageTileSize;

                // Calculate VRS image size
                int sriWidth = Mathf.CeilToInt(descriptor.width / (float)tileSize.x);
                int sriHeight = Mathf.CeilToInt(descriptor.height / (float)tileSize.y);

                // Allocate or reuse SRI (Shading Rate Image)
                if (m_SRI == null || m_SRI.rt == null || m_SRI.rt.width != sriWidth || m_SRI.rt.height != sriHeight)
                {
                    m_SRI?.Release();

                    // Create RTHandle with proper format and UAV support
                    m_SRI = RTHandles.Alloc(
                        sriWidth,
                        sriHeight,
                        slices: 1,
                        depthBufferBits: DepthBits.None,
                        colorFormat: ShadingRateInfo.graphicsFormat,
                        dimension: TextureDimension.Tex2D,
                        enableRandomWrite: true,  // UAV support for compute shader
                        useMipMap: false,
                        name: "_ShadingRateImage"
                    );
                }
            }

            [System.Obsolete]
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                var vrsVolume = VolumeManager.instance.stack.GetComponent<VRSVolumeComponent>();
                if (vrsVolume == null || !vrsVolume.IsActive())
                    return;

                CommandBuffer cmd = CommandBufferPool.Get(k_PassName);

                using (new ProfilingScope(cmd, m_ProfilingSampler))
                {
                    Texture colorMask = vrsVolume.colorMask.value;

                    // If no custom color mask, generate one from quality setting
                    if (colorMask == null)
                    {
                        if (m_GeneratedColorMask == null || m_LastQuality != vrsVolume.quality.value)
                        {
                            CreateColorMaskForQuality(vrsVolume.quality.value);
                            m_LastQuality = vrsVolume.quality.value;
                        }
                        colorMask = m_GeneratedColorMask;
                    }

                    // Convert color mask to shading rate image
                    if (colorMask != null && m_SRI != null)
                    {
                        Vrs.ColorMaskTextureToShadingRateImageDispatch(cmd, m_SRI, colorMask, yFlip: true);
                    }
                }

                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            private void CreateColorMaskForQuality(VRSQuality quality)
            {
                if (m_GeneratedColorMask == null)
                {
                    // Create readable texture without DontUploadUponCreate flag
                    m_GeneratedColorMask = new Texture2D(1, 1, GraphicsFormat.R8G8B8A8_UNorm,
                        TextureCreationFlags.None);  // Removed DontUploadUponCreate to make it readable
                }

                var lut = VrsLut.CreateDefault();
                ShadingRateFragmentSize fragmentSize = ShadingRateFragmentSize.FragmentSize1x1;

                switch (quality)
                {
                    case VRSQuality.Off:
                        fragmentSize = ShadingRateFragmentSize.FragmentSize1x1;
                        break;
                    case VRSQuality.Conservative:
                        fragmentSize = ShadingRateFragmentSize.FragmentSize1x2;
                        break;
                    case VRSQuality.Balanced:
                        fragmentSize = ShadingRateFragmentSize.FragmentSize2x1;
                        break;
                    case VRSQuality.Performance:
                        fragmentSize = ShadingRateFragmentSize.FragmentSize2x2;
                        break;
                    case VRSQuality.UltraPerformance:
                        fragmentSize = ShadingRateFragmentSize.FragmentSize4x4;
                        break;
                }

                m_GeneratedColorMask.SetPixel(0, 0, lut[fragmentSize]);
                m_GeneratedColorMask.Apply(false, false);  // Don't make read-only
            }

            public override void OnCameraCleanup(CommandBuffer cmd)
            {
                // Resources are reused between frames
            }

            /// <summary>
            /// Get the current color mask texture being used (for debug visualization)
            /// </summary>
            public Texture GetCurrentColorMask()
            {
                // Return temp color mask if using distance-based, otherwise generated mask
                if (m_TempColorMask != null && m_TempColorMask.rt != null)
                    return m_TempColorMask;

                return m_GeneratedColorMask;
            }

            /// <summary>
            /// Get the Shading Rate Image (SRI) for heatmap visualization
            /// </summary>
            public RTHandle GetShadingRateImage()
            {
                return m_SRI;
            }

            public void Dispose()
            {
                m_SRI?.Release();
                m_TempColorMask?.Release();

                // Use DestroyImmediate in edit mode, Destroy in play mode
                if (m_GeneratedColorMask != null)
                {
                    if (Application.isPlaying)
                        Object.Destroy(m_GeneratedColorMask);
                    else
                        Object.DestroyImmediate(m_GeneratedColorMask);
                }

                if (m_DistanceBasedMaterial != null)
                {
                    if (Application.isPlaying)
                        Object.Destroy(m_DistanceBasedMaterial);
                    else
                        Object.DestroyImmediate(m_DistanceBasedMaterial);
                }
            }
        }

        /// <summary>
        /// VRS Debug Visualization Pass
        /// </summary>
        class VRSDebugPass : ScriptableRenderPass
        {
            private const string k_PassName = "VRS Debug Visualization";
            private ProfilingSampler m_ProfilingSampler;
            private Material m_DebugMaterial;
            private Material m_CopyMaterial; // Simple copy material for heatmap
            private RTHandle m_DebugColorMask;
            private RTHandle m_CachedDebugTextureHandle;
            private VRSGenerationPass m_VRSGenPass;
            private bool m_HeatmapMode;
            private float m_OverlaySize;
            private OverlayPosition m_OverlayPosition;

            private class DebugPassData
            {
                public TextureHandle debugTexture;
                public TextureHandle cameraColor;
                public TextureHandle sceneColorCopy; // Temp copy for heatmap blending
                public Material debugMaterial;
                public Material copyMaterial; // For copying camera color
                public float overlaySize;
                public int overlayPosition; // 0=BottomRight, 1=TopRight, 2=TopLeft, 3=BottomLeft
                public bool isHeatmapMode;
            }

            public VRSDebugPass(VRSGenerationPass vrsGenPass, bool useSimpleShader = false, bool heatmapMode = false, float overlaySize = 0.25f, OverlayPosition overlayPosition = OverlayPosition.TopRight)
            {
                m_ProfilingSampler = new ProfilingSampler(k_PassName);
                m_VRSGenPass = vrsGenPass;
                m_HeatmapMode = heatmapMode;
                m_OverlaySize = overlaySize;
                m_OverlayPosition = overlayPosition;

                // Load debug visualization shader
                string shaderName = useSimpleShader ? "DebugVRSSimple" : "DebugVRS";
                Shader debugShader = Shader.Find(shaderName);

                if (debugShader != null)
                {
                    m_DebugMaterial = new Material(debugShader);
                    if (EnableVerboseLogs)
                        Debug.Log($"[VRS Debug] Using shader: {shaderName}, Heatmap Mode: {heatmapMode}, Overlay Size: {overlaySize}, Position: {overlayPosition}");
                }
                else
                {
                    Debug.LogError($"[VRS Debug] Could not find shader: {shaderName}");
                }

                // Create simple copy material for heatmap temp texture copy
                if (heatmapMode)
                {
                    Shader blitShader = Shader.Find("Hidden/Universal Render Pipeline/Blit");
                    if (blitShader != null)
                    {
                        m_CopyMaterial = new Material(blitShader);
                    }
                }
            }

            // RenderGraph API (Unity 6+)
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                // Safety checks
                if (m_DebugMaterial == null)
                {
                    Debug.LogError("[VRS Debug] Debug material is null!");
                    return;
                }

                var vrsVolume = VolumeManager.instance.stack.GetComponent<VRSVolumeComponent>();
                if (vrsVolume == null || !vrsVolume.debugVisualization.value)
                {
                    if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan && vrsVolume != null)
                        Debug.LogWarning($"[VRS Vulkan] Debug pass skipped - debugViz: {vrsVolume.debugVisualization.value}");
                    return;
                }

                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
                var descriptor = cameraData.cameraTargetDescriptor;

                // Log camera info
                if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
                {
                    string cameraName = cameraData.camera != null ? cameraData.camera.name : "Unknown";
                    Debug.Log($"[VRS Vulkan] Debug pass for camera: {cameraName}, CameraType: {cameraData.cameraType}");
                }

                // Get the color mask texture
                // For heatmap mode, we need a fullscreen color mask to show VRS distribution
                Texture debugTexture = m_VRSGenPass.GetCurrentColorMask();

                if (debugTexture == null)
                {
                    if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
                    {
                        string cameraName = cameraData.camera != null ? cameraData.camera.name : "Unknown";
                        Debug.LogWarning($"[VRS Vulkan] Debug texture is null for camera '{cameraName}' - skipping debug pass");
                    }
                    return;
                }

                // Check if we have a fullscreen color mask for proper heatmap visualization
                bool hasFullscreenMask = debugTexture.width > 1 && debugTexture.height > 1;

                if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
                {
                    Debug.Log($"[VRS Vulkan] Debug visualization - Mode: {(m_HeatmapMode ? "Heatmap" : "Overlay")}, Texture: {debugTexture.name}, Size: {debugTexture.width}x{debugTexture.height}, Fullscreen: {hasFullscreenMask}");
                }

                // Warn if heatmap mode is active but we only have a 1x1 uniform color mask
                if (EnableVerboseLogs && m_HeatmapMode && !hasFullscreenMask)
                {
                    Debug.LogWarning("[VRS Debug] Heatmap mode active but VRS is using Uniform mode (1x1 color mask). " +
                                   "For proper heatmap visualization, switch VRS mode to 'Distance Based' or provide a 'Color Mask' texture in the VRS Volume Component.");
                }

                // Create RTHandle wrapper for the debug texture
                RTHandle debugRTHandle = null;
                if (debugTexture is RenderTexture rt)
                {
                    debugRTHandle = RTHandles.Alloc(rt);
                }
                else
                {
                    debugRTHandle = RTHandles.Alloc(debugTexture);
                }

                try
                {
                    // For heatmap mode: Create a temporary copy of the camera color to read from
                    TextureHandle sceneColorCopy = TextureHandle.nullHandle;
                    if (m_HeatmapMode)
                    {
                        // Create temp texture descriptor matching camera color
                        var tempDesc = new TextureDesc(descriptor.width, descriptor.height)
                        {
                            name = "VRS_SceneColorCopy",
                            colorFormat = descriptor.graphicsFormat,
                            depthBufferBits = DepthBits.None,
                            clearBuffer = false,
                            enableRandomWrite = false,
                            useMipMap = false,
                            dimension = TextureDimension.Tex2D
                        };

                        sceneColorCopy = renderGraph.CreateTexture(tempDesc);

                        // First pass: Copy cameraColor to temp
                        using (var copyBuilder = renderGraph.AddRasterRenderPass<DebugPassData>("VRS Copy Scene Color", out var copyData, m_ProfilingSampler))
                        {
                            copyData.cameraColor = resourceData.activeColorTexture;
                            copyData.sceneColorCopy = sceneColorCopy;
                            copyData.debugTexture = TextureHandle.nullHandle;
                            copyData.debugMaterial = null;
                            copyData.copyMaterial = m_CopyMaterial;
                            copyData.overlaySize = 0;
                            copyData.overlayPosition = 0;
                            copyData.isHeatmapMode = false;

                            copyBuilder.UseTexture(copyData.cameraColor, AccessFlags.Read);
                            copyBuilder.SetRenderAttachment(copyData.sceneColorCopy, 0, AccessFlags.Write);
                            copyBuilder.AllowPassCulling(false);
                            copyBuilder.AllowGlobalStateModification(true);

                            copyBuilder.SetRenderFunc((DebugPassData data, RasterGraphContext context) =>
                            {
                                // Set source texture as global for Blitter to read
                                context.cmd.SetGlobalTexture(Shader.PropertyToID("_BlitTexture"), data.cameraColor);

                                // Simple fullscreen copy blit using copy material
                                Blitter.BlitTexture(context.cmd, new Vector4(1, 1, 0, 0), data.copyMaterial, 0);
                            });
                        }
                    }

                    // Main debug pass
                    using (var builder = renderGraph.AddRasterRenderPass<DebugPassData>(k_PassName, out var passData, m_ProfilingSampler))
                    {
                        passData.debugTexture = renderGraph.ImportTexture(debugRTHandle);
                        passData.cameraColor = resourceData.activeColorTexture;
                        passData.sceneColorCopy = sceneColorCopy;
                        passData.debugMaterial = m_DebugMaterial;
                        passData.copyMaterial = m_CopyMaterial;
                        passData.overlaySize = m_OverlaySize;
                        passData.overlayPosition = (int)m_OverlayPosition;
                        passData.isHeatmapMode = m_HeatmapMode;

                        builder.UseTexture(passData.debugTexture, AccessFlags.Read);

                        // For heatmap mode: Read from the temp copy
                        if (m_HeatmapMode)
                        {
                            builder.UseTexture(passData.sceneColorCopy, AccessFlags.Read);
                        }

                        // Write to camera color
                        builder.SetRenderAttachment(passData.cameraColor, 0, AccessFlags.Write);
                        builder.AllowPassCulling(false);
                        builder.AllowGlobalStateModification(true);  // Allow setting shader globals

                        builder.SetRenderFunc((DebugPassData data, RasterGraphContext context) =>
                        {
                            try
                            {
                                if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
                                {
                                    Debug.Log($"[VRS Vulkan] Debug Render Func executing - Material: {data.debugMaterial?.name}");
                                }

                                if (data.debugMaterial == null)
                                {
                                    Debug.LogError("[VRS Debug] Material is null in render func!");
                                    return;
                                }

                                // Set heatmap mode parameter
                                if (data.isHeatmapMode)
                                {
                                    data.debugMaterial.EnableKeyword("_HEATMAP_MODE");
                                    context.cmd.SetGlobalFloat("_VRSHeatmapMode", 1.0f);

                                    // IMPORTANT: Set scene color COPY as readable texture for heatmap blending
                                    // We read from the copy and write to the original cameraColor
                                    context.cmd.SetGlobalTexture("_SceneColorTexture", data.sceneColorCopy);
                                }
                                else
                                {
                                    data.debugMaterial.DisableKeyword("_HEATMAP_MODE");
                                    context.cmd.SetGlobalFloat("_VRSHeatmapMode", 0.0f);
                                }

                                // Set overlay position and size parameters
                                context.cmd.SetGlobalFloat("_VRSOverlaySize", data.overlaySize);
                                context.cmd.SetGlobalInt("_VRSOverlayPosition", data.overlayPosition);

                                // Use Blitter for standard fullscreen blit
                                // The RenderAttachment should already be set from builder.SetRenderAttachment
                                Blitter.BlitTexture(
                                    context.cmd,
                                    new Vector4(1, 1, 0, 0),  // scale and offset
                                    data.debugMaterial,
                                    0  // pass index
                                );

                                if (EnableVerboseLogs && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Vulkan)
                                {
                                    Debug.Log("[VRS Vulkan] Debug draw executed");
                                }
                            }
                            catch (System.Exception e)
                            {
                                Debug.LogError($"[VRS Debug] Exception in render func: {e.Message}\n{e.StackTrace}");
                            }
                        });
                    }
                }
                catch (System.Exception e)
                {
                    Debug.LogError($"[VRS Debug] Exception in RecordRenderGraph: {e.Message}\n{e.StackTrace}");
                }
            }

            [System.Obsolete]
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                var vrsVolume = VolumeManager.instance.stack.GetComponent<VRSVolumeComponent>();
                if (vrsVolume == null || !vrsVolume.debugVisualization.value || m_DebugMaterial == null)
                    return;

                // Get the color mask texture being used for VRS
                Texture debugTexture = m_VRSGenPass.GetCurrentColorMask();
                if (debugTexture == null)
                    return;

                CommandBuffer cmd = CommandBufferPool.Get(k_PassName);

                using (new ProfilingScope(cmd, m_ProfilingSampler))
                {
                    // Set the debug texture
                    m_DebugMaterial.SetTexture("_BlitTexture", debugTexture);

                    // Blit debug overlay (bottom-right corner visualization)
                    Blitter.BlitTexture(cmd, Vector2.one, m_DebugMaterial, 0);
                }

                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            public void Dispose()
            {
                m_DebugColorMask?.Release();

                // Use DestroyImmediate in edit mode, Destroy in play mode
                if (m_DebugMaterial != null)
                {
                    if (Application.isPlaying)
                        Object.Destroy(m_DebugMaterial);
                    else
                        Object.DestroyImmediate(m_DebugMaterial);
                }

                if (m_CopyMaterial != null)
                {
                    if (Application.isPlaying)
                        Object.Destroy(m_CopyMaterial);
                    else
                        Object.DestroyImmediate(m_CopyMaterial);
                }
            }
        }
    }
}
