// One horizontal slice of the volumetric-looking fog. FogOfDarkness stacks several of these.
// Opacity is driven by animated noise and cut away by the global clear mask (_GaslightFogMask).
Shader "Gaslighting/FogLayer"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.09, 0.095, 0.11, 1)
        _NoiseScale ("Noise Scale", Float) = 0.12
        _Wind ("Wind (XY direction, Z speed)", Vector) = (1, 0.35, 0.35, 0)
        _NoiseContrast ("Noise Contrast", Range(0, 3)) = 1.4
        _ClearEdgeNoise ("Clear Edge Breakup", Range(0, 1)) = 0.15
        _MinOpacity ("Thin Patch Opacity", Range(0, 1)) = 0.35

        // Set per layer by FogOfDarkness through a MaterialPropertyBlock.
        [HideInInspector] _LayerT ("Layer T", Float) = 0
        [HideInInspector] _LayerAlpha ("Layer Alpha", Float) = 0.2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+50"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "FogLayer"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_GaslightFogMask);
            SAMPLER(sampler_GaslightFogMask);
            float4 _GaslightFogArea; // xy = world min (x,z), zw = 1 / world size
            float _GaslightFogGroundY;    // world height of the base ground (fallback when nothing is behind the fog)
            float _GaslightFogThickness;  // fog sits in a band this thick above whatever surface is behind it
            float _GaslightFogGroundBias; // thicker near the surface, thinner at the top of the band

            CBUFFER_START(UnityPerMaterial)
                float4 _FogColor;
                float _NoiseScale;
                float4 _Wind;
                float _NoiseContrast;
                float _ClearEdgeNoise;
                float _MinOpacity;
                float _LayerT;
                float _LayerAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0;
                float a = 0.5;
                [unroll]
                for (int i = 0; i < 4; i++)
                {
                    v += a * ValueNoise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return v;
            }

            Varyings vert (Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                float2 xz = i.positionWS.xz;

                float2 windDir = normalize(_Wind.xy + 1e-4);
                float2 drift = windDir * _Time.y * _Wind.z;

                float n1 = Fbm(xz * _NoiseScale + drift + _LayerT * 7.31);
                float n2 = Fbm(xz * _NoiseScale * 2.3 - drift * 1.7 + 3.1 + _LayerT * 2.7);
                float noise = saturate(((n1 * 0.7 + n2 * 0.3) - 0.5) * _NoiseContrast + 0.5);

                // Find the surface this fog fragment is drawn over (street, rooftop, upper level...) from the
                // depth buffer. The fog lives in a band above THAT surface, and is cleared where that surface is
                // lit, so it hugs every height level and lines up exactly with the light circles.
                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
            #if UNITY_REVERSED_Z
                bool hasSurface = rawDepth > 1e-5;
            #else
                bool hasSurface = rawDepth < 1.0 - 1e-5;
            #endif
                float3 surfaceWS;
                if (hasSurface)
                {
                    surfaceWS = ComputeWorldSpacePosition(screenUV, rawDepth, UNITY_MATRIX_I_VP);
                }
                else
                {
                    // Nothing rendered behind: follow the view ray down to the base ground.
                    float3 viewDir = unity_OrthoParams.w > 0.5
                        ? -UNITY_MATRIX_V[2].xyz
                        : normalize(i.positionWS - _WorldSpaceCameraPos);
                    surfaceWS = i.positionWS;
                    if (viewDir.y < -1e-3)
                        surfaceWS += viewDir * ((_GaslightFogGroundY - i.positionWS.y) / viewDir.y);
                }

                float above = i.positionWS.y - surfaceWS.y;
                float thickness = max(_GaslightFogThickness, 0.01);
                float band = step(-0.1, above) * (1.0 - smoothstep(thickness * 0.75, thickness, above));
                float bandWeight = lerp(1.0 + _GaslightFogGroundBias, 1.0 - _GaslightFogGroundBias, saturate(above / thickness));

                float2 uv = (surfaceWS.xz - _GaslightFogArea.xy) * _GaslightFogArea.zw;
                float clear = SAMPLE_TEXTURE2D(_GaslightFogMask, sampler_GaslightFogMask, uv).r;
                if (any(uv < 0) || any(uv > 1)) clear = 0;

                // Break up the edge of the cleared circle with the same noise so it looks like fog curling.
                float edge = clear * (1.0 - clear) * 4.0;
                clear = saturate(clear + (noise - 0.5) * _ClearEdgeNoise * edge);
                clear = smoothstep(0.0, 1.0, clear);

                float alpha = saturate(_LayerAlpha * bandWeight) * band * lerp(_MinOpacity, 1.0, noise) * (1.0 - clear);
                float3 col = _FogColor.rgb * lerp(0.75, 1.25, noise);

                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
