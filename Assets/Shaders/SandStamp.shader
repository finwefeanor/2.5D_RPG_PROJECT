// Draws trail stamps into the sand trail map (used by SandTrailPainter with Graphics.Blit).
// R = groove (pressed down), G = rim (sand pushed up beside the groove).
// One blit moves the old map along with the window, lets it crumble and draws up to MAX_STAMPS
// footprints (a short segment, heel to toe). Noise in world space gives them broken edges.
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
            float4 _Shift;                    // xy = how far the window moved since the last blit, UV
            float4 _Window;                   // xy = world XZ of the window's corner, z = its size in metres

            float Hash(float2 p)
            {
                p = p - floor(p / 289.0) * 289.0;
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float DistanceToSegment(float2 p, float2 a, float2 b)
            {
                float2 ab = b - a;
                float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 1e-10));
                return length(p - (a + ab * t));
            }

            float4 frag(v2f_img i) : SV_Target
            {
                float2 world = _Window.xy + i.uv * _Window.z;
                float grains = Noise(world * 9.0);

                // Part of a print goes first, the rest follows: it crumbles instead of dimming evenly.
                float2 from = i.uv + _Shift.xy;
                float2 inside = step(0.0, from) * step(from, 1.0);
                float2 previous = tex2Dlod(_MainTex, float4(from, 0, 0)).rg * inside.x * inside.y;
                previous = max(previous - _Fade * (0.6 + grains * 1.2), 0.0);

                float edge = (grains - 0.5) * 0.05 / _Window.z;   // +-2.5 cm

                float groove = 0.0;
                float rim = 0.0;
                int count = (int)_StampCount;
                for (int s = 0; s < MAX_STAMPS; s++)
                {
                    if (s >= count) break;
                    float d = DistanceToSegment(i.uv, _StampSegment[s].xy, _StampSegment[s].zw) + edge;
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
