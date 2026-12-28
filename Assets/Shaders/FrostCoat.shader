// RPG/Frost Coat - the ice on a frozen enemy (URP 17, Forward+).
//
// An EXTRA material on top of the enemy's own ones: FrozenLook adds it while the enemy is
// frozen and takes it off again, so the enemy's materials are never touched.
//   - climbs from the feet to the head while _Cover goes 0 -> 1
//   - blue ice with white frost patches and thin cracks, bright at the silhouette
//   - _Crack 0 -> 1 lights the cracks up just before the ice breaks
Shader "RPG/Frost Coat"
{
    Properties
    {
        _IceColor ("Ice Colour", Color) = (0.22, 0.52, 0.86, 1)
        _FrostColor ("Frost Colour", Color) = (0.82, 0.95, 1, 1)
        _Opacity ("Opacity (0 = enemy fully visible)", Range(0, 1)) = 0.82
        _Thickness ("Thickness (m)", Range(0, 0.1)) = 0.018
        _PatternScale ("Frost Pattern (per m)", Float) = 6
        _FrostAmount ("Frost Amount", Range(0, 1)) = 0.5
        _RimPower ("Rim Width (lower = wider)", Range(0.5, 6)) = 2.2
        _RimStrength ("Rim Strength", Range(0, 3)) = 1.1
        _Gloss ("Glint", Range(0, 3)) = 1.2
        _Glow ("Own Light", Range(0, 1)) = 0.25

        [Header(Set by FrozenLook)]
        _Cover ("Cover", Range(0, 1)) = 1
        _Crack ("Crack", Range(0, 1)) = 0
        _FeetY ("Feet (world Y)", Float) = 0
        _BodyHeight ("Body Height (m)", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "DisableBatching" = "True" }

        Pass
        {
            Name "FrostCoat"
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
                float _Thickness;
                float _PatternScale;
                half  _FrostAmount;
                half  _RimPower;
                half  _RimStrength;
                half  _Gloss;
                half  _Glow;
                half  _Cover;
                half  _Crack;
                float _FeetY;
                float _BodyHeight;
            CBUFFER_END

            #include "FrostCommon.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                float3 pattern    : TEXCOORD2;   // moves with the body, in metres
                half   fog        : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                half3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.pattern = positionWS - GetObjectToWorldMatrix()._m03_m13_m23;
                positionWS += normalWS * _Thickness;
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 p = input.pattern * _PatternScale;

                float coarse = FrostNoise(p);
                float fine = FrostNoise(p * 2.7 + 11.3);

                // Climbing edge: ragged, with a white line of fresh frost on it.
                float height = (input.positionWS.y - _FeetY) / max(_BodyHeight, 0.01);
                float edge = _Cover * 1.45 - saturate(height) - coarse * 0.35;
                half mask = smoothstep(0.0, 0.06, edge);
                half fresh = mask * (1.0 - smoothstep(0.06, 0.25, edge)) * (1.0 - smoothstep(0.95, 1.0, _Cover));

                // Snowy on top, patchy elsewhere.
                half frost = smoothstep(0.6 - _FrostAmount * 0.4, 1.3 - _FrostAmount * 0.4,
                                        coarse * 0.35 + fine * 0.35 + max(normalWS.y, 0.0) * 0.45);
                // Cracks: the flat plate pattern pushed slantwise through the body.
                float2 slice = float2(p.x + p.z * 0.8, p.y - p.z * 0.45) * 0.38 + (fine - 0.5) * float2(0.12, 0.12);
                half crack = 1.0 - smoothstep(0.01, 0.05, FrostCracks(slice).x);
                half rim = pow(1.0 - saturate(dot(normalWS, viewWS)), _RimPower) * _RimStrength;

                half white = saturate(frost * 0.8 + crack * (0.35 + _Crack) + rim * 0.6 + fresh);
                half3 colour = lerp(_IceColor.rgb, _FrostColor.rgb, white);
                colour = FrostLight(colour, normalWS, viewWS, input.positionWS, _Gloss, _Glow + _Crack * (crack + 0.3));

                half alpha = mask * saturate(lerp(_Opacity, 1.0, white * 0.7));
                colour = MixFog(colour, InitializeInputDataFog(float4(input.positionWS, 1.0), input.fog));
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
