using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace VRS
{
    /// <summary>
    /// Variable Rate Shading quality modes
    /// </summary>
    public enum VRSQuality
    {
        /// <summary>VRS disabled - full resolution (1x1)</summary>
        Off = 0,
        /// <summary>Conservative - 1x2 shading rate (half vertical resolution)</summary>
        Conservative = 1,
        /// <summary>Balanced - 2x1 shading rate (half horizontal resolution)</summary>
        Balanced = 2,
        /// <summary>Performance - 2x2 shading rate (quarter resolution)</summary>
        Performance = 3,
        /// <summary>Ultra Performance - 4x4 shading rate (1/16 resolution)</summary>
        UltraPerformance = 4,
    }

    /// <summary>
    /// VRS Mode - how to determine shading rates
    /// </summary>
    public enum VRSMode
    {
        /// <summary>Uniform quality across entire screen</summary>
        Uniform = 0,
        /// <summary>Quality based on distance from camera</summary>
        DistanceBased = 1,
        /// <summary>Use custom color mask texture</summary>
        ColorMask = 2,
    }

    /// <summary>
    /// Variable Rate Shading Volume Component for URP
    /// </summary>
    [Serializable, VolumeComponentMenu("Rendering/Variable Rate Shading")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public class VRSVolumeComponent : VolumeComponent, IPostProcessComponent
    {
        // === Main Settings ===
        /// <summary>
        /// Enable/Disable VRS entirely
        /// </summary>
        [Tooltip("Enable or disable Variable Rate Shading entirely.")]
        public BoolParameter enabled = new BoolParameter(false);

        /// <summary>
        /// VRS mode - determines how shading rates are calculated
        /// </summary>
        [Tooltip("How to determine shading rates: Uniform, Distance-Based, or Custom Color Mask.")]
        public VRSModeParameter mode = new VRSModeParameter(VRSMode.Uniform);

        // === Uniform Mode Settings ===
        /// <summary>
        /// VRS quality/performance mode (for Uniform mode)
        /// </summary>
        [Tooltip("VRS quality mode. Higher performance = lower visual quality but better frame rate.")]
        public VRSQualityParameter quality = new VRSQualityParameter(VRSQuality.Off);

        // === Distance-Based Mode Settings ===
        /// <summary>
        /// Distance threshold for highest quality (1x1)
        /// </summary>
        [Tooltip("Objects closer than this distance use highest quality (1x1).")]
        public ClampedFloatParameter distanceQuality1 = new ClampedFloatParameter(10f, 0f, 1000f);

        /// <summary>
        /// Distance threshold for high quality (1x2)
        /// </summary>
        [Tooltip("Objects between distanceQuality1 and this use high quality (1x2).")]
        public ClampedFloatParameter distanceQuality2 = new ClampedFloatParameter(25f, 0f, 1000f);

        /// <summary>
        /// Distance threshold for medium quality (2x2)
        /// </summary>
        [Tooltip("Objects between distanceQuality2 and this use medium quality (2x2).")]
        public ClampedFloatParameter distanceQuality3 = new ClampedFloatParameter(50f, 0f, 1000f);

        /// <summary>
        /// Distance threshold for low quality (4x4)
        /// </summary>
        [Tooltip("Objects beyond this distance use lowest quality (4x4).")]
        public ClampedFloatParameter distanceQuality4 = new ClampedFloatParameter(100f, 0f, 1000f);

        // === Color Mask Mode Settings ===
        /// <summary>
        /// Custom color mask texture to use for VRS
        /// </summary>
        [Tooltip("Custom VRS color mask texture (only used in Color Mask mode).")]
        public TextureParameter colorMask = new TextureParameter(null);

        // === Debug Settings ===
        /// <summary>
        /// Debug: Visualize the VRS pattern
        /// </summary>
        [Tooltip("Enable to visualize the VRS shading rate pattern (debug only).")]
        public BoolParameter debugVisualization = new BoolParameter(false);

        public VRSVolumeComponent()
        {
            displayName = "Variable Rate Shading";
        }

        public bool IsActive()
        {
            // First check if VRS is enabled at all
            if (!enabled.value)
                return false;

            // Then check mode-specific requirements
            switch (mode.value)
            {
                case VRSMode.Uniform:
                    return quality.value != VRSQuality.Off;
                case VRSMode.DistanceBased:
                    return true; // Always active in distance mode (if enabled)
                case VRSMode.ColorMask:
                    return colorMask.value != null;
                default:
                    return false;
            }
        }

        public bool IsTileCompatible() => false;

        /// <summary>
        /// Get the shading rate fragment size for the current quality setting
        /// </summary>
        public ShadingRateFragmentSize GetShadingRateFragmentSize()
        {
            switch (quality.value)
            {
                case VRSQuality.Off:
                    return ShadingRateFragmentSize.FragmentSize1x1;
                case VRSQuality.Conservative:
                    return ShadingRateFragmentSize.FragmentSize1x2;
                case VRSQuality.Balanced:
                    return ShadingRateFragmentSize.FragmentSize2x1;
                case VRSQuality.Performance:
                    return ShadingRateFragmentSize.FragmentSize2x2;
                case VRSQuality.UltraPerformance:
                    return ShadingRateFragmentSize.FragmentSize4x4;
                default:
                    return ShadingRateFragmentSize.FragmentSize1x1;
            }
        }

        /// <summary>
        /// Get color for the current quality setting (for color mask generation)
        /// </summary>
        public Color GetQualityColor()
        {
            var lut = VrsLut.CreateDefault();
            return lut[GetShadingRateFragmentSize()];
        }
    }

    /// <summary>
    /// VRS Quality parameter for Volume
    /// </summary>
    [Serializable]
    public class VRSQualityParameter : VolumeParameter<VRSQuality>
    {
        public VRSQualityParameter(VRSQuality value, bool overrideState = false)
            : base(value, overrideState) { }
    }

    /// <summary>
    /// VRS Mode parameter for Volume
    /// </summary>
    [Serializable]
    public class VRSModeParameter : VolumeParameter<VRSMode>
    {
        public VRSModeParameter(VRSMode value, bool overrideState = false)
            : base(value, overrideState) { }
    }
}
