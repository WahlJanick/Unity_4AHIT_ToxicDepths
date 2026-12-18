Shader "Toxic Depths/Bedrock"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Fracture masks (value, grain, minerals)", 2D) = "white" {}
        _BaseColor("Slate", Color) = (0.36, 0.365, 0.39, 1)
        _Smoothness("Dry smoothness", Range(0,1)) = 0.13
        [Toggle(_CAVE_SHELL)] _CaveShell("Original cave with market exit", Float) = 0

        // Match UnityPerMaterial in URP LitInput.hlsl for the forward and shared Lit passes.
        [HideInInspector] _SpecColor("Specular", Color) = (0.2, 0.2, 0.2, 1)
        [HideInInspector] [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 1)
        [HideInInspector] _Cutoff("Alpha Cutoff", Range(0,1)) = 0.5
        [HideInInspector] _Metallic("Metallic", Range(0,1)) = 0
        [HideInInspector] _BumpScale("Normal Scale", Float) = 1
        [HideInInspector] _Parallax("Height Scale", Range(0.005,0.08)) = 0.005
        [HideInInspector] _OcclusionStrength("Occlusion Strength", Range(0,1)) = 1
        [HideInInspector] _ClearCoatMask("Clear Coat Mask", Float) = 0
        [HideInInspector] _ClearCoatSmoothness("Clear Coat Smoothness", Float) = 0
        [HideInInspector] _DetailAlbedoMap("Detail Albedo", 2D) = "linearGrey" {}
        [HideInInspector] _DetailAlbedoMapScale("Detail Albedo Scale", Range(0,2)) = 1
        [HideInInspector] _DetailNormalMapScale("Detail Normal Scale", Range(0,2)) = 1
        [HideInInspector] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Bedrock"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment RockFragment
            #pragma shader_feature_local_fragment _CAVE_SHELL
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            half3 RockMasks(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
            }

            half4 RockFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                InputData lighting;
                InitializeInputData(input, half3(0, 0, 1), lighting);
                InitializeBakedGIData(input, lighting);

                // Project at a consistent metre scale, including stretched cliff prefabs.
                float3 p = lighting.positionWS;
                half3 n = lighting.normalWS;
                half3 w = n * n;
                w *= w;
                w /= dot(w, half3(1,1,1));
                float2 bedding = mul(float2x2(0.94, 0.34, -0.34, 0.94), p.xz);
                half3 bed = RockMasks(bedding / 31 + p.y * float2(0.012, -0.023));
                float layer = (p.y + 0.11 * p.x - 0.06 * p.z + bed.g * 1.45) / 4.8;
                half3 stone = RockMasks(float2(p.z / 10.7, layer)) * w.x
                            + RockMasks(bedding / 7.8 + bed.gb * 0.12) * w.y
                            + RockMasks(float2(p.x / 9.3, layer)) * w.z;

                // The two seams meet at the market. Cold, damp basalt to the
                // north and ochre ironstone along the western haulage road.
                half damp = smoothstep(0, 17, p.z + bed.g * 4) * smoothstep(-50, -6, p.x);
                half iron = smoothstep(0, 16, -p.x + bed.g * 3) * (1 - damp);
                half3 base = _BaseColor.rgb * lerp(half3(1,1,1), half3(1.19,0.87,0.66), iron);
                base *= lerp(half3(1,1,1), half3(0.45,0.83,1.14), damp);
                half3 vein = lerp(half3(0.28,0.14,0.066), half3(0.046,0.23,0.29), damp);
                half mineral = saturate(stone.b * (0.4 + bed.g));
                half value = max(0.24, 1 + (stone.r - 0.58) * 2.45 + (bed.g - 0.5) * 0.9);
                // Keep the walkable surface quieter and the underside of ledges dark.
                half floorMask = smoothstep(0.72, 0.98, n.y);
                value = lerp(value, 0.38 + 0.69 * value, floorMask);
                // Small chips collect in patches between the larger slabs. Both
                // floor meshes use the same world coordinates across intersections.
                float2 gravelUV = mul(float2x2(0.8, -0.6, 0.6, 0.8), p.xz) / 1.35;
                half3 gravel = RockMasks(gravelUV + bed.rg * 0.17);
                half scatter = floorMask * smoothstep(0.32, 0.72, bed.r + (stone.g - 0.5) * 0.4);
                value *= 1 + scatter * clamp((gravel.r - 0.58) * 0.92, -0.38, 0.33);
                value *= 0.86 + 0.14 * n.y;

                SurfaceData rock = (SurfaceData)0;
                rock.albedo = lerp(base, vein, mineral) * value;
                rock.smoothness = _Smoothness + damp * (0.09 + 0.2 * stone.g) + mineral * 0.1;
                rock.occlusion = saturate(0.45 + stone.r);
                rock.alpha = 1;
                #if defined(_CAVE_SHELL)
                    // The FBX also forms the southeast exit. Keep RockBase there
                    // and fade to the dressed floor before either passage opens.
                    half passage = max(smoothstep(0, 6, -p.x), smoothstep(1, 7, p.z));
                    half cover = passage * smoothstep(-0.25, 0.25, n.y);
                    half3 original = SRGBToLinear(half3(0.32277218, 0.30416495, 0.27045467));
                    rock.albedo = lerp(original, rock.albedo, cover);
                    rock.smoothness = lerp(0.1, rock.smoothness, cover);
                    rock.occlusion = lerp(1, rock.occlusion, cover);
                #endif
                half3 color = UniversalFragmentPBR(lighting, rock).rgb;
                return half4(MixFog(color, lighting.fogCoord), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
