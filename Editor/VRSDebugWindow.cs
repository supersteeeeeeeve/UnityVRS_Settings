using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using VRS;

namespace VRS.Editor
{
    public class VRSDebugWindow : EditorWindow
    {
        private Vector2 scrollPosition;
        private Texture2D testColorMask;
        private bool autoRefresh = false;
        private float refreshInterval = 1.0f;
        private double nextRefreshTime = 0;

        [MenuItem("Window/VRS/Debug Window")]
        public static void ShowWindow()
        {
            var window = GetWindow<VRSDebugWindow>("VRS Debug");
            window.minSize = new Vector2(400, 600);
        }

        private void OnEnable()
        {
            nextRefreshTime = EditorApplication.timeSinceStartup + refreshInterval;
        }

        private void OnDisable()
        {
            if (testColorMask != null)
            {
                DestroyImmediate(testColorMask);
            }
        }

        private void Update()
        {
            if (autoRefresh && EditorApplication.timeSinceStartup >= nextRefreshTime)
            {
                nextRefreshTime = EditorApplication.timeSinceStartup + refreshInterval;
                Repaint();
            }
        }

        private void OnGUI()
        {
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            // Title
            EditorGUILayout.LabelField("VRS Debug & Testing", EditorStyles.boldLabel);
            EditorGUILayout.Space(10);

            // Current Graphics API
            var currentAPI = SystemInfo.graphicsDeviceType;
            bool isVulkan = currentAPI == GraphicsDeviceType.Vulkan;

            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Current Status", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Graphics API: {currentAPI}", isVulkan ? EditorStyles.helpBox : EditorStyles.label);
            EditorGUILayout.LabelField($"GPU: {SystemInfo.graphicsDeviceName}");

            if (isVulkan)
            {
                EditorGUILayout.HelpBox("Running under VULKAN - Debug mode active", MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox($"Running under {currentAPI} - Switch to Vulkan for debugging", MessageType.Warning);
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // VRS Support Status
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("VRS Support", EditorStyles.boldLabel);

            bool computeShaders = SystemInfo.supportsComputeShaders;
            bool perImageTile = ShadingRateInfo.supportsPerImageTile;
            bool vrsInitialized = Vrs.IsInitialized();
            bool colorMaskConversion = Vrs.IsColorMaskTextureConversionSupported();
            bool supportsVRS = SystemInfo.supportsVariableRateShading;

            DrawStatusLine("Compute Shaders", computeShaders);
            DrawStatusLine("Per-Image Tile VRS", perImageTile);
            DrawStatusLine("VRS Initialized", vrsInitialized);
            DrawStatusLine("Color Mask Conversion", colorMaskConversion);
            DrawStatusLine("System Reports VRS", supportsVRS);

            EditorGUILayout.Space(5);

            var tileSize = ShadingRateInfo.imageTileSize;
            EditorGUILayout.LabelField($"Image Tile Size: {tileSize.x}x{tileSize.y}");

            var fragmentSizes = ShadingRateInfo.availableFragmentSizes;
            if (fragmentSizes != null && fragmentSizes.Length > 0)
            {
                EditorGUILayout.LabelField($"Fragment Sizes Available: {fragmentSizes.Length}");
            }
            else
            {
                EditorGUILayout.LabelField("Fragment Sizes: NONE", EditorStyles.helpBox);
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Debug Actions
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Debug Actions", EditorStyles.boldLabel);

            if (GUILayout.Button("Run Comprehensive VRS Check", GUILayout.Height(30)))
            {
                VulkanVRSDebug.CheckVulkanVRSCapabilities();
                Debug.Log("[VRS Debug] Comprehensive check completed - check console for results");
            }

            if (GUILayout.Button("Initialize VRS Resources"))
            {
                Vrs.InitializeResources();
                Debug.Log($"[VRS Debug] Initialization attempted - Success: {Vrs.IsInitialized()}");
            }

            if (isVulkan)
            {
                GUI.color = Color.yellow;
                if (GUILayout.Button("Force Enable VRS (AMD RDNA2)", GUILayout.Height(25)))
                {
                    bool success = VulkanVRSDebug.TryForceEnableVRS();
                    if (success)
                    {
                        EditorUtility.DisplayDialog("VRS Debug", "VRS force-enabled successfully!", "OK");
                    }
                    else
                    {
                        EditorUtility.DisplayDialog("VRS Debug", "Failed to force-enable VRS", "OK");
                    }
                }
                GUI.color = Color.white;
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Test Color Mask Generation
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Test Color Mask", EditorStyles.boldLabel);

            if (GUILayout.Button("Generate Test Color Mask"))
            {
                if (testColorMask != null)
                    DestroyImmediate(testColorMask);

                testColorMask = VulkanVRSDebug.CreateTestColorMask(256, 256);
            }

            if (testColorMask != null)
            {
                EditorGUILayout.LabelField("Test Pattern (Radial gradient):");
                var rect = GUILayoutUtility.GetRect(256, 256, GUILayout.Width(256), GUILayout.Height(256));
                GUI.DrawTexture(rect, testColorMask);

                EditorGUILayout.Space(5);
                EditorGUILayout.LabelField("Colors:", EditorStyles.miniBoldLabel);
                EditorGUILayout.LabelField("• Red: 1x1 (Full quality)");
                EditorGUILayout.LabelField("• Yellow: 1x2");
                EditorGUILayout.LabelField("• Green: 2x2");
                EditorGUILayout.LabelField("• Blue: 4x4 (Low quality)");

                if (GUILayout.Button("Save as Asset"))
                {
                    SaveTestColorMaskAsAsset();
                }
            }

            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Debug Logging Control
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Debug Logging", EditorStyles.boldLabel);

            bool previousLogsEnabled = VRSRendererFeature.EnableVerboseLogs;
            VRSRendererFeature.EnableVerboseLogs = EditorGUILayout.Toggle("Enable Verbose Logs", VRSRendererFeature.EnableVerboseLogs);

            if (previousLogsEnabled != VRSRendererFeature.EnableVerboseLogs)
            {
                if (VRSRendererFeature.EnableVerboseLogs)
                {
                    Debug.Log("[VRS Debug] Verbose logging ENABLED - VRS debug messages will now appear in console");
                }
                else
                {
                    Debug.Log("[VRS Debug] Verbose logging DISABLED - VRS debug messages are now silent (errors still show)");
                }
            }

            EditorGUILayout.HelpBox(
                "When enabled, VRS will log detailed information about:\n" +
                "• VRS initialization and support checks\n" +
                "• Vulkan-specific debugging\n" +
                "• Render pass execution\n" +
                "• Debug visualization status\n\n" +
                "Errors will always be shown regardless of this setting.",
                MessageType.Info
            );
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Auto Refresh
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.LabelField("Auto Refresh", EditorStyles.boldLabel);
            autoRefresh = EditorGUILayout.Toggle("Enable Auto Refresh", autoRefresh);
            if (autoRefresh)
            {
                refreshInterval = EditorGUILayout.Slider("Refresh Interval (s)", refreshInterval, 0.5f, 5f);
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(10);

            // Vulkan-specific warnings
            if (isVulkan && !perImageTile)
            {
                EditorGUILayout.BeginVertical("box");
                GUI.color = Color.yellow;
                EditorGUILayout.LabelField("⚠ VULKAN VRS ISSUE DETECTED", EditorStyles.boldLabel);
                GUI.color = Color.white;

                EditorGUILayout.HelpBox(
                    "VRS is not reported as supported under Vulkan, but your GPU should support it.\n\n" +
                    "Possible causes:\n" +
                    "• Unity's Vulkan implementation may not detect VRS extensions\n" +
                    "• Driver may need updating\n" +
                    "• VRS extensions not exposed to Unity\n\n" +
                    "Try the 'Force Enable VRS' button above if you have an AMD RDNA2 GPU.",
                    MessageType.Warning
                );

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndScrollView();
        }

        private void DrawStatusLine(string label, bool status)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(label, GUILayout.Width(150));

            GUI.color = status ? Color.green : Color.red;
            EditorGUILayout.LabelField(status ? "✓ SUPPORTED" : "✗ NOT SUPPORTED", EditorStyles.boldLabel);
            GUI.color = Color.white;

            EditorGUILayout.EndHorizontal();
        }

        private void SaveTestColorMaskAsAsset()
        {
            if (testColorMask == null) return;

            string path = EditorUtility.SaveFilePanelInProject(
                "Save Test Color Mask",
                "VRS_TestColorMask",
                "png",
                "Save the test color mask as a texture asset"
            );

            if (!string.IsNullOrEmpty(path))
            {
                byte[] bytes = testColorMask.EncodeToPNG();
                System.IO.File.WriteAllBytes(path, bytes);
                AssetDatabase.Refresh();

                // Configure the texture import settings
                TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = false; // VRS masks should be linear
                    importer.alphaSource = TextureImporterAlphaSource.FromInput;
                    importer.alphaIsTransparency = false;
                    importer.mipmapEnabled = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.filterMode = FilterMode.Point;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.SaveAndReimport();
                }

                Debug.Log($"[VRS Debug] Test color mask saved to: {path}");
                EditorUtility.DisplayDialog("Success", $"Test color mask saved to:\n{path}", "OK");
            }
        }
    }
}