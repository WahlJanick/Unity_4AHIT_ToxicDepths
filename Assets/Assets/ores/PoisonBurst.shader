Shader "Toxic Depths/Poison Burst"
{
    Properties
    {
        [HideInInspector] _Cull ("Culling", Float) = 2
        [HideInInspector] _ZTest ("Depth test", Float) = 4
        [PerRendererData] _Mode ("Effect", Float) = 0
        [PerRendererData] _Origin ("Ore center and height", Vector) = (0,0,0,1)
        [PerRendererData] _Hit ("Hit position", Vector) = (0,0,0,0)
        [PerRendererData] _Phase ("Charge, age, radius, fade", Vector) = (0,0,3,1)
        [PerRendererData] _Tint ("Poison color", Vector) = (0.25,1,0.02,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Origin, _Hit, _Phase, _Tint;
                float _Mode;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float3 Hash(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            // Distance to a cell boundary in 3D keeps fractures continuous across UV seams.
            float Fracture(float3 p)
            {
                float3 baseCell = floor(p);
                float3 local = frac(p);
                float2 nearest = 10;
                [unroll] for (int z = -1; z <= 1; z++)
                [unroll] for (int y = -1; y <= 1; y++)
                [unroll] for (int x = -1; x <= 1; x++)
                {
                    float3 offset = float3(x, y, z);
                    float3 diff = offset + 0.15 + 0.7 * Hash(baseCell + offset) - local;
                    float d = dot(diff, diff);
                    nearest.y = min(nearest.y, max(nearest.x, d));
                    nearest.x = min(nearest.x, d);
                }
                return sqrt(nearest.y) - sqrt(nearest.x);
            }

            float3 Cracks(float3 world)
            {
                float charge = _Phase.x;
                float distanceFromHit = distance(world, _Hit.xyz) / _Origin.w;
                float reveal = 1 - smoothstep(0, 0.18, distanceFromHit - charge * 1.65);
                float3 p = (world - _Origin.xyz) * (3.4 / _Origin.w);
                float seam = Fracture(p + 0.04 * sin(p.zxy * 11));
                float core = 1 - smoothstep(0, 0.012 + charge * 0.049, seam);
                float glow = 1 - smoothstep(0, 0.23, seam);
                float heat = charge * charge;
                float strike = exp2(-distanceFromHit * 18) * (1 - smoothstep(0, 0.3, charge));
                float3 light = _Tint.rgb * (0.26 * heat + glow * glow * charge * 1.25);
                light += (_Tint.rgb + 0.36) * (core * (0.33 + 2.8 * heat) + strike);
                return light * reveal;
            }

            float3 Ground(float4 positionCS)
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 world = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 relative = world - _Origin.xyz;
                float height = relative.y + _Origin.w * 0.5;
                float d = length(relative.xz) / _Phase.z;
                clip(min(1.08 - d, 0.72 - abs(height)));
                float opacity = 1 - smoothstep(0.28, 0.72, abs(height));
                float age = _Phase.y;
                float charge = _Phase.x;
                float edge = abs(d - 1);
                float rim = 1 - smoothstep(0.004, 0.013 + min(fwidth(d), 0.025), edge);
                float halo = 1 - smoothstep(0, 0.075, edge);
                float pulse = 0.76 + 0.24 * sin(28 * charge);
                float warning = smoothstep(0.15, 0.34, charge) * (1 - smoothstep(0.55, 0.8, age));
                float energy = warning * (rim * 0.88 + halo * halo * 0.36) * pulse;
                float wave = abs(d - saturate(age * 5));
                energy += step(0, age) * (1 - smoothstep(0.11, 0.22, age)) * (1 - smoothstep(0, 0.12, wave));
                float veins = sin(relative.x * 13 + sin(relative.z * 11)) * sin(relative.z * 19 + relative.x * 7);
                float residue = 1 - smoothstep(0.12, 0.64, d + 0.16 * veins);
                energy += residue * (0.15 + smoothstep(0.32, 0.86, veins)) * charge * charge;
                return _Tint.rgb * (opacity * energy * _Phase.w);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                UNITY_BRANCH if (_Mode < 0.5) return float4(Cracks(input.positionWS), 0);
                UNITY_BRANCH if (_Mode < 1.5) return float4(Ground(input.positionCS), 0);
                float3 normal = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                float facet = 0.45 + 0.55 * dot(normal, normalize(float3(-0.2, 0.8, -0.5)));
                float flash = step(0, _Phase.y) * (1 - smoothstep(0, 0.16, _Phase.y));
                return float4((_Tint.rgb + 0.24 * flash) * (0.35 + facet + flash) * _Phase.w, 0);
            }
            ENDHLSL
        }
    }
}
