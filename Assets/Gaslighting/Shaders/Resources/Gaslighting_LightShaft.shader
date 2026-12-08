// Visible cone of lamp light in the hazy air. Additive, soft at the silhouette, fades where it meets
// geometry (depth fade) and drifts with slow "dust" noise. Driven by Scripts/World/LightShaft.cs.
Shader "Gaslighting/LightShaft"
{
    Properties
    {
        _Color ("Color (set per lamp)", Color) = (1, 0.8, 0.6, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.12
        _EdgePower ("Edge Softness", Range(0.5, 8)) = 3.5
        _TopBoost ("Brighter Near The Bulb", Range(0, 4)) = 1.5
        _DepthFade ("Depth Fade (m)", Range(0.05, 3)) = 0.8
        _DustScale ("Dust Scale", Range(0.05, 3)) = 0.6
        _DustSpeed ("Dust Speed", Range(0, 2)) = 0.25
        _DustAmount ("Dust Amount", Range(0, 1)) = 0.55
        _LengthFade ("Fade In (x..y) / Out (z..w) along the cone (set per light)", Vector) = (0, 0.2, 0.25, 0.85)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+60" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "LightShaft"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity, _EdgePower, _TopBoost, _DepthFade, _DustScale, _DustSpeed, _DustAmount;
                float4 _LengthFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings Vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                return o;
            }

            float Hash(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise(float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1,0,0)), f.x), lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x), lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            float SceneEyeDepth(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                        raw = 1.0 - raw;
                    #endif
                    return lerp(_ProjectionParams.y, _ProjectionParams.z, raw);
                }
                return LinearEyeDepth(raw, _ZBufferParams);
            }

            half4 Frag (Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 v = GetWorldSpaceNormalizeViewDir(i.positionWS);
                // Facing the camera = looking through more of the cone; silhouettes fade out.
                float edge = pow(saturate(abs(dot(n, v))), _EdgePower);

                // Brighter near the bulb, fading toward the ground.
                float along = i.uv.y;
                // Soft at both ends: no hard tip at the bulb, gone well before the ground, so the cone never reads as a triangle.
                float lenFade = (1.0 + _TopBoost * (1.0 - along) * (1.0 - along)) * smoothstep(_LengthFade.x, _LengthFade.y, along) * (1.0 - smoothstep(_LengthFade.z, _LengthFade.w, along));

                float3 p = i.positionWS * _DustScale + float3(0.0, -_Time.y * _DustSpeed, _Time.y * _DustSpeed * 0.4);
                float dust = Noise(p) * 0.6 + Noise(p * 2.3 + 11.7) * 0.4;
                dust = lerp(1.0, dust * 1.6, _DustAmount);

                // Soft where the cone passes through geometry (no hard intersection lines).
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float fragEye = -TransformWorldToView(i.positionWS).z;
                float fade = saturate((SceneEyeDepth(suv) - fragEye) / _DepthFade);

                float a = edge * lenFade * dust * fade * _Intensity * 0.5; // * 0.5: both faces are drawn
                return half4(_Color.rgb * a, 0);
            }
            ENDHLSL
        }
    }
}
