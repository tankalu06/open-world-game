// Stylised anime-style shading for The Last Wall (brief: "Graphics pipeline").
// Two flat light bands with a soft edge, cel-style shadows, a rim light, emission (for glowing
// wounds and lamps) and a constant-width ink outline. URP only.
Shader "TitanGame/Toon"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Tint (multiplies base in shadow)", Color) = (0.62, 0.58, 0.6, 1)
        _ShadeThreshold ("Shade Threshold", Range(-1, 1)) = 0.05
        _ShadeSoftness ("Shade Edge Softness", Range(0.001, 0.5)) = 0.035
        _AmbientStrength ("Ambient Strength", Range(0, 1)) = 0.25
        _RimColor ("Rim Colour", Color) = (1, 0.96, 0.9, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.3
        _RimPower ("Rim Tightness", Range(1, 10)) = 4
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        _OutlineColor ("Outline Colour", Color) = (0.1, 0.07, 0.07, 1)
        _OutlinePixels ("Outline Width (pixels)", Range(0, 6)) = 1.8
        [Toggle] _UseVertexColor ("Use Vertex Colour (merged building meshes)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _ShadeColor;
            half _ShadeThreshold;
            half _ShadeSoftness;
            half _AmbientStrength;
            half4 _RimColor;
            half _RimStrength;
            half _RimPower;
            half4 _EmissionColor;
            half4 _OutlineColor;
            half _OutlinePixels;
            half _UseVertexColor;
        CBUFFER_END

        // Global style controls, set by GraphicsStyle.cs (0 = plain toon look).
        //  Bold Cel:     strong contrast, bright highlights, thick clean ink lines.
        //  Gritty Hatch: cross-hatched shadows, rough uneven lines, muted war-torn palette.
        float _TG_HighlightBoost;
        float _TG_Hatch;
        float _TG_OutlineScale;
        float _TG_OutlineJitter;
        float _TG_Contrast;
        float _TG_Desaturate;
        float _TG_WindowGlow;   // 0 by day, 1 at night: merged-mesh windows (vertex alpha 0) light up

        float TG_Hash(float3 p)
        {
            return frac(sin(dot(p, float3(12.9898, 78.233, 37.719))) * 43758.5453);
        }
        ENDHLSL

        // ---------------------------------------------------------------- lit colour
        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
                half4 color : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                o.color = _UseVertexColor > 0.5 ? v.color : half4(1, 1, 1, 1);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light light = GetMainLight(shadowCoord);

                // Two bands: lit or shaded, with a thin soft edge. Shadows are banded too.
                half ndl = dot(n, light.direction);
                half lit = smoothstep(_ShadeThreshold - _ShadeSoftness, _ShadeThreshold + _ShadeSoftness, ndl);
                lit *= smoothstep(0.35, 0.55, light.shadowAttenuation);

                half3 baseCol = _BaseColor.rgb * i.color.rgb;
                half3 shadeCol = baseCol * _ShadeColor.rgb * (1.0h - 0.3h * _TG_Contrast);
                half3 col = lerp(shadeCol, baseCol * (1.0h + 0.08h * _TG_Contrast), lit) * light.color;
                col += baseCol * SampleSH(n) * _AmbientStrength * (1.0h - 0.35h * _TG_Contrast);

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));

                // Bold Cel: a hard, bright highlight band.
                float3 halfDir = normalize(light.direction + viewDir);
                half spec = smoothstep(0.93, 0.945, dot(n, halfDir)) * lit;
                col += light.color * spec * 0.45h * _TG_HighlightBoost;

                // Gritty Hatch: two layers of screen-space ink hatching in the shadows.
                if (_TG_Hatch > 0.001)
                {
                    float2 px = i.positionCS.xy;
                    half lineA = step(frac((px.x + px.y) / 7.0), 0.22);
                    half lineB = step(frac((px.x - px.y) / 7.0), 0.22);
                    half dark = 1.0h - lit;
                    half deep = saturate(0.2h - ndl) * 2.0h;
                    half hatch = lineA * dark * 0.5h + lineB * deep * 0.45h;
                    col *= 1.0h - _TG_Hatch * hatch;
                }

                // Rim light, stronger on the lit side.
                half rim = pow(1.0h - saturate(dot(viewDir, n)), _RimPower) * _RimStrength * (0.35h + 0.65h * lit);
                col += _RimColor.rgb * rim;

                // Gritty: muted, slightly brown war-torn palette.
                half grey = dot(col, half3(0.3h, 0.59h, 0.11h));
                col = lerp(col, grey * half3(1.05h, 0.98h, 0.88h), 0.4h * _TG_Desaturate);

                col += _EmissionColor.rgb;
                col += half3(1.6h, 1.05h, 0.45h) * (_TG_WindowGlow * (1.0h - i.color.a));
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- ink outline (inverted hull)
        Pass
        {
            Name "ToonOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float fogFactor : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                float4 positionCS = TransformWorldToHClip(positionWS);
                float3 normalCS = mul((float3x3)UNITY_MATRIX_VP, normalWS);
                float2 dir = normalCS.xy;
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(0, 0);
                // Constant width in pixels, whatever the distance. Gritty style makes it rough and uneven.
                float width = _OutlinePixels * (1.0 + _TG_OutlineScale);
                float n1 = TG_Hash(floor(positionWS * 4.0));
                width *= 1.0 + _TG_OutlineJitter * (n1 * 1.4 - 0.6);
                positionCS.xy += dir * (width * 2.0 / _ScreenParams.xy) * positionCS.w;
                positionCS.xy += (float2(TG_Hash(positionWS + 1.3), TG_Hash(positionWS + 7.1)) - 0.5) * _TG_OutlineJitter * (2.0 / _ScreenParams.xy) * positionCS.w;
                o.positionCS = positionCS;
                o.fogFactor = ComputeFogFactor(positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 col = MixFog(_OutlineColor.rgb, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // ---------------------------------------------------------------- shadows
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- depth (for depth prepass / effects)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes { float4 positionOS : POSITION; };

            float4 Vert(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS.xyz); }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        // ---------------------------------------------------------------- depth + normals (for SSAO etc.)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                return half4(NormalizeNormalPerPixel(i.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack "Universal Render Pipeline/Lit"
}
