// RPG/Ground Ice - the frozen ground of Frost Nova (URP 17, Forward+).
//
// On the disc that GroundIce.cs lays over the ground. TEXCOORD0 = metres from the centre.
//   - _Spread 0 -> 1: the ice runs outward with a ragged, bright front
//   - cracked plates, a second layer of cracks deeper in the ice, white frost at the edge
//   - _Melt 0 -> 1: it dissolves, the rim first
Shader "RPG/Ground Ice"
{
    Properties
    {
        _IceColor ("Ice Colour", Color) = (0.32, 0.58, 0.80, 1)
        _FrostColor ("Frost Colour", Color) = (0.88, 0.96, 1, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.8
        _PlateScale ("Plates (per m)", Float) = 0.75
        _CrackWidth ("Crack Width", Range(0.005, 0.2)) = 0.03
        _FrostAmount ("Frost Amount", Range(0, 1)) = 0.5
        _Gloss ("Glint", Range(0, 3)) = 1.2
        _Glow ("Own Light", Range(0, 1)) = 0.2

        [Header(Set by GroundIce)]
        _Radius ("Radius (m)", Float) = 4
        _Spread ("Spread", Range(0, 1)) = 1
        _Melt ("Melt", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" "DisableBatching" = "True" }

        Pass
        {
            Name "GroundIce"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _IceColor;
                half4 _FrostColor;
                half  _Opacity;
                float _PlateScale;
                half  _CrackWidth;
                half  _FrostAmount;
                half  _Gloss;
                half  _Glow;
                float _Radius;
                half  _Spread;
                half  _Melt;
            CBUFFER_END

            #include "FrostCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 metres     : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                float3 metresFog  : TEXCOORD2;   // xy = metres from the centre, z = fog
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.metresFog = float3(input.metres, ComputeFogFactor(output.positionCS.z));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 m = input.metresFog.xy;
                float2 w = input.positionWS.xz;   // world pattern: two novas never look the same
                half3 normalWS = normalize(input.normalWS);
                half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float r = length(m) / max(_Radius, 0.01);
                float2 way = m / max(length(m), 0.001);

                // Ragged border: long fingers around the circle plus small teeth.
                float fingers = FrostNoise(float3(way * 4.5, 3.1));
                float teeth = FrostNoise(float3(w * 5.0, 7.7));
                float border = _Spread * (0.82 + 0.2 * fingers + 0.1 * teeth);
                float inside = border - r;   // > 0 = ice
                half mask = smoothstep(0.0, 0.03, inside);

                // Melting: holes open, first at the rim.
                float clouds = FrostNoise(float3(w * 1.6, 1.3)) * 0.65 + teeth * 0.35;
                float left = clouds * 0.5 + (1.0 - saturate(r)) * 0.5;
                mask *= smoothstep(_Melt * 1.3 - 0.3, _Melt * 1.3, left);

                // Cracks on top, and a dimmer layer below that slides with the camera (looks thick).
                float2 bend = float2(0.12, 0.12) * (teeth - 0.5);   // straight breaks, just not ruler-straight
                float2 top = FrostCracks(w * _PlateScale + bend);
                float2 below = w - viewWS.xz / max(viewWS.y, 0.3) * 0.22;
                float2 deep = FrostCracks(below * _PlateScale * 1.7 + 9.4 + bend);
                half crack = 1.0 - smoothstep(_CrackWidth * 0.3, _CrackWidth, top.x);
                half deepCrack = 1.0 - smoothstep(0.0, _CrackWidth * 2.5, deep.x);

                // Frost: thick at the border, and streaks that shot out from the middle.
                float streaks = FrostNoise(float3(way * 16.0, r * 2.5)) * 0.6 + FrostNoise(float3(way * 37.0, r * 4.0)) * 0.4;
                half frost = smoothstep(0.95 - _FrostAmount * 0.6, 1.45 - _FrostAmount * 0.6,
                                        clouds * 0.45 + streaks * 0.5 * saturate(r * 3.0) + smoothstep(0.3, 1.0, r) * 0.6);
                half front = mask * (1.0 - smoothstep(0.03, 0.14, inside));

                half white = saturate(frost * 0.8 + crack * 0.7 + deepCrack * 0.15 + front * 0.9
                                      + (top.y - 0.4) * 0.3);
                half3 colour = lerp(_IceColor.rgb, _FrostColor.rgb, white);

                // Every plate lies a little differently, so they catch the sun one by one.
                normalWS = normalize(normalWS + half3(top.y - 0.5, 0.0, frac(top.y * 7.3) - 0.5) * 0.18);
                colour = FrostLight(colour, normalWS, viewWS, input.positionWS, _Gloss,
                                    _Glow + front * (1.0 - _Spread) * 1.5);

                half alpha = mask * lerp(_Opacity, 1.0, white * 0.6);
                colour = MixFog(colour, InitializeInputDataFog(float4(input.positionWS, 1.0), input.metresFog.z));
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
