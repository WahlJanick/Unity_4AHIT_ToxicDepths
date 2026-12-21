Shader "Toxic Depths/Bedrock"
{
    Properties
    {
        [NoScaleOffset] _BaseMap("Fracture masks (value, grain, minerals)", 2D) = "white" {}
        [NoScaleOffset] _GroundDetail("Contact, surface, glow", 2D) = "black" {}
        _BaseColor("Slate", Color) = (0.395, 0.385, 0.37, 1)
        _Smoothness("Dry smoothness", Range(0,1)) = 0.17
        [Toggle(_CAVE_SHELL)] _CaveShell("Original cave with market exit", Float) = 0

        // Match UnityPerMaterial in URP LitInput.hlsl across all four passes.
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

            TEXTURE2D(_GroundDetail);
            SAMPLER(sampler_GroundDetail);

            half3 RockMasks(float2 uv)
            {
                return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
            }

            // Screen derivatives of the world-space height keep relief continuous
            // across the rock meshes, including those without usable UV tangents.
            half3 RockNormal(float3 p, float3 n, float height)
            {
                float3 dx = ddx(p), dy = ddy(p);
                float3 u = cross(dy, n), v = cross(n, dx);
                float det = dot(dx, u);
                float3 slope = (ddx(height) * u + ddy(height) * v) * sign(det);
                slope /= max(abs(det), 1e-8);
                // Limit the tilt at sharp cracks and grazing angles.
                return normalize(n - slope * rsqrt(1 + 16 * dot(slope, slope)));
            }

            half4 RockFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                InputData lighting;
                InitializeInputData(input, half3(0, 0, 1), lighting);

                // Project at a consistent metre scale, including stretched cliff prefabs.
                float3 p = lighting.positionWS;
                half3 n = lighting.normalWS;
                half3 w = n * n;
                w *= w;
                w /= dot(w, half3(1,1,1));
                float2 bedding = mul(float2x2(0.94, 0.34, -0.34, 0.94), p.xz);
                half3 bed = RockMasks(bedding / 31 + p.y * float2(0.012, -0.023));
                // Long, gently folded beds with irregular breaks. Offset the two
                // wall projections so perpendicular faces don't repeat a pattern.
                float layer = p.y + 0.085 * p.x - 0.047 * p.z + bed.g * 0.82;
                half3 stone = RockMasks(float2(p.z / 15.7 + bed.g * .09, layer / 3.8)) * w.x
                            + RockMasks(bedding / 9.6 + bed.gb * 0.09) * w.y
                            + RockMasks(float2(p.x / 13.9 - bed.g * .08, layer / 4.25 + .37)) * w.z;

                // Keep the market neutral. Fade into cold, damp basalt to the
                // north and ochre ironstone along the western haulage road.
                half damp = smoothstep(8 + bed.g * 1.5, 16, p.z) * smoothstep(-50, -6, p.x);
                half iron = smoothstep(6.5 + bed.g, 15, -p.x) * (1 - damp);
                half3 base = _BaseColor.rgb * lerp(half3(1,1,1), half3(1.12,.87,.71), iron);
                base *= lerp(half3(1,1,1), half3(.52,.81,1.21), damp);
                half3 vein = lerp(half3(.24,.156,.084), half3(.075,.185,.23), damp);
                half mineral = smoothstep(.16, .86, stone.b) * (.16 + .42 * bed.g);
                half value = 1 + (stone.r - .58) * .75 + (bed.g - .5) * .52;
                half floorMask = smoothstep(0.72, 0.98, n.y);
                // Reuse the gravel sample for fine grain on vertical faces.
                float2 gravelUV = mul(float2x2(0.8, -0.6, 0.6, 0.8), p.xz) / 1.35;
                half3 gravel = RockMasks(gravelUV + p.y * float2(.53, .91) + bed.gg * .14);
                half strata = smoothstep(.29, .72, stone.g + .13 * (gravel.g - .5));
                half cracks = 1 - smoothstep(.19, .47, stone.r);
                value += (1 - floorMask) * ((strata - .5) * .19 + (gravel.g - .5) * .21);
                value = lerp(value, .36 + .70 * value, floorMask);
                half scatter = floorMask * smoothstep(0.32, 0.72, bed.r + (stone.g - 0.5) * 0.4);
                value *= 1 + scatter * clamp((gravel.r - 0.58) * 0.92, -0.38, 0.33);
                value *= 0.86 + 0.14 * n.y;

                SurfaceData rock = (SurfaceData)0;
                rock.albedo = lerp(base, vein, mineral) * value;
                rock.smoothness = _Smoothness + damp * (.06 + .15 * strata) + mineral * .14 - cracks * .065;
                rock.occlusion = 1 - .27 * cracks;
                rock.alpha = 1;
                // One baked sample for the contact shadows, trail and pools. The
                // same projection on both layers keeps the seams in the floor dry.
                half grotto = smoothstep(11, 24, p.z) * smoothstep(-49, -32, p.x);
                half haulage = smoothstep(10, 28, -p.x) * (1 - grotto);
                half interior = max(grotto, haulage);
                half ground = floorMask * (1 - smoothstep(4, 7, p.y)) * interior;
                float2 detailUV = (p.xz + float2(288,192)) / 320;
                half3 marks = SAMPLE_TEXTURE2D(_GroundDetail, sampler_GroundDetail, detailUV).rgb * ground;
                half contact = marks.r;
                half worn = saturate(marks.g * (1.05 + gravel.g - .5));
                half wet = worn * grotto;
                half moss = wet * smoothstep(.47, .81, .7 * gravel.r + .3 * bed.r);
                rock.albedo *= lerp(half3(1,1,1), half3(1.47,1.19,.88), worn * haulage);
                rock.albedo = lerp(rock.albedo, half3(.018,.087,.074), moss * .73);
                rock.albedo *= (1 - .41 * contact) * (1 - .29 * wet);
                rock.smoothness = saturate(rock.smoothness + wet * .36 - moss * .21);
                rock.occlusion *= 1 - .46 * contact;
                half flakes = smoothstep(.73, .94, gravel.r) * (1 - contact);
                rock.emission = marks.b * (.19 + .56 * flakes) *
                    lerp(half3(.24,.065,.009), half3(.014,.17,.255), grotto);

                half cover = 1;
                #if defined(_CAVE_SHELL)
                    // The market wall and exit tunnel share the same FBX. Follow the
                    // angled portal between the jambs, including its recessed lintel.
                    float exitDepth = dot(p.xz - float2(5.56, -8.66), float2(.555, -.832));
                    float recess = max(0, min((p.y - 2.22) * .197, (6.05 - p.y) * .5));
                    half market = smoothstep(1, 3, p.x) * (1 - smoothstep(1, 4, p.z));
                    half wall = market * smoothstep(-.68, -.55, p.y) * (1 - smoothstep(-.14, -.03, exitDepth + recess));
                    cover = max(wall, max(smoothstep(0, 6, -p.x), smoothstep(1, 7, p.z)));
                    half3 original = SRGBToLinear(half3(0.32277218, 0.30416495, 0.27045467));
                    rock.albedo = lerp(original, rock.albedo, cover);
                    rock.smoothness = lerp(0.1, rock.smoothness, cover);
                    rock.occlusion = lerp(1, rock.occlusion, cover);
                #endif
                float relief = .018 * strata - .009 * cracks + .004 * gravel.g;
                half3 reliefNormal = RockNormal(p, n, relief);
                lighting.normalWS = normalize(lerp(n, reliefNormal, cover * (1 - .68 * floorMask)));
                InitializeBakedGIData(input, lighting);
                half3 color = UniversalFragmentPBR(lighting, rock).rgb;
                // Only distant cave rock picks up the suspended dust or mist.
                float range = distance(_WorldSpaceCameraPos.xyz, p);
                half haze = interior * smoothstep(6, lerp(88, 42, grotto), range);
                half3 air = lerp(half3(.081,.036,.014), half3(.012,.065,.135), grotto);
                color = lerp(color, air, haze * (.25 + .12 * bed.g));
                return half4(MixFog(color, lighting.fogCoord), 1);
            }
            ENDHLSL
        }

        // Keep these passes local so the SRP Batcher never shares a compiled
        // Lit variant with a different set of material properties.
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #pragma multi_compile _ _WRITE_SMOOTHNESS
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
