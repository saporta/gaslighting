// Soft camera-facing halo of light in the air (lantern / bulb glow). Additive with depth fade.
// Driven by Scripts/World/LightGlow.cs (_Color and _Size per object).
Shader "Gaslighting/LightGlow"
{
    Properties
    {
        _Color ("Color (set per light)", Color) = (1, 0.8, 0.6, 1)
        _Size ("Size (m, set per light)", Float) = 1.5
        _Intensity ("Intensity", Range(0, 4)) = 0.5
        _Falloff ("Falloff", Range(1, 12)) = 4
        _Core ("Hot Core", Range(0, 4)) = 1.2
        _DepthFade ("Depth Fade (m)", Range(0.05, 3)) = 0.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+61" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "LightGlow"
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
                float _Size, _Intensity, _Falloff, _Core, _DepthFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings Vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Varyings o;
                float3 center = TransformObjectToWorld(float3(0, 0, 0));
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                // Pull the quad a bit toward the camera so it isn't cut by the character/bulb it surrounds.
                float3 toCam = -UNITY_MATRIX_V[2].xyz;
                o.positionWS = center + (right * i.positionOS.x + up * i.positionOS.y) * _Size + toCam * (_Size * 0.35);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = i.uv;
                return o;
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
                float r = length(i.uv - 0.5) * 2.0;
                float glow = exp(-r * r * _Falloff) + _Core * exp(-r * r * _Falloff * 6.0);
                glow *= saturate(1.0 - r);

                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                float fragEye = -TransformWorldToView(i.positionWS).z;
                float fade = saturate((SceneEyeDepth(suv) - fragEye) / _DepthFade);

                return half4(_Color.rgb * glow * fade * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
