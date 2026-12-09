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
        _Brightness ("Brightness", Range(-0.5, 0.5)) = 0.5
        _Gamma ("Gamma", Range(0.5, 2)) = 1
        _Tint ("Tint (white = pure B&W)", Color) = (1, 1, 1, 1)
        _Clarity ("Local Contrast (separates dark shapes)", Range(0, 2)) = 0.7
        _ClarityRadius ("Local Contrast Radius (pixels)", Range(2, 40)) = 14
        _ClarityInDark ("Local Contrast Bias To Darks", Range(0, 1)) = 0.6

        [Header(Pixelation)]
        _PixelSize ("Pixel Size (screen pixels at 1080p, 1 = off)", Range(1, 8)) = 2
        _PixelGrain ("Grain Follows Pixels (0 = fine grain on top)", Range(0, 1)) = 1

        [Header(Film Grain)]
        _GrainIntensity ("Grain Intensity", Range(0, 0.3)) = 0.01
        _GrainSize ("Grain Size (pixels)", Range(0.5, 4)) = 1.2
        _GrainClumping ("Grain Clumping (0 = fine, 1 = blotchy)", Range(0, 1)) = 0.2
        _GrainFps ("Grain Frames Per Second", Range(1, 60)) = 10
        _GrainInLight ("Grain In Light (1 = same as in shadow)", Range(0, 1)) = 0.0
        _GrainLightStart ("Grain Fades From (brightness)", Range(0, 1)) = 0.12
        _GrainLightEnd ("Grain Fully Faded At (brightness)", Range(0, 1)) = 0.55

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
            float _PixelSize;
            float _PixelGrain;
            float _GaslightingSaturationBoost; // global, set by cutscenes (not a material property)
            float _Contrast;
            float _ContrastPivot;
            float _BlackLift;
            float _Brightness;
            float _Gamma;
            float4 _Tint;
            float _GrainIntensity;
            float _GrainSize;
            float _GrainFps;
            float _GrainClumping;
            float _GrainInLight;
            float _GrainLightStart;
            float _GrainLightEnd;
            float _Clarity;
            float _ClarityRadius;
            float _ClarityInDark;
            float _Flicker;
            float _Vignette;

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Smooth value noise (quintic interpolation), zero-mean, roughly -0.5..0.5.
            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float a = Hash12(i);
                float b = Hash12(i + float2(1, 0));
                float c = Hash12(i + float2(0, 1));
                float d = Hash12(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y) - 0.5;
            }

            // Film-like grain: overlapping "crystals" at two sizes instead of independent per-pixel static.
            float FilmGrain(float2 pixel, float frame)
            {
                // Each film frame gets its own random offset and a slight rotation so the pattern never repeats.
                float2 offset = float2(Hash12(float2(frame, 1.7)), Hash12(float2(frame, 9.3))) * 1000.0;
                float ang = Hash12(float2(frame, 4.1)) * 6.2831;
                float2x2 rot = float2x2(cos(ang), -sin(ang), sin(ang), cos(ang));
                float2 p = mul(rot, pixel / max(_GrainSize, 0.1)) + offset;

                float fine = ValueNoise(p);
                float clump = ValueNoise(p * 0.42 + 31.7);
                float n = lerp(fine, fine * 0.55 + clump * 0.9, _GrainClumping);
                // Smooth noise has a narrow spread; scale it up to match the old intensity range.
                return n * 1.2;
            }

            float LumAt(float2 uv)
            {
                return dot(SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb, float3(0.2126, 0.7152, 0.0722));
            }

            float4 Frag (Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;

                // Pixelation: snap to blocks of _PixelSize pixels (scaled to the screen height, so it looks the
                // same at any resolution) and read each block's centre.
                float block = max(1.0, round(_PixelSize * _ScreenParams.y / 1080.0));
                float2 pixel = uv * _ScreenParams.xy;
                float2 blockPixel = (floor(pixel / block) + 0.5) * block;
                float2 screenUv = uv;
                if (block > 1.0) uv = blockPixel / _ScreenParams.xy;
                float3 col = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_PointClamp, uv).rgb;

                // Black & white.
                float lum = dot(col, float3(0.2126, 0.7152, 0.0722));

                // Local contrast ("clarity"): push each pixel away from the average of its surroundings, in
                // display space and mostly in the darks, so dark architecture separates from the dark haze.
                if (_Clarity > 0.001)
                {
                    float2 px = _ClarityRadius / _ScreenParams.xy;
                    float avg = 0;
                    avg += LumAt(uv + px * float2( 1.0,  0.0)) + LumAt(uv + px * float2(-1.0,  0.0));
                    avg += LumAt(uv + px * float2( 0.0,  1.0)) + LumAt(uv + px * float2( 0.0, -1.0));
                    avg += LumAt(uv + px * float2( 0.5,  0.5)) + LumAt(uv + px * float2(-0.5,  0.5));
                    avg += LumAt(uv + px * float2( 0.5, -0.5)) + LumAt(uv + px * float2(-0.5, -0.5));
                    avg /= 8.0;
                    float g = pow(max(lum, 0.0), 1.0 / 2.2);
                    float gAvg = pow(max(avg, 0.0), 1.0 / 2.2);
                    float darkBias = lerp(1.0, 1.0 - smoothstep(0.25, 0.7, g), _ClarityInDark);
                    g = max(g + (g - gAvg) * _Clarity * darkBias, 0.0);
                    lum = pow(g, 2.2);
                }
                // Contrast around a low pivot (scaled in ratio, not offset) so very dark areas stay very dark
                // instead of being clipped to pure black.
                lum = _ContrastPivot * pow(max(lum, 0.0) / _ContrastPivot, _Contrast) + _Brightness;
                lum = pow(saturate(lum), _Gamma);
                lum = _BlackLift + lum * (1.0 - _BlackLift);

                // Film frame index: grain and flicker change at the film's frame rate, not every render frame.
                float frame = floor(_Time.y * _GrainFps);

                // Grain is added in display (gamma) space, so it looks even to the eye instead of fizzing in the
                // darks, and fades out where the image is lit.
                float display = pow(saturate(lum), 1.0 / 2.2);
                float lightFade = lerp(1.0, _GrainInLight, smoothstep(_GrainLightStart, max(_GrainLightEnd, _GrainLightStart + 0.01), display));
                float n = FilmGrain(lerp(pixel, floor(pixel / block) * block, _PixelGrain), frame);
                display += n * _GrainIntensity * lightFade;
                lum = pow(saturate(display), 2.2);

                // Exposure flicker.
                lum *= 1.0 + (Hash12(float2(frame, 3.1)) - 0.5) * 2.0 * _Flicker;

                // Vignette.
                float2 d = screenUv - 0.5;
                lum *= saturate(1.0 - dot(d, d) * _Vignette * 1.6);

                lum = saturate(lum);
                float3 bw = lum * _Tint.rgb;
                float3 result = lerp(bw, col * (lum / max(dot(col, float3(0.2126, 0.7152, 0.0722)), 1e-4)), saturate(_Saturation + _GaslightingSaturationBoost));
                return float4(result, 1);
            }
            ENDHLSL
        }
    }
}
