Shader "Custom/SandStamp"
{
    Properties { _MainTex ("Source", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _StampUV; // xy = uv, z = radius in uv space

            float4 frag(v2f_img i) : SV_Target
            {
                float prev = tex2D(_MainTex, i.uv).r;
                float d = distance(i.uv, _StampUV.xy);
                float stamp = 1 - smoothstep(_StampUV.z * 0.5, _StampUV.z, d);
                return max(prev, stamp);
            }
            ENDCG
        }
    }
}