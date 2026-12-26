// Physically based surface for The Last Wall's world: real photo-scanned materials (Poly Haven, CC0),
// mapped triplanar in world space so the procedural city needs no UVs. One shader for everything:
// each surface picks a material layer (plaster, stone, wood, roof tile, mud, grass, cobbles, metal,
// rock, forest floor, sand) from a texture array. Merged building meshes carry the layer in UV1.x
// and their palette colour in the vertex colour; single objects use _SurfaceId and _BaseColor.
// Full URP lighting: PBR, soft shadows, SSAO, fog, ambient from the sky. URP only.
Shader "TitanGame/Realistic"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 1, 1, 1)
        _SurfaceId ("Surface Layer", Float) = 11
        _Smoothness ("Smoothness Scale", Range(0, 2)) = 1
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
        [Toggle] _UseVertexColor ("Use Vertex Colour (merged building meshes)", Float) = 0
        _TileScale ("Texture scale (x real size)", Float) = 1
        _Weathering ("Weathering (big masonry: blocks, rain streaks, grime at the foot)", Range(0, 1)) = 0
        // Kept so scripts written for the toon shader can still set them.
        _OutlinePixels ("(unused)", Float) = 0
        _RimStrength ("(unused)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float _SurfaceId;
            half _Smoothness;
            half _Metallic;
            half4 _EmissionColor;
            half _UseVertexColor;
            float _TileScale;
            half _Weathering;
            half _OutlinePixels;
            half _RimStrength;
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
                half4 color : TEXCOORD2;
                float layer : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                bool vc = _UseVertexColor > 0.5;
                o.color = vc ? v.color : half4(1, 1, 1, 1);
                o.layer = vc ? v.uv1.x : _SurfaceId;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float WHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float WNoise(float2 p) { float2 q = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(WHash(q), WHash(q + float2(1, 0)), f.x), lerp(WHash(q + float2(0, 1)), WHash(q + float2(1, 1)), f.x), f.y); }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                half3 tint = _BaseColor.rgb * i.color.rgb;
                float layer = clamp(round(i.layer), 0, 11);

                half3 albedo = tint;
                half3 nrm = n;
                half rough = 0.75;
                if (_TG_SurfacesReady > 0.5)
                {
                    TriSample s = SampleSurface(i.positionWS / max(_TileScale, 0.01), n, layer);
                    half3 mean = max(_TG_SurfMean[(int)layer].rgb, 0.02);
                    // Palette colour carrying the photo's detail, blended towards the photo's own colour.
                    half3 detailed = tint * (s.albedo / mean);
                    albedo = lerp(detailed, s.albedo, _TG_PhotoBlend);
                    albedo = saturate(albedo);
                    nrm = s.normalWS;
                    rough = s.rough;
                }
                if (_Weathering > 0.01)
                {
                    // Great masonry seen up close: every block a slightly different stone, dark rain streaks running down
                    // from the courses, and grime and moss creeping up from the ground.
                    float3 p = i.positionWS;
                    float hor = p.x * (1 - abs(n.x)) + p.z * (1 - abs(n.z));      // along the face
                    float course = floor(p.y / 1.4);
                    float block = WHash(float2(floor(hor / 2.8 + course * 0.5), course));
                    half tintK = lerp(0.86, 1.1, block);
                    float streak = WNoise(float2(hor * 1.3, p.y * 0.035)) * WNoise(float2(hor * 0.31 + 7, p.y * 0.012));
                    streak = smoothstep(0.25, 0.75, streak);
                    float foot = saturate(1 - p.y / 6.0) * (0.6 + 0.4 * WNoise(float2(hor * 0.5, 3)));
                    float joint = smoothstep(0.035, 0.0, abs(frac(p.y / 1.4) - 0.5) - 0.465) + smoothstep(0.03, 0.0, abs(frac(hor / 2.8 + course * 0.5) - 0.5) - 0.47);
                    half3 w = albedo * tintK;
                    w *= lerp(1.0, 0.68, streak * 0.75);
                    w *= lerp(1.0, 0.72, saturate(joint));
                    w = lerp(w, w * half3(0.62, 0.7, 0.5), foot);
                    albedo = lerp(albedo, saturate(w), _Weathering);
                    rough = lerp(rough, max(rough, 0.85), _Weathering);
                }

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
                surf.metallic = _Metallic;
                surf.smoothness = saturate((1.0 - rough) * _Smoothness);
                surf.normalTS = half3(0, 0, 1);
                surf.occlusion = 1;
                surf.alpha = 1;
                // Windows in merged meshes (vertex alpha 0) glow warmly at night.
                surf.emission = _EmissionColor.rgb + half3(1.6, 1.05, 0.45) * (_TG_WindowGlow * (1.0 - i.color.a));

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
