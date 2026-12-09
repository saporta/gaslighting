// Character sprite that keeps its drawn detail under the noir film filter.
// The default unlit sprite shader outputs the art at full brightness, so white hair/face/highlights clip to
// pure white after the B&W contrast. This shader:
//  - rolls bright values off with a soft shoulder (whites stay just below white, so detail survives),
//  - boosts line art / small detail with an unsharp mask (texture minus a blurrier mip),
// Works with SpriteRenderer (vertex colour, flipX, sorting). Material: Materials/PlayerSprite.mat
Shader "Gaslighting/CharacterSprite"
{
    Properties
    {
        [MainTexture] _MainTex ("Sprite", 2D) = "white" {}
        [MainColor] _Color ("Tint", Color) = (1, 1, 1, 1)
        _Exposure ("Exposure", Range(0.3, 1.5)) = 0.85
        _Knee ("Highlight Roll-off Starts At", Range(0.2, 1)) = 0.45
        _WhitePoint ("Brightest Output", Range(0.4, 1)) = 0.78
        _Detail ("Line / Detail Boost", Range(0, 3)) = 1.2
        _DetailBlur ("Detail Radius (mip bias)", Range(0.5, 4)) = 2
        _Gamma ("Midtone Gamma (>1 darker mids)", Range(0.6, 1.8)) = 1.1
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            Name "CharacterSprite"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Color;
                float _Exposure, _Knee, _WhitePoint, _Detail, _DetailBlur, _Gamma;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings Vert (Attributes i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                // SpriteRenderer flipX/flipY and colour come in as per-sprite data, not vertex data.
                SetUpSpriteInstanceProperties();
                float3 pos = UnityFlipSprite(i.positionOS.xyz, unity_SpriteProps.xy);
                Varyings o;
                o.positionCS = TransformObjectToHClip(pos);
                o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                o.color = i.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 Frag (Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half4 blur = SAMPLE_TEXTURE2D_BIAS(_MainTex, sampler_MainTex, i.uv, _DetailBlur);

                // Unsharp mask on colour (premultiply by alpha so the transparent border doesn't create halos).
                half3 c = tex.rgb;
                half3 cb = blur.a > 0.001 ? blur.rgb : c;
                c = max(c + (c - cb) * _Detail * tex.a, 0.0);

                c = pow(max(c, 1e-4), _Gamma) * _Exposure * i.color.rgb;

                // Soft shoulder: linear below the knee, then eases toward the white point instead of clipping.
                half3 over = max(c - _Knee, 0.0);
                half range = max(_WhitePoint - _Knee, 1e-3);
                c = min(c, _Knee) + range * (1.0 - exp(-over / range));


                return half4(c, tex.a * i.color.a);
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
