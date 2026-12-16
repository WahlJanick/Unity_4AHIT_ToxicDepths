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
                float3 local : TEXCOORD0;
                float2 corner : TEXCOORD1;
                float kind : TEXCOORD2;
                float opacity : TEXCOORD3;
            };

            // UV.x identifies warm dust, spores, water, or one of the two falling drops.
            float Cycle(float index)
            {
                return frac(_Time.y * (0.32 + index * 0.095) + index * 0.62);
            }

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                float kind = round(uv.x);
                output.kind = kind;
                output.local = positionOS;
                output.corner = float2((uv.x - kind) * 10, sign(uv.y));
                output.opacity = 1;
                if (kind < 2.5)
                {
                    float size = abs(uv.y);
                    positionOS.xy -= output.corner * size;
                    float seed = dot(positionOS, float3(1.63, 4.12, 0.75));
                    float3 centerWS = TransformObjectToWorld(positionOS);
                    float time = _Time.y * 0.54 + seed + centerWS.x * 0.3;
                    centerWS += float3(0.23 * sin(time), 0.34 * sin(0.74 * time), 0.19 * cos(time));
                    float3 view = TransformWorldToView(centerWS);
                    view.xy += output.corner * size;
                    output.positionCS = TransformWViewToHClip(view);
                    output.opacity = 0.55 + 0.35 * sin(time * 1.63);
                    return output;
                }
                if (kind > 3.5)
                {
                    float fall = saturate((Cycle(kind - 4) - 0.57) / 0.43);
                    positionOS.y += 7 * (1 - fall * fall);
                    output.opacity = smoothstep(0, 0.06, fall);
                }
                output.positionCS = TransformObjectToHClip(positionOS);
                return output;
            }

            float Ripple(float2 delta, float age)
            {
                float d = length(delta) - age * 0.86;
                return (1 - smoothstep(0, 0.035, abs(d))) * (1 - age);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                if (input.kind < 2.5)
                {
                    half3 tint = input.kind < 1.5 ? half3(1, 0.63, 0.24) : half3(0.19, 0.9, 0.95);
                    float radius = length(input.corner);
                    return half4(tint, input.opacity * (1 - smoothstep(0.08, 1, radius)));
                }
                if (input.kind > 3.5)
                    return half4(0.49, 0.88, 1, input.opacity);

                float2 p = input.local.xz;
                float wave = sin(17 * p.y + sin(p.x * 6 + _Time.y) + _Time.y * 1.2);
                float rings = Ripple(p - float2(-0.61, -0.18), Cycle(0))
                            + Ripple(p - float2(0.84, 0.21), Cycle(1));
                float edge = smoothstep(0.68, 1, length(p / float2(2.54, 1.77)));
                half3 water = lerp(half3(0.012, 0.075, 0.104), half3(0.044, 0.24, 0.26), edge);
                water += half3(0.13, 0.38, 0.44) * (rings + 0.1 * smoothstep(0.89, 1, wave));
                return half4(water, 0.93);
            }
            ENDHLSL
        }
    }
}
