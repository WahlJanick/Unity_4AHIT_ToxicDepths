Shader "Toxic Depths/Cave Ambience"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 corner : TEXCOORD0;
                float kind : TEXCOORD1;
                float opacity : TEXCOORD2;
            };

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                float kind = round(uv.x);
                output.kind = kind;
                output.corner = float2((uv.x - kind) * 10, sign(uv.y));
                float size = abs(uv.y);
                positionOS.xy -= output.corner * size;
                float seed = dot(positionOS, float3(1.63, 4.12, 0.75));
                float3 centerWS = TransformObjectToWorld(positionOS);
                float phase = seed + dot(centerWS.xz, float2(.3, .73));
                float time = _Time.y * (.33 + .095 * sin(phase)) + phase;
                centerWS += float3(0.23 * sin(time), 0.34 * sin(0.74 * time), 0.19 * cos(time));
                float3 view = TransformWorldToView(centerWS);
                view.xy += output.corner * size * (kind < 1.5 ? 1.15 : 1.82);
                output.positionCS = TransformWViewToHClip(view);
                float fade = smoothstep(.38, 1.45, -view.z) * (1 - smoothstep(18, 38, -view.z));
                output.opacity = fade * (.56 + .34 * sin(1.63 * time + phase));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 tint = input.kind < 1.5 ? half3(1, 0.63, 0.24) : half3(0.19, 0.9, 0.95);
                float radius = length(input.corner);
                float core = 1 - smoothstep(.06, .43, radius);
                float halo = saturate(1 - radius);
                float alpha = input.opacity * (.79 * core + .32 * halo * halo);
                return half4(lerp(tint, half3(1,1,1), core * .28), alpha);
            }
            ENDHLSL
        }
    }
}
