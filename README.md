# Variable Rate Shading (VRS) for Unity URP

This implementation provides Variable Rate Shading support for Unity's Universal Render Pipeline (URP).

## Features

- **Multiple VRS Modes**:
  - **Uniform**: Single quality level across entire screen
  - **Distance-Based**: Automatic quality adjustment based on depth (near = high quality, far = low quality)
  - **Color Mask**: Custom texture-based VRS patterns
- **Quality Presets**: Off, Conservative, Balanced, Performance, Ultra Performance
- **Distance-Based VRS**: 4 configurable distance thresholds for automatic quality scaling
- **Color Mask Generator**: Editor tool to create VRS textures (radial, bands, checkerboard, uniform)
- **Volume-based Control**: Integrate with Unity's Volume system
- **Settings Manager Integration**: Easy integration with Kamgam Settings Generator
- **Hardware Detection**: Automatic detection of VRS support
- **Debug Visualization**: In-game overlay to visualize shading rates

## Hardware Requirements

VRS requires hardware support:
- **NVIDIA**: RTX 20-series or newer (Turing, Ampere, Ada)
- **AMD**: RDNA 2 or newer (RX 6000-series+)
- **Intel**: Arc Graphics
- **Consoles**: PS5, Xbox Series X|S

## Setup Instructions

### 1. Add VRS Renderer Feature

1. Open your **URP Renderer Asset** (usually in `Settings/`)
2. Click **"Add Renderer Feature"**
3. Select **"VRS Renderer Feature"**
4. Configure:
   - **Injection Point**: `AfterRenderingPrePasses` (recommended)
   - **Debug Visualization**: Enable for testing (shows VRS pattern overlay)

### 2. Add VRS Volume Component

1. Select your global **Volume** GameObject (or create one)
2. Click **"Add Override"** → **Rendering** → **Variable Rate Shading**
3. Configure based on your desired mode:

#### Mode: Uniform
   - **Quality**: Choose VRS preset (Off, Conservative, Balanced, Performance, Ultra Performance)
   - Applies same quality level to entire screen

#### Mode: Distance-Based
   - **Distance Quality 1**: Distance threshold for 1x1 (highest quality) - default: 10m
   - **Distance Quality 2**: Distance threshold for 1x2 (high quality) - default: 25m
   - **Distance Quality 3**: Distance threshold for 2x2 (medium quality) - default: 50m
   - **Distance Quality 4**: Beyond this uses 4x4 (lowest quality) - default: 100m
   - Automatically adjusts quality based on depth buffer

#### Mode: Color Mask
   - **Color Mask**: Assign custom VRS pattern texture (use Color Mask Generator tool)
   - Allows complex patterns like foveated rendering, motion-based VRS, etc.

#### Debug Settings
   - **Debug Visualization**: Enable to see VRS pattern overlay in bottom-right corner

### 3. Generate VRS Color Masks (Optional)

For custom VRS patterns, use the built-in generator:

1. **Tools** → **VRS** → **Color Mask Generator**
2. Choose pattern type:
   - **Uniform**: Solid color (single quality level)
   - **Radial Foveated**: High quality center, low quality edges (for VR/gaze tracking)
   - **Horizontal Bands**: Horizontal quality bands
   - **Vertical Bands**: Vertical quality bands
   - **Checkerboard**: Alternating quality pattern
3. Adjust parameters (radii, band count, etc.)
4. Preview in real-time
5. Click **"Generate and Save Texture"**
6. Texture is automatically configured with correct import settings (Linear, No Compression, Point Filtering)

### 4. Settings Manager Integration

If using Kamgam Settings Generator:

1. In Unity: Right-click → **Create** → **SettingsGenerator** → **Connection** → **VRSConnection**
2. Add the created ScriptableObject to your Settings Manager
3. Configure the setting dropdown in your UI

## VRS Quality Modes

| Mode | Shading Rate | Description | Performance Gain |
|------|-------------|-------------|------------------|
| **Off** | 1x1 | Full resolution, VRS disabled | 0% (baseline) |
| **Conservative** | 1x2 | Half vertical resolution | ~10-15% |
| **Balanced** | 2x1 | Half horizontal resolution | ~10-15% |
| **Performance** | 2x2 | Quarter resolution | ~20-30% |
| **Ultra Performance** | 4x4 | 1/16 resolution | ~40-50% |

**Note**: Actual performance gains depend on scene complexity, GPU, and other rendering features.

## Quality vs Visual Impact

- **Conservative/Balanced**: Minimal visual difference, good for most scenes
- **Performance**: Noticeable in high-frequency details (foliage, particles)
- **Ultra Performance**: Significant quality reduction, best for distant objects or low-detail scenes

## VRS Color Lookup Table (LUT)

When creating custom VRS masks, use these **exact** colors:

| Color (RGB) | Hex | Shading Rate | Quality | Use Case |
|------------|-----|--------------|---------|----------|
| **Red** `(255, 0, 0)` | `#FF0000` | 1x1 | Highest | Important details, focal points |
| **Yellow** `(255, 255, 0)` | `#FFFF00` | 1x2 | High | Near objects, slight optimization |
| **White** `(255, 255, 255)` | `#FFFFFF` | 2x1 | High | Horizontal detail preservation |
| **Green** `(0, 255, 0)` | `#00FF00` | 2x2 | Medium | General scene, balanced |
| **Orange** `(191, 191, 0)` | `#BFBF00` | 1x4 | Low | Vertical optimization |
| **Cyan** `(0, 191, 140)` | `#00BF8C` | 4x1 | Low | Horizontal optimization |
| **Purple** `(128, 0, 128)` | `#800080` | 2x4 | Very Low | Background, periphery |
| **Gray** `(128, 128, 128)` | `#808080` | 4x2 | Very Low | Background, periphery |
| **Blue** `(0, 0, 255)` | `#0000FF` | 4x4 | Lowest | Distant objects, heavy optimization |

**Important**:
- Use **exact** RGB values - no gradients or interpolation!
- Save as **PNG** or **TGA** without compression
- Unity import settings: **Linear color space** (sRGB OFF), **Point filtering**

## Custom VRS Patterns - Advanced

Beyond the Color Mask Generator, you can create custom patterns:

### Manual Texture Creation
1. Create texture in image editor using VRS LUT colors above
2. Use hard edges (no gradients between colors)
3. Import with: Linear color space, No compression, Point filtering

### Example Use Cases
- **Foveated Rendering**: Red center → Yellow → Green → Blue edges (use Radial pattern in generator)
- **Distance-Based**: Match scene depth (use Distance-Based mode in Volume Component)
- **Motion-Based**: Lower quality in motion blur areas (requires custom shader)
- **UI Masking**: Full quality over UI elements, lower elsewhere
- **Performance Zones**: Define screen regions with different quality levels

## Troubleshooting

### "VRS is not supported on this platform"
- Check hardware compatibility
- Ensure you're running on a supported GPU
- VRS requires DirectX 12 (Windows) or Vulkan

### VRS has no effect
1. Verify the **VRS Renderer Feature** is added to your URP Renderer
2. Check that a **VRS Volume Component** exists and is active
3. Ensure **Quality** is not set to "Off"
4. Enable **Debug Visualization** to see if VRS is working

### Performance not improving
- VRS works best with pixel-heavy shaders (PBR, post-processing)
- CPU-bound scenes won't benefit
- Try **Performance** or **Ultra Performance** modes for measurable gains

## API Usage

```csharp
using VRS;
using UnityEngine.Rendering;

// Get VRS volume component
var vrsVolume = VolumeManager.instance.stack.GetComponent<VRSVolumeComponent>();

if (vrsVolume != null)
{
    // === Uniform Mode ===
    vrsVolume.mode.value = VRSMode.Uniform;
    vrsVolume.quality.value = VRSQuality.Performance;

    // === Distance-Based Mode ===
    vrsVolume.mode.value = VRSMode.DistanceBased;
    vrsVolume.distanceQuality1.value = 15f;  // 0-15m: 1x1 (highest)
    vrsVolume.distanceQuality2.value = 30f;  // 15-30m: 1x2
    vrsVolume.distanceQuality3.value = 60f;  // 30-60m: 2x2
    vrsVolume.distanceQuality4.value = 120f; // 60-120m: 4x4
    // Beyond 120m: 4x4 (lowest)

    // === Color Mask Mode ===
    vrsVolume.mode.value = VRSMode.ColorMask;
    vrsVolume.colorMask.value = myCustomTexture;

    // === Debug Visualization ===
    vrsVolume.debugVisualization.value = true;  // Show VRS pattern overlay
}

// Check if VRS is supported
if (VRSRendererFeature.IsVRSSupported())
{
    Debug.Log("VRS is available!");
}

// Runtime quality adjustment based on performance
void AdjustVRSForPerformance(float currentFPS, float targetFPS)
{
    var vrsVolume = VolumeManager.instance.stack.GetComponent<VRSVolumeComponent>();
    if (vrsVolume == null) return;

    if (currentFPS < targetFPS * 0.9f)
    {
        // Performance struggling - increase VRS aggressiveness
        if (vrsVolume.mode.value == VRSMode.Uniform)
        {
            var currentQuality = (int)vrsVolume.quality.value;
            vrsVolume.quality.value = (VRSQuality)Mathf.Min(currentQuality + 1, 4);
        }
        else if (vrsVolume.mode.value == VRSMode.DistanceBased)
        {
            // Reduce distance thresholds (more aggressive)
            vrsVolume.distanceQuality1.value *= 0.8f;
            vrsVolume.distanceQuality2.value *= 0.8f;
            vrsVolume.distanceQuality3.value *= 0.8f;
            vrsVolume.distanceQuality4.value *= 0.8f;
        }
    }
}
```

## Performance Tips

1. **Choose the Right Mode**:
   - **Uniform**: Simple scenes, consistent performance needs
   - **Distance-Based**: Best for open-world, large environments (automatic depth-based optimization)
   - **Color Mask**: VR/foveated rendering, custom patterns

2. **Start Conservative**: Begin with Conservative/Balanced to assess visual impact

3. **Distance-Based Tuning**:
   - Adjust thresholds based on your scene scale
   - Smaller environments: Use shorter distances (5m, 15m, 30m, 60m)
   - Large open worlds: Use longer distances (20m, 50m, 100m, 200m)

4. **Scene-Specific**: Adjust VRS per scene based on detail level

5. **Combine with Other Techniques**: Use with dynamic resolution, LODs, occlusion culling

6. **Test on Target Hardware**: VRS behavior varies between GPU vendors

## Known Limitations

- Not compatible with MSAA (use TAA or FXAA instead)
- May cause aliasing in high-contrast areas with aggressive settings
- Some post-processing effects may look different (especially at Ultra Performance)
- Distance-Based VRS requires depth buffer (disable in orthographic cameras)
- Debug visualization shows in bottom-right corner (basic overlay)
- RenderDebugger integration pending (use Volume Component's debugVisualization for now)

# VRS Vulkan Debug Guide

## Overview
This guide helps debug and enable Variable Rate Shading (VRS) under Vulkan, particularly for AMD RDNA2 GPUs (RX 6000 series).

## Known Issue
Unity's Vulkan implementation may not properly detect VRS capabilities on some GPUs, even when the hardware fully supports it. This particularly affects AMD RDNA2 GPUs (RX 6700 XT, etc.).

## Debug Steps

### 1. Open VRS Debug Window
- Go to `Window > VRS > Debug Window`
- This shows real-time VRS capability status

### 2. Check Console Output
When Unity starts with VRS Renderer Feature enabled, check for:
```
[VRS Vulkan] RecordRenderGraph called...
[VRS Vulkan] Converting color mask to SRI...
[VRS Vulkan] VRS conversion dispatched successfully
```

### 3. Run Comprehensive Check
Click "Run Comprehensive VRS Check" button in the Debug Window to get a detailed report including:
- GPU capabilities
- Vulkan extension status
- Fragment sizes
- Tile sizes

### 4. For AMD RDNA2 GPUs
If you have an RX 6000 series GPU and VRS isn't detected:
1. Click "Force Enable VRS (AMD RDNA2)" in the Debug Window
2. Check if initialization succeeds
3. Test with the generated color mask

## Testing VRS

### Method 1: Using Test Color Mask
1. In Debug Window, click "Generate Test Color Mask"
2. Click "Save as Asset" to save the test pattern
3. In VRS Volume Component:
   - Set Mode to "Color Mask"
   - Assign the saved test texture
   - Enable Debug Visualization

### Method 2: Distance-Based Mode
1. In VRS Volume Component:
   - Set Mode to "Distance Based"
   - Configure distance thresholds (10, 25, 50, 100)
   - Enable Debug Visualization

### Method 3: Uniform Mode
1. In VRS Volume Component:
   - Set Mode to "Uniform"
   - Set Quality (Conservative, Balanced, Performance, etc.)
   - Enable Debug Visualization

## Debug Visualization
When Debug Visualization is enabled, you should see a color overlay in the bottom-right corner:
- **Red**: 1x1 (full quality)
- **Yellow**: 1x2 (half vertical resolution)
- **Green**: 2x2 (quarter resolution)
- **Blue**: 4x4 (1/16 resolution)

## Troubleshooting

### VRS Not Working on Vulkan
1. **Check GPU Support**:
   - RX 6000 series: Fully supports VRS 2.0
   - RTX 20/30 series: Supports VRS
   - Older GPUs may not support VRS

2. **Update Drivers**:
   - Ensure latest GPU drivers are installed
   - AMD: 23.x.x or newer recommended
   - NVIDIA: 5xx.xx or newer

3. **Unity Settings**:
   - Project Settings > Player > Vulkan Settings
   - Ensure "Auto Graphics API" is disabled
   - Vulkan should be first in the list

4. **Check Logs**:
   Look for these specific errors:
   - `[VRS Vulkan] VRS not reported as supported`
   - `[VRS Vulkan] No fragment sizes available`
   - `[VRS Vulkan] Debug texture is null`

### Debug Visualization Not Showing
1. Ensure Debug Visualization is enabled in:
   - VRS Renderer Feature (Inspector)
   - VRS Volume Component (debugVisualization)
2. Check that VRS is actually active (Volume enabled)
3. Try switching between different VRS modes

### Performance Impact Not Visible
1. VRS impact is most noticeable in GPU-bound scenarios
2. Use Unity Profiler to check GPU timings
3. Look for reduction in fragment shader execution time

## Console Commands for Testing

### Check Current Status
```csharp
// In Play mode, press ~ to open console or use a debug script:
VulkanVRSDebug.CheckVulkanVRSCapabilities();
```

### Force Enable (AMD RDNA2)
```csharp
VulkanVRSDebug.TryForceEnableVRS();
```

### Create Test Mask
```csharp
var testMask = VulkanVRSDebug.CreateTestColorMask(256, 256);
```

## Expected Behavior

### DX12 (Working)
- VRS automatically detected
- Debug visualization shows color overlay
- Performance improvements visible

### Vulkan (With Fix)
- May require force-enable on AMD RDNA2
- Debug logs show VRS initialization
- Color overlay appears with debug enabled
- Similar performance to DX12

## Technical Details

### Vulkan Extensions Required
- `VK_KHR_fragment_shading_rate` (primary)
- `VK_NV_shading_rate_image` (NVIDIA alternative)
- `VK_AMD_fidelityfx_variable_rate_shading` (AMD alternative)

### Unity Implementation
Unity uses compute shaders to convert color masks to shading rate images. This requires:
- Compute shader support
- UAV (Unordered Access View) support
- Proper format support for shading rate images

## Reporting Issues

If VRS still doesn't work after following this guide:

1. Save the console output after running "Comprehensive VRS Check"
2. Note your:
   - GPU model
   - Driver version
   - Unity version
   - Operating system
3. Check if it works under DX12 for comparison
4. Report with all this information

## Files Modified for Vulkan Support

- `VRSRendererFeature.cs`: Added Vulkan debug logging and force-enable
- `VulkanVRSDebug.cs`: Comprehensive debugging utilities
- `VRSDebugWindow.cs`: Editor window for testing
- `DebugVRS.shader`: Added Vulkan pragma directives
- `VRSDistanceBased.shader`: Added Vulkan optimizations

## Conclusion

VRS under Vulkan requires more manual setup than DX12, but should work on supported hardware. The debug tools provided help identify and resolve issues specific to Vulkan implementation.

## Credits

Based on Unity's VRS demo and HDRP VRS implementation.
Ported to URP with Settings Manager integration.

## License

MIT License - Free to use and modify
