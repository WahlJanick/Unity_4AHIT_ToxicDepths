Shader "Toxic Depths/Ore Scan Beam"
{
    Properties
    {
        [HDR] _Tint ("Beam Color", Color) = (0.44, 1, 0.196, 1)
        [PerRendererData] _Opacity ("Opacity", Range(0, 1)) = 1
        [PerRendererData] _ScanRange ("Scan Range", Float) = 5
        [PerRendererData] _Aperture ("Aperture", Range(0, 1)) = 0.12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha One
            Cull Back
            ZWrite Off
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float _Opacity;
                float _ScanRange;
                float _Aperture;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 entryOS : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                positionOS.xy *= lerp(_Aperture, 1, positionOS.z);
                output.positionCS = TransformObjectToHClip(positionOS);
                output.entryOS = positionOS;
                return output;
            }

            float4 Frag(Varyings input) : SV_Target
            {
                // Project the beam onto the first opaque surface along each camera ray.
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float depth = SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth = lerp(UNITY_NEAR_CLIP_VALUE, 1, depth);
                #endif
                float3 sceneWS = ComputeWorldSpacePosition(uv, depth, UNITY_MATRIX_I_VP);
                float3 cameraOS = TransformWorldToObject(GetCameraPositionWS());
                float3 rayWS = sceneWS - GetCameraPositionWS();
                float3 rayOS = mul((float3x3)GetWorldToObjectMatrix(), rayWS);

                // Empty space ends at the advancing front or at the actual scan range.
                float front = (1 - cameraOS.z) / max(rayOS.z, 0.0001);
                float limit = min(front, _ScanRange / max(length(rayWS), 0.0001));
                float3 endOS = cameraOS + rayOS * min(1, limit);
                clip(endOS.z - input.entryOS.z + 0.0001);
                float2 field = endOS.xy * 2 / lerp(_Aperture, 1, saturate(endOS.z));
                float2 axes = abs(field);
                float edge = max(axes.x, axes.y);
                float pixel = clamp(fwidth(edge), 0.002, 0.05);
                float mask = 1 - smoothstep(1 - pixel, 1 + pixel, edge);
                float rim = 1 - smoothstep(pixel, 2.5 * pixel, abs(edge - 0.98));
                float corners = smoothstep(0.64, 0.72, min(axes.x, axes.y));
                float halo = 1 - smoothstep(0, 0.14, abs(edge - 0.98));

                // A thin travelling line on solid surfaces, with a quieter outline in air.
                float contact = smoothstep(0.99, 1.01, limit);
                float sweepY = frac(_Time.y * 0.8) * 2.3 - 1.15;
                float scanLine = 1 - smoothstep(0, pixel * 2 + 0.012, abs(field.y - sweepY));
                float frame = rim * (0.32 + corners * 0.68) + halo * 0.17;
                float projection = mask * (frame * lerp(0.48, 1, contact) + contact * (0.09 + scanLine * 0.46));

                float z = input.entryOS.z;
                float2 side = abs(input.entryOS.xy) * 2 / lerp(_Aperture, 1, z);
                float rail = smoothstep(0.91, 1, min(side.x, side.y));
                float pulse = 1 - smoothstep(0, 0.08, abs(z - frac(_Time.y * 1.35)));
                float light = (0.075 + rail * 0.18 + pulse * 0.045) * (1 - 0.55 * z);
                float3 highlight = lerp(_Tint.rgb, 1, 0.32);
                return float4(_Tint.rgb * light + highlight * projection, _Opacity);
            }
            ENDHLSL
        }
    }
}
