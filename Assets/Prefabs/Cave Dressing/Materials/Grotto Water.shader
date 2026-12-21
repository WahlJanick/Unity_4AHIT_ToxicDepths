Shader "Toxic Depths/Grotto Water"
{
    Properties
    {
        _Shallows("Shallows", Color) = (0.13, 0.56, 0.63, 1)
        _Deep("Spring", Color) = (0.025, 0.19, 0.33, 1)
        _Glint("Ripple light", Color) = (0.44, 0.94, 1, 1)
        _Refraction("Refraction", Range(0,0.07)) = 0.035
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallows, _Deep, _Glint;
                float _Refraction;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 localXZ : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float opacity : TEXCOORD3;
            };

            // Local impact points for the two original stalactites. Each new pool
            // has a single drip at its origin, with a different period and phase.
            float Cycle(float index)
            {
                float seed = frac(dot(TransformObjectToWorld(float3(0,0,0)).xz, float2(.174, .357)));
                float rate = index < 1.5 ? .32 + index * .095 : .225 + .095 * seed;
                return frac(_Time.y * rate + (index < 1.5 ? index * .62 : seed));
            }

            Varyings Vert(float3 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.localXZ = positionOS.xz;
                o.uv = uv;
                o.opacity = 1;
                // UV.x = 0 for a shore clipped to terrain, 3 for the rock basin,
                // 4..6 for droplets. UV.y stores water depth or drop travel in metres.
                if (uv.x > 3.5)
                {
                    float age = Cycle(uv.x - 4);
                    float fall = saturate((age - .56) / .44);
                    positionOS.y += (uv.x > 5.5 ? uv.y : 7) * (1 - fall * fall);
                    o.opacity = smoothstep(0, .055, fall);
                }
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            // The crest expands from the impact on the very frame the drop resets.
            float Ripple(float2 delta, float age, inout float2 slope)
            {
                float radius = length(delta);
                float d = radius - age * 1.55;
                float w = .019 + .58 * fwidth(radius);
                float crest = 1 - smoothstep(0, w, abs(d));
                float wake = 1 - smoothstep(0, w * 1.36, abs(d + .115));
                float fade = (1 - age) * (1 - age);
                slope += delta / max(.01, radius) * (crest - wake * .6) * fade * .13;
                return (crest + .45 * wake) * fade;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (i.uv.x > 3.5)
                    return half4(_Glint.rgb * (.74 + .44 * abs(normalize(i.positionWS - _WorldSpaceCameraPos).y)), i.opacity);

                float2 p = i.positionWS.xz;
                float time = _Time.y;
                float2 swell = sin(float2(dot(p,float2(3.1,4.7)),dot(p,float2(-5.4,2.2))) + time * float2(.79,-1.13));
                float2 wave = sin(p * float2(9,13) + swell.yx * 1.4 + time * float2(-.92,1.37));
                float2 slope = .038 * swell + .019 * wave;
                bool spring = i.uv.x > 2.5;
                float ring;
                if (spring)
                {
                    ring = Ripple(i.localXZ - float2(-.61,-.18), Cycle(0), slope);
                    ring += Ripple(i.localXZ - float2(.84,.21), Cycle(1), slope);
                }
                else
                    ring = Ripple(i.localXZ, Cycle(2), slope);

                float depth = spring ? .25 * saturate(1 - dot(i.localXZ / float2(2.54,1.77), i.localXZ / float2(2.54,1.77))) : i.uv.y;
                float wet = smoothstep(.001, .026, depth);
                float deep = smoothstep(.012, .185, depth);
                float edge = 1 - smoothstep(.0, .008 + fwidth(depth), abs(depth - .021 - .005 * wave.y));
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 N = normalize(float3(slope.x,1,slope.y));
                float fresnel = pow(1 - saturate(dot(V,N)), 4);
                half3 water = lerp(_Shallows.rgb, _Deep.rgb, deep);
                float2 screen = GetNormalizedScreenSpaceUV(i.positionCS);
                // Keep foreground rocks and the held tool out of the refraction.
                if (_CameraOpaqueTexture_TexelSize.z > 4 && _CameraDepthTexture_TexelSize.z > 4)
                {
                    float2 offset = mul((float3x3)UNITY_MATRIX_V, float3(slope.x,0,slope.y)).xy;
                    float2 sampleUV = saturate(screen + offset * _Refraction * wet);
                    float behind = LinearEyeDepth(SampleSceneDepth(sampleUV), _ZBufferParams) - rcp(i.positionCS.w);
                    float transmission = smoothstep(0, .035, behind);
                    half3 bed = SampleSceneColor(lerp(screen, sampleUV, transmission));
                    water = lerp(bed * half3(.62,.95,1.08), water, .42 + .36 * deep);
                }

                float2 cells = p * 6 + .68 * swell + .26 * wave;
                float lace = abs(sin(cells.x + .26 * time) + sin(cells.y - .38 * time) + .62 * sin(cells.x - cells.y));
                float focus = 1 - smoothstep(0, .18 + fwidth(lace), lace);
                water += _Glint.rgb * (.028 * focus * (1 - .6 * deep) + .17 * edge + .59 * ring);
                water += half3(.07,.18,.29) * fresnel;

                // Local mushroom and lantern lights produce moving highlights on the crests.
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = screen;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS);
                    float shine = saturate(dot(reflect(-V,N), lamp.direction));
                    water += lamp.color * min(1.0, lamp.distanceAttenuation)
                           * (.038 * saturate(lamp.direction.y) + .36 * pow(shine, 46));
                LIGHT_LOOP_END
                return half4(water, wet * saturate(.62 + .25 * deep + .23 * fresnel + .25 * ring));
            }
            ENDHLSL
        }
    }
}

