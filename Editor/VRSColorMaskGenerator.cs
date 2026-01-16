using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using System.IO;

namespace VRS.Editor
{
    /// <summary>
    /// Editor window for generating VRS color mask textures
    /// </summary>
    public class VRSColorMaskGenerator : EditorWindow
    {
        private enum PatternType
        {
            Uniform,
            RadialFoveated,
            HorizontalBands,
            VerticalBands,
            Checkerboard
        }

        // Pattern settings
        private PatternType patternType = PatternType.RadialFoveated;
        private int textureSize = 512;
        private VRSQuality uniformQuality = VRSQuality.Balanced;

        // Radial/Foveated settings
        private float centerRadius = 0.2f;
        private float midRadius = 0.4f;
        private float outerRadius = 0.7f;

        // Band settings
        private int bandCount = 4;

        // Preview
        private Texture2D previewTexture;
        private Vector2 scrollPosition;

        // VRS LUT Colors (exact values from VrsLut.cs)
        private static readonly Color[] VRS_COLORS = new Color[]
        {
            Color.red,                              // 1x1 - Highest quality
            Color.yellow,                           // 1x2
            Color.white,                            // 2x1
            Color.green,                            // 2x2
            new Color(0.75f, 0.75f, 0.00f, 1),     // 1x4
            new Color(0.00f, 0.75f, 0.55f, 1),     // 4x1
            new Color(0.50f, 0.00f, 0.50f, 1),     // 2x4
            Color.grey,                             // 4x2
            Color.blue                              // 4x4 - Lowest quality
        };

        [MenuItem("Tools/VRS/Color Mask Generator")]
        public static void ShowWindow()
        {
            var window = GetWindow<VRSColorMaskGenerator>("VRS Color Mask Generator");
            window.minSize = new Vector2(400, 600);
            window.Show();
        }

        private void OnEnable()
        {
            GeneratePreview();
        }

        private void OnDisable()
        {
            if (previewTexture != null)
            {
                DestroyImmediate(previewTexture);
            }
        }

        private void OnGUI()
        {
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("VRS Color Mask Generator", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Generate color mask textures for Variable Rate Shading.\n\n" +
                "Colors map to shading rates:\n" +
                "• Red (1x1) = Highest quality\n" +
                "• Yellow (1x2) = High quality\n" +
                "• Green (2x2) = Medium quality\n" +
                "• Blue (4x4) = Lowest quality",
                MessageType.Info
            );

            EditorGUILayout.Space(10);

            // General settings
            EditorGUILayout.LabelField("General Settings", EditorStyles.boldLabel);
            textureSize = EditorGUILayout.IntPopup("Texture Size", textureSize,
                new string[] { "128x128", "256x256", "512x512", "1024x1024", "2048x2048" },
                new int[] { 128, 256, 512, 1024, 2048 });

            EditorGUI.BeginChangeCheck();
            patternType = (PatternType)EditorGUILayout.EnumPopup("Pattern Type", patternType);

            EditorGUILayout.Space(10);

            // Pattern-specific settings
            EditorGUILayout.LabelField("Pattern Settings", EditorStyles.boldLabel);

            switch (patternType)
            {
                case PatternType.Uniform:
                    uniformQuality = (VRSQuality)EditorGUILayout.EnumPopup("Quality", uniformQuality);
                    break;

                case PatternType.RadialFoveated:
                    EditorGUILayout.HelpBox("Foveated rendering: High quality at center, lower quality at edges", MessageType.None);
                    centerRadius = EditorGUILayout.Slider("Center Radius (1x1)", centerRadius, 0.0f, 1.0f);
                    midRadius = EditorGUILayout.Slider("Mid Radius (1x2)", midRadius, centerRadius, 1.0f);
                    outerRadius = EditorGUILayout.Slider("Outer Radius (2x2)", outerRadius, midRadius, 1.0f);
                    EditorGUILayout.LabelField("Beyond outer radius: 4x4 (Blue)");
                    break;

                case PatternType.HorizontalBands:
                case PatternType.VerticalBands:
                    bandCount = EditorGUILayout.IntSlider("Number of Bands", bandCount, 2, 8);
                    break;

                case PatternType.Checkerboard:
                    EditorGUILayout.HelpBox("Alternating 1x1 (Red) and 2x2 (Green) pattern", MessageType.None);
                    break;
            }

            if (EditorGUI.EndChangeCheck())
            {
                GeneratePreview();
            }

            EditorGUILayout.Space(10);

            // Preview
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);
            if (previewTexture != null)
            {
                float previewSize = Mathf.Min(position.width - 40, 400);
                Rect previewRect = GUILayoutUtility.GetRect(previewSize, previewSize);
                EditorGUI.DrawPreviewTexture(previewRect, previewTexture, null, ScaleMode.ScaleToFit);
            }

            EditorGUILayout.Space(10);

            // Export
            EditorGUILayout.LabelField("Export", EditorStyles.boldLabel);
            if (GUILayout.Button("Generate and Save Texture", GUILayout.Height(30)))
            {
                SaveTexture();
            }

            EditorGUILayout.EndScrollView();
        }

        private void GeneratePreview()
        {
            if (previewTexture != null)
            {
                DestroyImmediate(previewTexture);
            }

            previewTexture = GenerateTexture(textureSize);
        }

        private Texture2D GenerateTexture(int size)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int index = y * size + x;
                    pixels[index] = GetColorForPosition(x, y, size);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            texture.filterMode = FilterMode.Point; // No interpolation!

            return texture;
        }

        private Color GetColorForPosition(int x, int y, int size)
        {
            float u = x / (float)size;
            float v = y / (float)size;

            switch (patternType)
            {
                case PatternType.Uniform:
                    return GetVRSColor(uniformQuality);

                case PatternType.RadialFoveated:
                    return GetRadialColor(u, v);

                case PatternType.HorizontalBands:
                    return GetBandColor(v, bandCount);

                case PatternType.VerticalBands:
                    return GetBandColor(u, bandCount);

                case PatternType.Checkerboard:
                    bool isEven = ((x / 64) + (y / 64)) % 2 == 0;
                    return isEven ? VRS_COLORS[0] : VRS_COLORS[3]; // Red or Green

                default:
                    return Color.red;
            }
        }

        private Color GetRadialColor(float u, float v)
        {
            // Calculate distance from center
            float dx = u - 0.5f;
            float dy = v - 0.5f;
            float distance = Mathf.Sqrt(dx * dx + dy * dy) * 2.0f; // 0-1 range

            if (distance < centerRadius)
                return VRS_COLORS[0]; // 1x1 Red
            else if (distance < midRadius)
                return VRS_COLORS[1]; // 1x2 Yellow
            else if (distance < outerRadius)
                return VRS_COLORS[3]; // 2x2 Green
            else
                return VRS_COLORS[8]; // 4x4 Blue
        }

        private Color GetBandColor(float t, int bands)
        {
            int bandIndex = Mathf.FloorToInt(t * bands);
            bandIndex = Mathf.Clamp(bandIndex, 0, bands - 1);

            // Map band index to VRS quality
            float normalizedIndex = bandIndex / (float)(bands - 1);
            int qualityIndex = Mathf.RoundToInt(normalizedIndex * 4); // 0-4 for VRSQuality

            return GetVRSColor((VRSQuality)qualityIndex);
        }

        private Color GetVRSColor(VRSQuality quality)
        {
            switch (quality)
            {
                case VRSQuality.Off:
                    return VRS_COLORS[0]; // 1x1 Red
                case VRSQuality.Conservative:
                    return VRS_COLORS[1]; // 1x2 Yellow
                case VRSQuality.Balanced:
                    return VRS_COLORS[2]; // 2x1 White
                case VRSQuality.Performance:
                    return VRS_COLORS[3]; // 2x2 Green
                case VRSQuality.UltraPerformance:
                    return VRS_COLORS[8]; // 4x4 Blue
                default:
                    return VRS_COLORS[0];
            }
        }

        private void SaveTexture()
        {
            string defaultName = $"VRS_ColorMask_{patternType}_{textureSize}x{textureSize}";
            string path = EditorUtility.SaveFilePanelInProject(
                "Save VRS Color Mask",
                defaultName,
                "png",
                "Choose where to save the VRS color mask texture",
                "Assets/VRS"
            );

            if (string.IsNullOrEmpty(path))
                return;

            // Generate final texture
            Texture2D finalTexture = GenerateTexture(textureSize);
            byte[] pngData = finalTexture.EncodeToPNG();

            File.WriteAllBytes(path, pngData);
            AssetDatabase.Refresh();

            // Configure texture import settings
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = false; // Linear color space!
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Point; // No interpolation!
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.mipmapEnabled = false;
                importer.maxTextureSize = textureSize;
                importer.npotScale = TextureImporterNPOTScale.None;

                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }

            DestroyImmediate(finalTexture);

            EditorUtility.DisplayDialog(
                "VRS Color Mask Saved",
                $"Texture saved to:\n{path}\n\n" +
                "Import settings automatically configured:\n" +
                "• Linear color space (sRGB: OFF)\n" +
                "• No compression\n" +
                "• Point filtering (no interpolation)\n" +
                "• No mipmaps",
                "OK"
            );

            // Select the created asset
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            EditorGUIUtility.PingObject(Selection.activeObject);
        }
    }
}
