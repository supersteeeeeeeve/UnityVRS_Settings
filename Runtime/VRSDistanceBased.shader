Shader "Hidden/VRS/DistanceBased"
{
    Properties
    {
        _Distance1("Distance Quality 1 (1x1)", Float) = 10
        _Distance2("Distance Quality 2 (1x2)", Float) = 25
        _Distance3("Distance Quality 3 (2x2)", Float) = 50
        _Distance4("Distance Quality 4 (4x4)", Float) = 100
    }

    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
            "RenderPipeline" = "UniversalPipeline"
        }

        ZWrite Off
        Cull Off
        ZTest Always

        Pass
        {
            Name "VRS Distance Based Generation"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            // Vulkan optimizations
            #pragma multi_compile _ _GRAPHICS_API_VULKAN
            #pragma prefer_hlslcc vulkan
            #pragma enable_d3d11_debug_symbols

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            // Distance thresholds
            float _Distance1;
            float _Distance2;
            float _Distance3;
            float _Distance4;

            // VRS LUT colors (matching Unity's VrsLut.cs)
            static const float4 VRS_COLOR_1x1 = float4(1.0, 0.0, 0.0, 1.0);  // Red
            static const float4 VRS_COLOR_1x2 = float4(1.0, 1.0, 0.0, 1.0);  // Yellow
            static const float4 VRS_COLOR_2x2 = float4(0.0, 1.0, 0.0, 1.0);  // Green
            static const float4 VRS_COLOR_4x4 = float4(0.0, 0.0, 1.0, 1.0);  // Blue

            TEXTURE2D_X_FLOAT(_CameraDepthTexture);
            SAMPLER(sampler_CameraDepthTexture);

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.texcoord;

                // Sample depth and convert to linear distance
                float deviceDepth = SAMPLE_TEXTURE2D_X(_CameraDepthTexture, sampler_CameraDepthTexture, uv).r;
                float linearDepth = LinearEyeDepth(deviceDepth, _ZBufferParams);

                // Determine VRS color based on distance thresholds
                float4 vrsColor = VRS_COLOR_4x4; // Default to lowest quality

                if (linearDepth < _Distance1)
                {
                    vrsColor = VRS_COLOR_1x1; // Highest quality
                }
                else if (linearDepth < _Distance2)
                {
                    vrsColor = VRS_COLOR_1x2; // High quality
                }
                else if (linearDepth < _Distance3)
                {
                    vrsColor = VRS_COLOR_2x2; // Medium quality
                }
                // else: remains VRS_COLOR_4x4 (low quality)

                return vrsColor;
            }

            ENDHLSL
        }
    }
}
