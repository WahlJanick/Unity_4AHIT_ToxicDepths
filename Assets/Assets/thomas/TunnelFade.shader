Shader "Toxic Depths/Tunnel Fade"
{
    Properties
    {
        _Distance ("Fade distance", Float) = 2.8
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Distance;
            CBUFFER_END

            float4 Vert(float3 positionOS : POSITION) : SV_POSITION
            {
                return TransformObjectToHClip(positionOS);
            }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                // Darken the actual walls and floor progressively behind the threshold.
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float depth = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float gateDepth = LinearEyeDepth(positionCS.z, _ZBufferParams);
                return half4(0, 0, 0, smoothstep(0, _Distance, depth - gateDepth));
            }
            ENDHLSL
        }
    }
}
