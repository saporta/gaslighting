// World-space triplanar PBR for URP (no UVs needed): textures tile in metres on any mesh, however it's
// scaled — stretched cubes, generated architecture and imported FBX all look the same.
// Side set = walls. Optional Top set = surfaces facing up (floors, roofs, terraces).
// Each set: base colour (sRGB), normal map (OpenGL/Y+), roughness (linear, white = rough).
Shader "Gaslighting/TriplanarPBR"
{
    Properties
    {
        [Header(Sides)]
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BaseMap ("Base Colour", 2D) = "white" {}
        [NoScaleOffset][Normal] _NormalMap ("Normal", 2D) = "bump" {}
        [NoScaleOffset] _RoughnessMap ("Roughness", 2D) = "white" {}
        _Tiling ("Tile Size (metres per texture)", Float) = 3
        _NormalStrength ("Normal Strength", Range(0, 2)) = 1
        _RoughnessScale ("Roughness Multiplier", Range(0, 2)) = 1

        [Header(Top (surfaces facing up))]
        [Toggle(_TOP_SET)] _UseTop ("Use Top Set", Float) = 0
        _TopColor ("Top Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _TopBaseMap ("Top Base Colour", 2D) = "white" {}
        [NoScaleOffset][Normal] _TopNormalMap ("Top Normal", 2D) = "bump" {}
        [NoScaleOffset] _TopRoughnessMap ("Top Roughness", 2D) = "white" {}
        _TopTiling ("Top Tile Size (metres)", Float) = 3
        _TopThreshold ("Top Starts At (normal Y)", Range(0, 1)) = 0.6

        [Header(Blending)]
        _BlendSharpness ("Projection Blend Sharpness", Range(1, 16)) = 6
        _Variation ("Random Tint Variation Per Object", Range(0, 0.5)) = 0.08
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _Tiling;
            half _NormalStrength;
            half _RoughnessScale;
            half4 _TopColor;
            float _TopTiling;
            half _TopThreshold;
            half _BlendSharpness;
            half _Variation;
        CBUFFER_END

        TEXTURE2D(_BaseMap);        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_NormalMap);      SAMPLER(sampler_NormalMap);
        TEXTURE2D(_RoughnessMap);   SAMPLER(sampler_RoughnessMap);
        TEXTURE2D(_TopBaseMap);     SAMPLER(sampler_TopBaseMap);
        TEXTURE2D(_TopNormalMap);   SAMPLER(sampler_TopNormalMap);
        TEXTURE2D(_TopRoughnessMap);SAMPLER(sampler_TopRoughnessMap);

        float3 TriWeights(float3 n)
        {
            float3 w = pow(abs(n), _BlendSharpness);
            return w / max(w.x + w.y + w.z, 1e-5);
        }
        ENDHLSL

        // ------------------------------------------------------------------ Forward lit
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma shader_feature_local _TOP_SET
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // Triplanar sample of one texture set. Normal uses "whiteout" blending (Ben Golus).
            void SampleSet(TEXTURE2D_PARAM(baseTex, baseSmp), TEXTURE2D_PARAM(nrmTex, nrmSmp), TEXTURE2D_PARAM(rghTex, rghSmp),
                           float3 p, float3 n, float3 w, float tile,
                           out half3 albedo, out half3 normalWS, out half rough)
            {
                float s = 1.0 / max(tile, 0.01);
                float2 uvX = p.zy * s, uvY = p.xz * s, uvZ = p.xy * s;

                albedo = SAMPLE_TEXTURE2D(baseTex, baseSmp, uvX).rgb * w.x
                       + SAMPLE_TEXTURE2D(baseTex, baseSmp, uvY).rgb * w.y
                       + SAMPLE_TEXTURE2D(baseTex, baseSmp, uvZ).rgb * w.z;
                rough = SAMPLE_TEXTURE2D(rghTex, rghSmp, uvX).r * w.x
                      + SAMPLE_TEXTURE2D(rghTex, rghSmp, uvY).r * w.y
                      + SAMPLE_TEXTURE2D(rghTex, rghSmp, uvZ).r * w.z;

                half3 tX = UnpackNormalScale(SAMPLE_TEXTURE2D(nrmTex, nrmSmp, uvX), _NormalStrength);
                half3 tY = UnpackNormalScale(SAMPLE_TEXTURE2D(nrmTex, nrmSmp, uvY), _NormalStrength);
                half3 tZ = UnpackNormalScale(SAMPLE_TEXTURE2D(nrmTex, nrmSmp, uvZ), _NormalStrength);
                tX = half3(tX.xy + n.zy, abs(tX.z) * n.x);
                tY = half3(tY.xy + n.xz, abs(tY.z) * n.y);
                tZ = half3(tZ.xy + n.xy, abs(tZ.z) * n.z);
                normalWS = normalize(tX.zyx * w.x + tY.xzy * w.y + tZ.xyz * w.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 p = input.positionWS;
                float3 n = normalize(input.normalWS);
                float3 w = TriWeights(n);

                half3 albedo, nrm; half rough;
                SampleSet(TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap), TEXTURE2D_ARGS(_NormalMap, sampler_NormalMap),
                          TEXTURE2D_ARGS(_RoughnessMap, sampler_RoughnessMap), p, n, w, _Tiling, albedo, nrm, rough);
                albedo *= _BaseColor.rgb;

            #if defined(_TOP_SET)
                half topMask = smoothstep(_TopThreshold, min(_TopThreshold + 0.15, 1.0), n.y);
                if (topMask > 0.001)
                {
                    half3 tAlb, tNrm; half tRough;
                    float3 wTop = float3(0, 1, 0); // tops are flat enough for a single projection
                    SampleSet(TEXTURE2D_ARGS(_TopBaseMap, sampler_TopBaseMap), TEXTURE2D_ARGS(_TopNormalMap, sampler_TopNormalMap),
                              TEXTURE2D_ARGS(_TopRoughnessMap, sampler_TopRoughnessMap), p, n, wTop, _TopTiling, tAlb, tNrm, tRough);
                    albedo = lerp(albedo, tAlb * _TopColor.rgb, topMask);
                    nrm = normalize(lerp(nrm, tNrm, topMask));
                    rough = lerp(rough, tRough, topMask);
                }
            #endif

                // Small per-object brightness variation so repeated blocks don't look identical.
                float3 objPos = GetObjectToWorldMatrix()._m03_m13_m23;
                float h = frac(sin(dot(floor(objPos * 3.1), float3(12.9898, 78.233, 37.719))) * 43758.5453);
                albedo *= 1.0 + (h - 0.5) * 2.0 * _Variation;

                InputData inputData = (InputData)0;
                inputData.positionWS = p;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = nrm;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(p);
                inputData.shadowCoord = TransformWorldToShadowCoord(p);
                inputData.fogCoord = input.fogFactor;
                inputData.bakedGI = SampleSH(nrm);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surf = (SurfaceData)0;
                surf.albedo = albedo;
                surf.metallic = 0;
                surf.specular = half3(0, 0, 0);
                surf.smoothness = saturate(1.0 - rough * _RoughnessScale);
                surf.normalTS = half3(0, 0, 1);
                surf.occlusion = 1;
                surf.alpha = 1;

                half4 color = UniversalFragmentPBR(inputData, surf);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return half4(color.rgb, 1);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ Shadows
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                return ApplyShadowClamping(positionCS);
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        // ------------------------------------------------------------------ Depth (used by the fog and post effects)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        // ------------------------------------------------------------------ Depth + normals (SSAO)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings DNVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 DNFrag(Varyings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }
}
