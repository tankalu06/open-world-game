// Physically based surface for The Last Wall's world: real photo-scanned materials (Poly Haven, CC0),
// mapped triplanar in world space so the procedural city needs no UVs. One shader for everything:
// each surface picks a material layer (plaster, stone, wood, roof tile, mud, grass, cobbles, metal,
// rock, forest floor, sand) from a texture array. Merged building meshes carry the layer in UV1.x
// and their palette colour in the vertex colour; single objects use _SurfaceId and _BaseColor.
// Full URP lighting: PBR, soft shadows, SSAO, fog, ambient from the sky. URP only.
Shader "TitanGame/Terrain"
{
    Properties
    {
        _GrassTint ("Grass", Color) = (0.36, 0.44, 0.24, 1)
        _DirtTint ("Dirt", Color) = (0.47, 0.39, 0.29, 1)
        _RockTint ("Rock", Color) = (0.5, 0.48, 0.45, 1)
        _ForestTint ("Forest floor", Color) = (0.30, 0.30, 0.20, 1)
        _Smoothness ("Smoothness Scale", Range(0, 2)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _GrassTint, _DirtTint, _RockTint, _ForestTint;
            half _Smoothness;
        CBUFFER_END

        TEXTURE2D_ARRAY(_TG_SurfAlbedo); SAMPLER(sampler_TG_SurfAlbedo);
        TEXTURE2D_ARRAY(_TG_SurfNormal); SAMPLER(sampler_TG_SurfNormal);
        float4 _TG_SurfMean[12];     // average colour of each photo (to turn it into detail over a palette colour)
        float _TG_SurfTiling[12];    // metres per texture repeat
        float _TG_PhotoBlend;        // 0 = palette colour with photo detail, 1 = the photo's own colour
        float _TG_SurfacesReady;     // 0 until SurfaceLibrary has loaded the arrays
        float _TG_WindowGlow;

        struct TriSample { half3 albedo; half3 normalWS; half rough; };

        // Triplanar: sample the layer three times (projected along X, Y and Z) and blend by the normal.
        TriSample SampleSurface(float3 posWS, float3 nWS, float layer)
        {
            TriSample s;
            float tile = 1.0 / max(0.1, _TG_SurfTiling[(int)layer]);
            float3 w = pow(abs(nWS), 4.0); w /= (w.x + w.y + w.z + 1e-5);
            float2 uvX = posWS.zy * tile, uvY = posWS.xz * tile, uvZ = posWS.xy * tile;
            half4 aX = SAMPLE_TEXTURE2D_ARRAY(_TG_SurfAlbedo, sampler_TG_SurfAlbedo, uvX, layer);
            half4 aY = SAMPLE_TEXTURE2D_ARRAY(_TG_SurfAlbedo, sampler_TG_SurfAlbedo, uvY, layer);
            half4 aZ = SAMPLE_TEXTURE2D_ARRAY(_TG_SurfAlbedo, sampler_TG_SurfAlbedo, uvZ, layer);
            half4 nX = SAMPLE_TEXTURE2D_ARRAY(_TG_SurfNormal, sampler_TG_SurfNormal, uvX, layer);
            half4 nY = SAMPLE_TEXTURE2D_ARRAY(_TG_SurfNormal, sampler_TG_SurfNormal, uvY, layer);
            half4 nZ = SAMPLE_TEXTURE2D_ARRAY(_TG_SurfNormal, sampler_TG_SurfNormal, uvZ, layer);
            s.albedo = aX.rgb * w.x + aY.rgb * w.y + aZ.rgb * w.z;
            s.rough = nX.b * w.x + nY.b * w.y + nZ.b * w.z;
            // Tangent-space normals (GL) -> world, whiteout blend per projection.
            half2 tX = nX.rg * 2 - 1, tY = nY.rg * 2 - 1, tZ = nZ.rg * 2 - 1;
            float3 sgn = sign(nWS);
            half3 wnX = half3(nWS.x, tX.y + nWS.y, tX.x * sgn.x + nWS.z);   // projected on YZ
            half3 wnY = half3(tY.x + nWS.x, nWS.y, tY.y * sgn.y + nWS.z);   // projected on XZ
            half3 wnZ = half3(tZ.x * -sgn.z + nWS.x, tZ.y + nWS.y, nWS.z);  // projected on XY
            s.normalWS = normalize(wnX * w.x + wnY * w.y + wnZ * w.z);
            return s;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv1 : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 weights : TEXCOORD2;   // grass, dirt, rock, forest floor
                float2 vary : TEXCOORD3;     // x: colour variation, y: dryness
                half fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.weights = v.color;
                o.vary = v.uv1;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // One ground layer seen from above, sampled at two scales so the repeat never shows.
            void Planar(float layer, float3 posWS, float3 n, half3 tint, inout half3 albedo, inout half3 nrm, inout half rough, half w, half photoK = 1)
            {
                if (w < 0.01) return;
                float tile = 1.0 / max(0.1, _TG_SurfTiling[(int)layer]);
                float2 uv = posWS.xz * tile;
                half4 a1 = SAMPLE_TEXTURE2D_ARRAY(_TG_SurfAlbedo, sampler_TG_SurfAlbedo, uv, layer);
                half4 a2 = SAMPLE_TEXTURE2D_ARRAY(_TG_SurfAlbedo, sampler_TG_SurfAlbedo, uv * 0.21 + float2(0.37, 0.71), layer);
                half4 n1 = SAMPLE_TEXTURE2D_ARRAY(_TG_SurfNormal, sampler_TG_SurfNormal, uv, layer);
                half3 photo = a1.rgb * 0.62 + a2.rgb * 0.38;
                half3 mean = max(_TG_SurfMean[(int)layer].rgb, 0.02);
                half3 col = lerp(tint * (photo / mean), photo, _TG_PhotoBlend * 0.5 * photoK);
                half2 t = n1.rg * 2 - 1;
                half3 wn = normalize(half3(t.x * 0.8 + n.x, n.y, t.y * 0.8 + n.z));
                albedo += saturate(col) * w; nrm += wn * w; rough += n1.b * w;
            }

            // cheap smooth value noise for big patches of colour
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float VNoise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y); }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                half4 w = i.weights; w /= max(w.r + w.g + w.b + w.a, 0.001);
                // sharpen the blend with a little noise so edges look like grass giving way to dirt, not a smear
                float nz = VNoise(i.positionWS.xz * 0.35) * 0.6 + VNoise(i.positionWS.xz * 1.7) * 0.4;
                half4 wb = saturate((w - 0.5 * (1 - w) + (nz - 0.5) * 0.6) * 2.0 + w * 0.3);
                wb /= max(wb.r + wb.g + wb.b + wb.a, 0.001);
                float macro = VNoise(i.positionWS.xz * 0.012) * 0.6 + VNoise(i.positionWS.xz * 0.05) * 0.4;
                half3 grass = lerp(_GrassTint.rgb * 0.82, _GrassTint.rgb * 1.15, macro);
                grass = lerp(grass, half3(0.58, 0.54, 0.34), saturate(i.vary.y * 0.8 + (macro - 0.6) * 0.8));
                half3 albedo = 0, nrm = 0; half rough = 0;
                if (_TG_SurfacesReady > 0.5)
                {
                    Planar(5, i.positionWS, n, grass, albedo, nrm, rough, wb.r);
                    Planar(4, i.positionWS, n, _DirtTint.rgb * lerp(0.9, 1.1, macro), albedo, nrm, rough, wb.g);
                    Planar(9, i.positionWS, n, _ForestTint.rgb, albedo, nrm, rough, wb.a, 0);   // the palette's dark wet earth, the photo only for detail
                    if (wb.b > 0.01)
                    {
                        TriSample s = SampleSurface(i.positionWS * 0.5, n, 8);
                        half3 mean = max(_TG_SurfMean[8].rgb, 0.02);
                        albedo += saturate(_RockTint.rgb * lerp(0.85, 1.15, macro) * (s.albedo / mean)) * wb.b; nrm += s.normalWS * wb.b; rough += s.rough * wb.b;
                    }
                    nrm = normalize(nrm + n * 0.001);
                }
                else { albedo = grass * wb.r + _DirtTint.rgb * wb.g + _RockTint.rgb * wb.b + _ForestTint.rgb * wb.a; nrm = n; rough = 0.8; }

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = nrm;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fogFactor;
                inputData.bakedGI = SampleSH(nrm);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = half4(1, 1, 1, 1);
                SurfaceData surf = (SurfaceData)0;
                surf.albedo = albedo;
                surf.smoothness = saturate((1.0 - rough) * _Smoothness);
                surf.normalTS = half3(0, 0, 1);
                surf.occlusion = 1;
                surf.alpha = 1;
                half4 col = UniversalFragmentPBR(inputData, surf);
                col.rgb = MixFog(col.rgb, i.fogFactor);
                return half4(col.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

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

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; };
            float4 Vert(Attributes v) : SV_POSITION { return TransformObjectToHClip(v.positionOS.xyz); }
            half Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings Vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 Frag(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0); }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
