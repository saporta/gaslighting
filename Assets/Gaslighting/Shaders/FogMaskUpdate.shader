// Updates the persistent "clearness" mask used by the fog layers.
// R channel: 0 = full fog, 1 = fully cleared.
// Every frame the previous mask is blended toward the target produced by all active FogRevealers:
// it clears quickly where a light is, and slowly regrows (fog rolls back in) where the light has left.
Shader "Hidden/Gaslighting/FogMaskUpdate"
{
    Properties
    {
        _MainTex ("Previous Mask", 2D) = "black" {}
    }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define MAX_REVEALERS 32

            sampler2D _MainTex;
            float4 _Area;                       // xy = world min (x,z), zw = 1 / world size
            float4 _Revealers[MAX_REVEALERS];   // x,z = world pos, z = radius, w = strength
            float _RevealerCount;
            float _ClearStep;
            float _RegrowStep;
            float _RevealerEdge[MAX_REVEALERS]; // soft-edge fraction of radius per revealer

            float4 frag (v2f_img i) : SV_Target
            {
                float prev = tex2D(_MainTex, i.uv).r;
                float2 world = _Area.xy + i.uv / _Area.zw;

                float target = 0;
                int count = (int)_RevealerCount;
                [loop]
                for (int k = 0; k < MAX_REVEALERS; k++)
                {
                    if (k >= count) break;
                    float4 r = _Revealers[k];
                    float d = distance(world, r.xy);
                    float inner = r.z * (1.0 - max(_RevealerEdge[k], 0.001));
                    float v = 1.0 - smoothstep(inner, r.z, d);
                    target = max(target, v * r.w);
                }

                float result = target > prev
                    ? min(prev + _ClearStep, target)
                    : max(prev - _RegrowStep, target);

                return float4(result, result, result, 1);
            }
            ENDCG
        }
    }
}
