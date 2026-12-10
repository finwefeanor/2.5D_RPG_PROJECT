// Draws trail stamps into the sand trail map (used by SandTrailPainter with Graphics.Blit).
// R = groove (pressed down), G = rim (sand pushed up beside the groove).
// One blit draws up to MAX_STAMPS segments (from last position to current position), so a fast
// character leaves a continuous line instead of separate dots.
Shader "Hidden/RPG/SandStamp"
{
    Properties
    {
        _MainTex ("Previous Trail Map", 2D) = "black" {}
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            #define MAX_STAMPS 16   // keep in sync with SandTrailPainter.MaxStampsPerPass

            sampler2D _MainTex;
            float4 _StampSegment[MAX_STAMPS]; // xy = from, zw = to (trail map UV)
            float4 _StampShape[MAX_STAMPS];   // x = groove radius, y = rim width (both UV), z = strength
            float _StampCount;
            float _Fade;                      // subtracted from the old map (sand slowly refills)

            float DistanceToSegment(float2 p, float2 a, float2 b)
            {
                float2 ab = b - a;
                float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-10));
                return length(p - (a + ab * t));
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 previous = max(tex2D(_MainTex, i.uv).rg - _Fade, 0.0);

                float groove = 0.0;
                float rim = 0.0;
                int count = (int)_StampCount;
                for (int s = 0; s < MAX_STAMPS; s++)
                {
                    if (s >= count) break;
                    float d = DistanceToSegment(i.uv, _StampSegment[s].xy, _StampSegment[s].zw);
                    float radius = _StampShape[s].x;
                    float rimWidth = _StampShape[s].y;
                    float strength = _StampShape[s].z;
                    groove = max(groove, (1.0 - smoothstep(radius * 0.35, radius, d)) * strength);
                    float ring = smoothstep(radius * 0.55, radius, d) * (1.0 - smoothstep(radius, radius + rimWidth, d));
                    rim = max(rim, ring * strength);
                }

                // A fresh groove pushes away old rims under it.
                float newGroove = max(previous.r, groove);
                float newRim = max(previous.g * (1.0 - groove), rim);
                return float4(newGroove, newRim, 0.0, 1.0);
            }
            ENDCG
        }
    }
}
