// RPG/Sand - stylized desert sand for URP 17 (Unity 6.5), Forward+.
//
// Everything is procedural (no textures to assign):
//   - colour: base + large soft patches + fine grain (world space, so it never stretches)
//   - wind ripples: normal only, asymmetric profile, fade out when too fine for the screen
//   - sparkle: tiny glints that only show in direct sun
//   - trails: grooves + pushed-up rims read from _SandTrailMap (SandTrailPainter)
//   - wet band: darker, smoother sand below _WetHeight (for a shoreline later)
// Big dunes are real geometry (SandGround), so they light and collide correctly.
Shader "RPG/Sand"
{
    Properties
    {
        [Header(Colour)]
        _BaseColor ("Sand Colour", Color) = (0.886, 0.757, 0.561, 1)
        _ShadeColor ("Patch Colour", Color) = (0.80, 0.63, 0.43, 1)
        _ToneScale ("Patch Size (m)", Float) = 20
        _ToneStrength ("Patch Strength", Range(0, 1)) = 0.7
        _GrainScale ("Grain Size (per m)", Float) = 7
        _GrainStrength ("Grain Strength", Range(0, 0.3)) = 0.03
        _Smoothness ("Smoothness", Range(0, 1)) = 0.12

        [Header(Wind Ripples)]
        _RippleWavelength ("Ripple Spacing (m)", Float) = 0.7
        _RippleAngle ("Wind Angle (deg, 0 = +X)", Range(0, 180)) = 35
        _RippleWarp ("Ripple Warp", Range(0, 2)) = 0.8
        _RippleStrength ("Ripple Strength", Range(0, 2)) = 0.35

        [Header(Sparkle)]
        _SparkleScale ("Sparkle Cells (per m)", Float) = 12
        _SparkleDensity ("Sparkle Density", Range(0, 1)) = 0.05
        _SparkleIntensity ("Sparkle Intensity", Float) = 0.6

        [Header(Trails from SandTrailPainter)]
        _TrailColor ("Groove Colour", Color) = (0.70, 0.55, 0.37, 1)
        _TrailDepth ("Groove Depth (m)", Range(0, 0.3)) = 0.07
        _TrailRimHeight ("Rim Height (m)", Range(0, 0.2)) = 0.035
        _TrailNormalStrength ("Groove Shading", Range(0, 4)) = 1.5
        [Toggle(_TRAIL_DISPLACE)] _TrailDisplace ("Move Vertices (dense mesh only)", Float) = 0

        [Header(Wet Sand)]
        _WetColor ("Wet Colour", Color) = (0.62, 0.50, 0.36, 1)
        _WetHeight ("Wet Below Height (world Y)", Float) = -100
        _WetBlend ("Wet Blend (m)", Float) = 0.3
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadeColor;
            float _ToneScale;
            half  _ToneStrength;
            float _GrainScale;
            half  _GrainStrength;
            half  _Smoothness;
            float _RippleWavelength;
            float _RippleAngle;
            half  _RippleWarp;
            half  _RippleStrength;
            float _SparkleScale;
            half  _SparkleDensity;
            half  _SparkleIntensity;
            half4 _TrailColor;
            float _TrailDepth;
            float _TrailRimHeight;
            half  _TrailNormalStrength;
            half4 _WetColor;
            float _WetHeight;
            float _WetBlend;
        CBUFFER_END

        // Globals set by SandTrailPainter (not per material).
        // R = groove (0-1), G = rim (0-1).
        TEXTURE2D(_SandTrailMap);
        SAMPLER(sampler_SandTrailMap);
        // xy = world XZ of the map's corner, z = size in metres (0 = no painter), w = metres per texel
        float4 _SandTrailArea;

        float2 TrailUV(float3 positionWS)
        {
            return (positionWS.xz - _SandTrailArea.xy) / max(_SandTrailArea.z, 1e-4);
        }

        // 1 inside the painted square (it follows the player), fading out towards its border.
        // 0 outside or when there is no painter.
        float TrailInside(float2 uv)
        {
            float2 border = min(uv, 1.0 - uv);
            float2 inside = saturate(border / 0.08);
            return inside.x * inside.y * step(1e-4, _SandTrailArea.z);
        }

        // Height offset in metres: grooves go down, rims go up (a fresh groove flattens old rims).
        float TrailHeight(float2 grooveRim)
        {
            return grooveRim.y * (1.0 - grooveRim.x) * _TrailRimHeight - grooveRim.x * _TrailDepth;
        }

        float3 ApplyTrailDisplacement(float3 positionWS, float3 normalWS)
        {
        #if defined(_TRAIL_DISPLACE)
            float2 uv = TrailUV(positionWS);
            float2 grooveRim = SAMPLE_TEXTURE2D_LOD(_SandTrailMap, sampler_SandTrailMap, uv, 0).rg * TrailInside(uv);
            positionWS += normalWS * TrailHeight(grooveRim);
        #endif
            return positionWS;
        }
        ENDHLSL

        // ------------------------------------------------------------------ colour + lighting
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SandVert
            #pragma fragment SandFrag

            #pragma shader_feature_local _TRAIL_DISPLACE

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS              : SV_POSITION;
                float3 positionWS              : TEXCOORD0;
                half3  normalWS                : TEXCOORD1;
                half4  fogFactorAndVertexLight : TEXCOORD2; // x = fog, yzw = vertex lights
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // --- noise ----------------------------------------------------------------
            float Hash21(float2 p)
            {
                p = p - floor(p / 289.0) * 289.0;   // keep the numbers small (mobile precision)
                p = frac(p * float2(0.1031, 0.1030));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                [unroll]
                for (int i = 0; i < 3; i++)
                {
                    v += a * ValueNoise(p);
                    p = p * 2.03 + 17.1;
                    a *= 0.5;
                }
                return v / 0.875;
            }

            // Wind ripples. Returns the slope (d height / d xz) and the 0-1 height for tinting.
            // Profile: long gentle windward side, short steep lee side, broken into short crests.
            float2 Ripples(float2 xz, out float height)
            {
                float angle = radians(_RippleAngle);
                float2 dir = float2(cos(angle), sin(angle));
                float2 side = float2(-dir.y, dir.x);
                float wavelength = max(_RippleWavelength, 0.05);

                float warp = (ValueNoise(xz * 0.25) - 0.5) * 2.0 * _RippleWarp
                           + (ValueNoise(xz * 0.9 + 5.3) - 0.5) * 0.35;
                float cycles = dot(xz, dir) / wavelength + warp * 2.0;
                float t = frac(cycles);

                const float rise = 0.72;
                float up = step(t, rise);
                float h = lerp((1.0 - t) / (1.0 - rise), t / rise, up);
                float dh = lerp(-1.0 / (1.0 - rise), 1.0 / rise, up);

                float s = h * h * (3.0 - 2.0 * h);       // round off crest and trough
                float ds = 6.0 * h * (1.0 - h) * dh;

                // Each ripple (floor(cycles)) gets its own breaks along the crest.
                float breakup = smoothstep(0.5, 0.85, ValueNoise(float2(dot(xz, side) * 0.4, floor(cycles) * 1.7)));

                // Too fine for the screen (far away) -> fade out instead of shimmering.
                float aa = saturate((0.45 - fwidth(cycles)) / 0.25);

                float amount = _RippleStrength * breakup * aa;
                height = s * amount;
                return dir * (ds * amount * 0.12);
            }

            // --- passes ---------------------------------------------------------------
            Varyings SandVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                half3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                positionWS = ApplyTrailDisplacement(positionWS, normalWS);

                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.positionCS = TransformWorldToHClip(positionWS);

                half fogFactor = 0;
            #if !defined(_FOG_FRAGMENT)
                fogFactor = ComputeFogFactor(output.positionCS.z);
            #endif
                output.fogFactorAndVertexLight = half4(fogFactor, VertexLighting(positionWS, normalWS));
                return output;
            }

            half4 SandFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 positionWS = input.positionWS;
                float2 xz = positionWS.xz;
                half3 baseNormal = normalize(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(positionWS);

                // Trails: centre sample + central differences one texel each side.
                float2 trailUV = TrailUV(positionWS);
                float inside = TrailInside(trailUV);
                float texel = _SandTrailArea.w / max(_SandTrailArea.z, 1e-4);
                float2 t0  = SAMPLE_TEXTURE2D(_SandTrailMap, sampler_SandTrailMap, trailUV).rg * inside;
                float2 tx0 = SAMPLE_TEXTURE2D(_SandTrailMap, sampler_SandTrailMap, trailUV - float2(texel, 0)).rg * inside;
                float2 tx1 = SAMPLE_TEXTURE2D(_SandTrailMap, sampler_SandTrailMap, trailUV + float2(texel, 0)).rg * inside;
                float2 tz0 = SAMPLE_TEXTURE2D(_SandTrailMap, sampler_SandTrailMap, trailUV - float2(0, texel)).rg * inside;
                float2 tz1 = SAMPLE_TEXTURE2D(_SandTrailMap, sampler_SandTrailMap, trailUV + float2(0, texel)).rg * inside;
                float twoTexelsWS = max(_SandTrailArea.w * 2.0, 1e-4);
                float2 trailSlope = float2(TrailHeight(tx1) - TrailHeight(tx0),
                                           TrailHeight(tz1) - TrailHeight(tz0)) / twoTexelsWS;
                trailSlope *= _TrailNormalStrength;
                half groove = t0.x;
                half rim = t0.y * (1.0 - t0.x);
                half disturbed = saturate(groove + rim);

                half wet = 1.0 - smoothstep(_WetHeight - _WetBlend, _WetHeight + _WetBlend, positionWS.y);

                // Ripples are wiped out where something walked, and mostly gone in wet sand.
                float rippleHeight;
                float2 rippleSlope = Ripples(xz, rippleHeight);
                half rippleMask = (1.0 - disturbed) * (1.0 - wet * 0.8);
                rippleSlope *= rippleMask;

                // Bend the mesh normal by the height-field slope (no tangents needed).
                float2 slope = rippleSlope + trailSlope;
                float3 gradient = float3(slope.x, 0.0, slope.y);
                half3 normalWS = normalize(baseNormal - (gradient - baseNormal * dot(gradient, baseNormal)));

                // Colour
                half tone = Fbm(xz / max(_ToneScale, 0.01));
                half3 albedo = lerp(_BaseColor.rgb, _ShadeColor.rgb, smoothstep(0.35, 0.75, tone) * _ToneStrength);
                half grain = (ValueNoise(xz * _GrainScale) - 0.5) + (ValueNoise(xz * _GrainScale * 2.7 + 31.7) - 0.5) * 0.5;
                albedo *= 1.0 + grain * _GrainStrength * 2.0;
                albedo *= 1.0 + (rippleHeight - 0.5) * 0.05 * rippleMask;
                albedo = lerp(albedo, _TrailColor.rgb, groove * 0.85);
                albedo *= 1.0 + rim * 0.06;
                albedo = lerp(albedo, _WetColor.rgb, wet);
                half smoothness = lerp(_Smoothness, 0.6, wet);

                InputData inputData = (InputData)0;
                inputData.positionWS = positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
            #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                inputData.shadowCoord = TransformWorldToShadowCoord(positionWS);
            #else
                inputData.shadowCoord = float4(0, 0, 0, 0);
            #endif
                inputData.fogCoord = InitializeInputDataFog(float4(positionWS, 1.0), input.fogFactorAndVertexLight.x);
                inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
                inputData.bakedGI = SampleSH(normalWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                // Sparkle: one possible glint per cell, twinkles as the camera moves,
                // only in direct sun, faded out when cells get smaller than a pixel.
                float2 sparkleCoord = xz * _SparkleScale;
                float2 cell = floor(sparkleCoord);
                float2 glintPos = float2(Hash21(cell + 7.1), Hash21(cell + 3.3)) - 0.5;
                float glintShape = 1.0 - smoothstep(0.05, 0.3, length(frac(sparkleCoord) - 0.5 - glintPos * 0.5));
                float glintOn = step(1.0 - _SparkleDensity, Hash21(cell + 11.3));
                float twinkle = smoothstep(0.8, 1.0, frac(Hash21(cell) * 91.7 + dot(viewDirWS, float3(2.3, 1.7, 3.1)) * 1.5));
                float sparkleAA = saturate(1.0 - max(fwidth(sparkleCoord.x), fwidth(sparkleCoord.y)) * 1.5);
                Light mainLight = GetMainLight(inputData.shadowCoord, positionWS, inputData.shadowMask);
                half3 sparkle = glintOn * glintShape * twinkle * sparkleAA * _SparkleIntensity
                              * mainLight.color * mainLight.shadowAttenuation
                              * (1.0 - wet) * (1.0 - disturbed * 0.5);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = 0;
                surfaceData.specular = half3(0, 0, 0);
                surfaceData.smoothness = smoothness;
                surfaceData.normalTS = half3(0, 0, 1);
                surfaceData.emission = sparkle;
                surfaceData.occlusion = 1;
                surfaceData.alpha = 1;

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ shadows (dunes shade themselves)
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma shader_feature_local _TRAIL_DISPLACE
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            // Set by URP for the light being rendered.
            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                positionWS = ApplyTrailDisplacement(positionWS, normalWS);
            #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirectionWS = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ depth (depth texture, depth prepass)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma shader_feature_local _TRAIL_DISPLACE
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS = ApplyTrailDisplacement(positionWS, TransformObjectToWorldNormal(input.normalOS));
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------ depth + normals (SSAO, if added later)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma shader_feature_local _TRAIL_DISPLACE
            #pragma multi_compile_instancing

            struct DepthNormalsAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthNormalsVaryings
            {
                float4 positionCS : SV_POSITION;
                half3  normalWS   : TEXCOORD0;
            };

            DepthNormalsVaryings DepthNormalsVert(DepthNormalsAttributes input)
            {
                DepthNormalsVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                half3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                positionWS = ApplyTrailDisplacement(positionWS, normalWS);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.normalWS = normalWS;
                return output;
            }

            half4 DepthNormalsFrag(DepthNormalsVaryings input) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
