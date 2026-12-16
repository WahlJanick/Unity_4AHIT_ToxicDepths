Shader "Hidden/ToxicDepths/MarketBlur"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        ZTest Always

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

        // Bilinear sampling combines adjacent Gaussian weights in each tap.
        half4 GaussianBlur(float2 uv, float2 step)
        {
            half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv) * 0.227027h;
            float2 nearOffset = step * 1.384615;
            color += (SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + nearOffset) +
                      SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - nearOffset)) * 0.316216h;
            float2 farOffset = step * 3.230769;
            color += (SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + farOffset) +
                      SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv - farOffset)) * 0.070270h;
            return color;
        }
        ENDHLSL

        Pass
        {
            Name "Horizontal"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                return GaussianBlur(input.texcoord, float2(_BlitTexture_TexelSize.x * 4.0, 0));
            }
            ENDHLSL
        }

        Pass
        {
            Name "Vertical and dim"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half4 color = GaussianBlur(input.texcoord, float2(0, _BlitTexture_TexelSize.y * 2.0));
                return half4(color.rgb * 0.58h, color.a);
            }
            ENDHLSL
        }
    }
}
