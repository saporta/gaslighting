// Full-screen black & white "old film" compositor: grayscale, contrast, animated film grain,
// subtle exposure flicker and vignette. Runs through URP's Full Screen Pass Renderer Feature
// (installed on the project's renderers by Tools > Gaslighting > Install Noir Film Compositor).
// Tweak everything on the material: Assets/Gaslighting/Materials/NoirFilmCompositor.mat
Shader "Gaslighting/NoirFilmCompositor"
{
    Properties
    {
        [Header(Black and White)]
        _Saturation ("Saturation (0 = B&W)", Range(0, 1)) = 0
        _Contrast ("Contrast", Range(0.5, 2)) = 1.25
        _ContrastPivot ("Contrast Pivot (lower keeps darks visible)", Range(0.01, 0.5)) = 0.18
        _BlackLift ("Black Lift (darkest value)", Range(0, 0.1)) = 0.025
        _Brightness ("Brightness", Range(-0.5, 0.5)) = 0
        _Gamma ("Gamma", Range(0.5, 2)) = 1
        _Tint ("Tint (white = pure B&W)", Color) = (1, 1, 1, 1)

        [Header(Film Grain)]
        _GrainIntensity ("Grain Intensity", Range(0, 0.3)) = 0.06
        _GrainSize ("Grain Size (pixels)", Range(0.5, 4)) = 1
        _GrainFps ("Grain Frames Per Second", Range(1, 60)) = 24
        _GrainResponse ("Grain In Darks vs Mids (0 = even)", Range(0, 1)) = 0.3

        [Header(Old Film)]
        _Flicker ("Exposure Flicker", Range(0, 0.3)) = 0.05
        _Vignette ("Vignette", Range(0, 2)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "NoirFilm"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Saturation;
            float _Contrast;
            float _ContrastPivot;
            float _BlackLift;
            float _Brightness;
            float _Gamma;
            float4 _Tint;
            float _GrainIntensity;
            float _GrainSize;
            float _GrainFps;
            float _GrainResponse;
            float _Flicker;
            float _Vignette;

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float4 Frag (Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb;

                // Black & white.
                float lum = dot(col, float3(0.2126, 0.7152, 0.0722));
                // Contrast around a low pivot (scaled in ratio, not offset) so very dark areas stay very dark
                // instead of being clipped to pure black.
                lum = _ContrastPivot * pow(max(lum, 0.0) / _ContrastPivot, _Contrast) + _Brightness;
                lum = pow(saturate(lum), _Gamma);
                lum = _BlackLift + lum * (1.0 - _BlackLift);

                // Film frame index: grain and flicker change at the film's frame rate, not every render frame.
                float frame = floor(_Time.y * _GrainFps);

                // Grain: two hashed samples averaged -> softer, more film-like distribution.
                float2 cell = floor(uv * _ScreenParams.xy / _GrainSize);
                float n = (Hash12(cell + frame * 37.17) + Hash12(cell * 1.37 + frame * 11.31 + 7.7)) * 0.5 - 0.5;
                float response = lerp(1.0, saturate(1.0 - lum) * 1.6, _GrainResponse);
                lum += n * _GrainIntensity * response;

                // Exposure flicker.
                lum *= 1.0 + (Hash12(float2(frame, 3.1)) - 0.5) * 2.0 * _Flicker;

                // Vignette.
                float2 d = uv - 0.5;
                lum *= saturate(1.0 - dot(d, d) * _Vignette * 1.6);

                lum = saturate(lum);
                float3 bw = lum * _Tint.rgb;
                float3 result = lerp(bw, col * (lum / max(dot(col, float3(0.2126, 0.7152, 0.0722)), 1e-4)), _Saturation);
                return float4(result, 1);
            }
            ENDHLSL
        }
    }
}
