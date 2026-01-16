Shader "DebugVRS"
{
SubShader
{
    Tags { "RenderType"="Transparent" "RenderPipeline" = "UniversalPipeline" "Queue"="Overlay"}
    ZWrite Off
    ZTest Always
    Cull Off
    Blend SrcAlpha OneMinusSrcAlpha  // Enable alpha blending for overlay

    Pass
    {
        Name "ColorBlitPass"

        HLSLPROGRAM
        #pragma vertex Vert
        #pragma fragment Frag

        // Explicit multi-compile for different graphics APIs
        #pragma multi_compile _ _GRAPHICS_API_VULKAN
        #pragma multi_compile _ _HEATMAP_MODE
        #pragma prefer_hlslcc vulkan
        #pragma enable_d3d11_debug_symbols

        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        TEXTURE2D_X(_SceneColorTexture);
        SAMPLER(sampler_SceneColorTexture);

        float _VRSHeatmapMode;
        float _VRSOverlaySize;  // 0.0 - 1.0, where 0.5 = half screen
        int _VRSOverlayPosition;  // 0=BottomRight, 1=TopRight, 2=TopLeft, 3=BottomLeft

        float4 Frag(Varyings input) : SV_Target0
        {
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

            float2 uv = input.texcoord.xy;
            bool isHeatmap = _VRSHeatmapMode > 0.5;

            #ifdef _HEATMAP_MODE
            isHeatmap = true;
            #endif

            // Heatmap Mode: Blend scene with VRS colors
            if (isHeatmap)
            {
                // Sample the original scene color
                half4 sceneColor = SAMPLE_TEXTURE2D_X_LOD(_SceneColorTexture, sampler_LinearClamp, uv, 0);

                // Sample the VRS color mask (shows which shading rate is used where)
                half4 vrsColor = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointRepeat, uv, 0);

                // Blend scene with VRS colors (60% VRS color tint)
                // This shows the scene but tinted by the VRS shading rate
                half4 finalColor;
                finalColor.rgb = lerp(sceneColor.rgb, vrsColor.rgb, 0.6);
                finalColor.a = 1.0;

                return finalColor;
            }
            // Overlay Mode: Show in corner based on position and size
            else
            {
                // Calculate overlay bounds based on position
                // UV space: x=0 is left, x=1 is right, y=0 is bottom, y=1 is top
                float2 minBounds;
                float2 maxBounds;

                // 0=BottomRight, 1=TopRight, 2=TopLeft, 3=BottomLeft
                if (_VRSOverlayPosition == 0) // BottomRight
                {
                    minBounds = float2(1.0 - _VRSOverlaySize, 0.0);
                    maxBounds = float2(1.0, _VRSOverlaySize);
                }
                else if (_VRSOverlayPosition == 1) // TopRight
                {
                    minBounds = float2(1.0 - _VRSOverlaySize, 1.0 - _VRSOverlaySize);
                    maxBounds = float2(1.0, 1.0);
                }
                else if (_VRSOverlayPosition == 2) // TopLeft
                {
                    minBounds = float2(0.0, 1.0 - _VRSOverlaySize);
                    maxBounds = float2(_VRSOverlaySize, 1.0);
                }
                else // 3 = BottomLeft
                {
                    minBounds = float2(0.0, 0.0);
                    maxBounds = float2(_VRSOverlaySize, _VRSOverlaySize);
                }

                // Check if current pixel is within overlay bounds
                if (uv.x < minBounds.x || uv.x > maxBounds.x ||
                    uv.y < minBounds.y || uv.y > maxBounds.y)
                {
                    // Return transparent for areas outside overlay
                    return float4(0, 0, 0, 0);
                }

                // Remap UV from overlay region to full texture (0-1)
                float2 overlayUV = (uv - minBounds) / _VRSOverlaySize;

                // Sample the VRS color mask texture
                half4 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointRepeat, overlayUV, 0);

                // Ensure good visibility with semi-transparent overlay
                color.a = 0.7;  // Semi-transparent overlay

                return color;
            }
        }
        ENDHLSL
    }
}
}
