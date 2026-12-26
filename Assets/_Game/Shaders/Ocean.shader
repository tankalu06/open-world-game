// Open sea for The Last Wall: Gerstner swell moving the surface, two scrolling normal maps for ripples,
// Fresnel reflection of the sky (URP reflection probe / skybox), a sun glitter highlight, colour that deepens
// from turquoise shallows to dark blue, see-through near the shore and white foam where waves meet sand and rock
// (from the camera depth texture when the pipeline provides it). URP only.
Shader "TitanGame/Ocean"
{
    Properties
    {
        _Shallow ("Shallow colour", Color) = (0.16, 0.58, 0.58, 1)
        _Deep ("Deep colour", Color) = (0.04, 0.2, 0.3, 1)
        _DepthRange ("Depth to go fully deep (m)", Float) = 14
        _Clarity ("Clarity (m you can see into)", Float) = 3.5
        _NormalTex ("Ripple normals", 2D) = "bump" {}
        _FoamTex ("Foam", 2D) = "white" {}
        _RippleScale ("Ripple tile (m)", Float) = 9
        _RippleStrength ("Ripple strength", Range(0, 2)) = 0.7
        _Smooth ("Smoothness", Range(0, 1)) = 0.95
        _WaveA ("Wave A (dir xy, steepness, length)", Vector) = (1, 0.2, 0.18, 60)
        _WaveB ("Wave B", Vector) = (0.6, 0.8, 0.14, 34)
        _WaveC ("Wave C", Vector) = (-0.3, 1, 0.1, 19)
        _WaveD ("Wave D", Vector) = (0.9, -0.4, 0.08, 11)
        _WaveScale ("Wave height scale", Range(0, 2)) = 0.4
        _FoamShore ("Shore foam width (m)", Float) = 0.9
        _UseDepth ("Use camera depth", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shallow, _Deep;
                float _DepthRange, _Clarity, _RippleScale, _RippleStrength, _Smooth, _WaveScale, _FoamShore, _UseDepth;
                float4 _WaveA, _WaveB, _WaveC, _WaveD;
                float4 _NormalTex_ST, _FoamTex_ST;
            CBUFFER_END
            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            TEXTURE2D(_FoamTex); SAMPLER(sampler_FoamTex);

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 screenPos : TEXCOORD2;
                float crest : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            // One Gerstner wave: moves the point in a circle so crests sharpen and troughs flatten.
            float3 Gerstner(float4 wave, float3 p, inout float3 tangent, inout float3 binormal, inout float crest)
            {
                float steep = wave.z * _WaveScale, len = wave.w;
                float k = 2 * PI / len;
                float c = sqrt(9.8 / k);
                float2 d = normalize(wave.xy);
                float f = k * (dot(d, p.xz) - c * _Time.y);
                float a = steep / k;
                tangent += float3(-d.x * d.x * (steep * sin(f)), d.x * (steep * cos(f)), -d.x * d.y * (steep * sin(f)));
                binormal += float3(-d.x * d.y * (steep * sin(f)), d.y * (steep * cos(f)), -d.y * d.y * (steep * sin(f)));
                crest += saturate(sin(f)) * steep;
                return float3(d.x * (a * cos(f)), a * sin(f), d.y * (a * cos(f)));
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 t = float3(1, 0, 0), b = float3(0, 0, 1);
                float crest = 0;
                float3 g = p;
                g += Gerstner(_WaveA, p, t, b, crest);
                g += Gerstner(_WaveB, p, t, b, crest);
                g += Gerstner(_WaveC, p, t, b, crest);
                g += Gerstner(_WaveD, p, t, b, crest);
                o.positionWS = g;
                o.normalWS = normalize(cross(b, t));
                o.positionCS = TransformWorldToHClip(g);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.crest = crest;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half3 Ripples(float2 xz)
            {
                float2 uv1 = xz / _RippleScale + _Time.y * float2(0.021, 0.013);
                float2 uv2 = xz / (_RippleScale * 2.7) - _Time.y * float2(0.012, -0.017);
                half3 n1 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv1));
                half3 n2 = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv2));
                half3 n = normalize(half3(n1.xy + n2.xy, n1.z * n2.z));
                return half3(n.x, n.z, n.y);   // tangent space (xy, z up) -> world (x, z) with y up
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 r = Ripples(i.positionWS.xz);
                float dist = length(_WorldSpaceCameraPos - i.positionWS);
                half rippleK = _RippleStrength * saturate(1.2 - dist / 600.0);   // calmer looking far off (no shimmer)
                float3 N = normalize(i.normalWS + float3(r.x, 0, r.z) * rippleK);

                // How much water lies between the surface and the sea bed / rock behind it.
                float depthM = _DepthRange;
                float2 suv = i.screenPos.xy / i.screenPos.w;
                if (_UseDepth > 0.5)
                {
                    float raw = SampleSceneDepth(suv);
                    float scene = LinearEyeDepth(raw, _ZBufferParams);
                    float surf = i.screenPos.w;
                    depthM = max(0, scene - surf);
                }
                half deepK = saturate(depthM / _DepthRange);
                half3 water = lerp(_Shallow.rgb, _Deep.rgb, deepK);

                // Light: the sun (with shadows), sky ambient, and the sky reflected by Fresnel.
                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(sc);
                half ndl = saturate(dot(N, sun.direction));
                half3 ambient = SampleSH(N);
                half3 lit = water * (ambient * 0.9 + sun.color * (0.25 + 0.4 * ndl) * lerp(0.6, 1, sun.shadowAttenuation));
                // sub-surface glow through the backs of the waves
                half sss = pow(saturate(dot(V, -sun.direction)), 4) * saturate(i.crest * 3);
                lit += _Shallow.rgb * sun.color * sss * 0.6;

                half fres = 0.02 + 0.98 * pow(1 - saturate(dot(N, V)), 5);
                float3 R = reflect(-V, N);
                half3 sky = GlossyEnvironmentReflection(R, i.positionWS, 1 - _Smooth, 1);
                sky = max(sky, SampleSH(float3(R.x, abs(R.y), R.z)) * 1.1);   // never darker than the sky's own light
                float3 H = normalize(sun.direction + V);
                half spec = pow(saturate(dot(N, H)), 900 * _Smooth) * 18 * sun.shadowAttenuation;   // sun glitter
                half3 col = lerp(lit, sky, fres) + sun.color * spec;

                // Foam: at the shore line (shallow depth) and on the steepest crests.
                half foamTex = SAMPLE_TEXTURE2D(_FoamTex, sampler_FoamTex, i.positionWS.xz / 6 + _Time.y * 0.03).r;
                half shore = _UseDepth > 0.5 ? saturate(1 - depthM / _FoamShore) : 0;
                half crestFoam = saturate((i.crest - 0.3 * _WaveScale) * 4) * 0.6;
                half foam = saturate((shore * 1.2 + crestFoam) * smoothstep(0.45, 0.8, foamTex + shore * 0.35)) * 0.85;
                col = lerp(col, half3(0.92, 0.95, 0.95) * (ambient + sun.color * 0.6), foam);

                // See-through in the shallows, opaque out deep.
                half alpha = _UseDepth > 0.5 ? saturate(depthM / _Clarity) : 0.93;
                alpha = saturate(max(alpha, fres * 0.9) + foam);
                alpha = max(alpha, 0.15);
                col = MixFog(col, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
