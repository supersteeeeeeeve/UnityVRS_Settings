Shader "DebugVRSSimple"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline" = "UniversalPipeline" "Queue"="Overlay"}

        ZWrite Off
        ZTest Always
        Cull Off
        Blend SrcAlpha OneMinusSrcAlpha  // Enable alpha blending

        Pass
        {
            Name "VRSDebugSimple"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag

            #pragma multi_compile _ _HEATMAP_MODE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X(_SceneColorTexture);
            SAMPLER(sampler_SceneColorTexture);

            float _VRSHeatmapMode;
            float _VRSOverlaySize;
            int _VRSOverlayPosition;

            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                bool isHeatmap = _VRSHeatmapMode > 0.5;
                #ifdef _HEATMAP_MODE
                isHeatmap = true;
                #endif

                if (isHeatmap)
                {
                    // Heatmap: Blend scene with red tint (test mode)
                    float2 uv = input.texcoord.xy;
                    half4 sceneColor = SAMPLE_TEXTURE2D_X_LOD(_SceneColorTexture, sampler_LinearClamp, uv, 0);
                    return float4(lerp(sceneColor.rgb, float3(1, 0, 0), 0.6), 1.0);
                }
                else
                {
                    // Test mode: Show red box in overlay region
                    float2 uv = input.texcoord.xy;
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
                    if (uv.x >= minBounds.x && uv.x <= maxBounds.x &&
                        uv.y >= minBounds.y && uv.y <= maxBounds.y)
                    {
                        return float4(1, 0, 0, 0.8);  // Red with 80% alpha in overlay region
                    }
                    else
                    {
                        return float4(0, 0, 0, 0);  // Transparent elsewhere
                    }
                }
            }
            ENDHLSL
        }
    }
}