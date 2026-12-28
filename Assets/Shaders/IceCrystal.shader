// RPG/Ice Crystal - the spikes of Frost Nova and around a frozen enemy's feet (URP 17, Forward+).
//
// Works only with the meshes built by IceMesh.cs, which store in TEXCOORD0:
//   xyz = the spike's foot (object space), w = when it grows (0 = first, 1 = last)
// So one mesh holds a whole ring and still grows as a wave while _Grow goes 0 -> 1.
Shader "RPG/Ice Crystal"
{
    Properties
    {
        _DeepColor ("Colour at the Foot", Color) = (0.10, 0.38, 0.80, 1)
        _TipColor ("Colour at the Tip", Color) = (0.80, 0.95, 1, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.9
        _RimStrength ("Rim Strength", Range(0, 3)) = 0.9
        _Gloss ("Glint", Range(0, 3)) = 1.5
        _Glow ("Own Light", Range(0, 1)) = 0.25

        [Header(Set by the scripts)]
        _Grow ("Grow", Range(0, 1)) = 1
        _Fade ("Fade", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" "DisableBatching" = "True" }

        Pass
        {
            Name "IceCrystal"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _TipColor;
                half  _Opacity;
                half  _RimStrength;
                half  _Gloss;
                half  _Glow;
                half  _Grow;
                half  _Fade;
            CBUFFER_END

            #include "FrostCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 foot       : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half2  heightFog  : TEXCOORD2;   // x = 0 foot, 1 = about 0.7 m up; y = fog
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                // Each spike shoots up a little too far, then settles.
                half t = saturate((_Grow * 1.35 - input.foot.w) / 0.35);
                half size = t * (1.0 + 0.9 * t * (1.0 - t)) * (1.0 - _Fade * 0.6);
                float3 fromFoot = input.positionOS.xyz - input.foot.xyz;

                float3 positionWS = TransformObjectToWorld(input.foot.xyz + fromFoot * size);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.heightFog = half2(saturate(fromFoot.y / 0.7), ComputeFogFactor(output.positionCS.z));
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half rim = pow(1.0 - saturate(dot(normalWS, viewWS)), 2.5) * _RimStrength;
                half streak = FrostNoise(input.positionWS * float3(9.0, 3.0, 9.0));

                half3 colour = lerp(_DeepColor.rgb, _TipColor.rgb,
                                    saturate(input.heightFog.x + rim * 0.5 + (streak - 0.5) * 0.45));
                colour = FrostLight(colour, normalWS, viewWS, input.positionWS, _Gloss, _Glow);
                colour = MixFog(colour, InitializeInputDataFog(float4(input.positionWS, 1.0), input.heightFog.y));
                return half4(colour, _Opacity * (1.0 - _Fade));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
