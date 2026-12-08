Shader "BrokenDice/Toon"
{
    Properties
    {
        [MainTexture] _BaseMap("Palet Dokusu", 2D) = "white" {}
        [MainColor]   _BaseColor("Ana Renk", Color) = (1, 1, 1, 1)

        [NoScaleOffset] _EmissionMap("Emisyon Dokusu", 2D) = "black" {}
        _EmissionColor("Emisyon Rengi", Color) = (1, 1, 1, 1)
        _EmissionStrength("Emisyon Siddeti (HDR)", Range(0.0, 8.0)) = 2.4

        [Header(Toon Golgelendirme)]
        _RampSteps("Basamak Sayisi", Range(2.0, 5.0)) = 3.0
        _RampSmoothness("Basamak Yumusakligi", Range(0.001, 0.25)) = 0.04
        _ShadowThreshold("Golge Esigi", Range(-0.5, 0.5)) = 0.0
        _ShadowColor("Golge Rengi", Color) = (0.08, 0.10, 0.14, 1.0)
        _MaxDiffuseBrightness("Maks Yayinik Parlaklik", Range(0.5, 2.0)) = 1.08
        _Parlaklik("Parlaklik Carpani", Range(0.5, 2.5)) = 1.0

        [Header(Kenar Isigi)]
        _RimColor("Kenar Isigi Rengi", Color) = (0.60, 0.78, 0.85, 1.0)
        _RimStrength("Kenar Isigi Siddeti", Range(0.0, 2.0)) = 0.25
        _RimPower("Kenar Isigi Keskinligi", Range(0.5, 8.0)) = 3.0
        _RimThreshold("Kenar Isigi Esigi", Range(0.0, 1.0)) = 0.45

        [Header(Dis Hat)]
        _OutlineWidth("Dis Hat Kalinligi (px)", Range(0.0, 6.0)) = 1.2
        _OutlineColor("Dis Hat Rengi", Color) = (0.04, 0.05, 0.07, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "IgnoreProjector" = "True"
        }

        // Tum gecislerde ayni UnityPerMaterial CBUFFER kullanilarak SRP Batcher uyumu korunur.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half4  _EmissionColor;
            half   _EmissionStrength;
            half   _RampSteps;
            half   _RampSmoothness;
            half   _ShadowThreshold;
            half4  _ShadowColor;
            half   _MaxDiffuseBrightness;
            half   _Parlaklik;
            half4  _RimColor;
            half   _RimStrength;
            half   _RimPower;
            half   _RimThreshold;
            float  _OutlineWidth;
            half4  _OutlineColor;
        CBUFFER_END

        // Kuresel yeralti solma parametreleri (YeraltiAtmosferi tarafindan atanir)
        float4 _YeraltiUstSolma; // x = baslangic Y, y = bitis Y
        half4  _YeraltiUstRenk;  // Yukarida erinilen karanlik/sis rengi
        float4 _YeraltiAltSolma; // x = baslangic Y, y = bitis Y (zemin alti)
        half4  _YeraltiAltRenk;  // Asagida erinilen dipsiz ucurum rengi

        // Yuzey rengini dunya yuksekligine gore ust/alt yeralti karanligina eritir.
        half3 UygulaYeraltiSolma(half3 renk, float dunyaY)
        {
            float ustAralik = _YeraltiUstSolma.y - _YeraltiUstSolma.x;
            if (abs(ustAralik) > 0.001)
            {
                half ustT = saturate((half)((dunyaY - _YeraltiUstSolma.x) / ustAralik));
                ustT = ustT * ustT * (3.0h - 2.0h * ustT);
                renk = lerp(renk, _YeraltiUstRenk.rgb, ustT);
            }

            float altAralik = _YeraltiAltSolma.y - _YeraltiAltSolma.x;
            if (abs(altAralik) > 0.001)
            {
                half altT = saturate((half)((dunyaY - _YeraltiAltSolma.x) / altAralik));
                altT = altT * altT * (3.0h - 2.0h * altT);
                renk = lerp(renk, _YeraltiAltRenk.rgb, altT);
            }

            return renk;
        }

        // 4x4 Bayer matrisi: kamerayla oyuncu arasindaki yuksek dekoru saydamlastirirken
        // ekran uzayi dither kesme (alpha clip) uygular; _SAYDAMLIK_DITHER kapaliyken sifir maliyetlidir.
        static const half _DitherBayer[16] =
        {
             0.0h / 16.0h,  8.0h / 16.0h,  2.0h / 16.0h, 10.0h / 16.0h,
            12.0h / 16.0h,  4.0h / 16.0h, 14.0h / 16.0h,  6.0h / 16.0h,
             3.0h / 16.0h, 11.0h / 16.0h,  1.0h / 16.0h,  9.0h / 16.0h,
            15.0h / 16.0h,  7.0h / 16.0h, 13.0h / 16.0h,  5.0h / 16.0h
        };

        void UygulaDitherKesme(float2 ekranPos, half alfa)
        {
            #if defined(_SAYDAMLIK_DITHER)
                if (alfa >= 0.995h) return;
                uint x = ((uint)abs(ekranPos.x)) & 3u;
                uint y = ((uint)abs(ekranPos.y)) & 3u;
                half esik = _DitherBayer[y * 4u + x] + (0.5h / 16.0h);
                clip(alfa - esik);
            #endif
        }
        ENDHLSL

        // =====================================================================
        // 1. GECIS: Ana Toon Isiklandirma (Forward ve Forward+ / Cluster uyumlu)
        // =====================================================================
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonVertex
            #pragma fragment ToonFragment

            // URP isik, golge, Forward+ kumeleme, SSAO ve sis anahtar kelimeleri
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _SAYDAMLIK_DITHER

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_EmissionMap);
            SAMPLER(sampler_EmissionMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float  fogFactor  : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Verilen 0..1 degeri yumusak gecisli basamaklara (2..5) boler.
            half ToonBasamak(half deger, half basamakSayisi, half yumusaklik)
            {
                half adim = max(floor(basamakSayisi + 0.5h), 2.0h);
                half olcekli = saturate(deger) * adim;
                half tam = floor(olcekli);
                half kesir = olcekli - tam;
                half gecis = smoothstep(0.5h - yumusaklik, 0.5h + yumusaklik, kesir);
                return saturate((tam + gecis) / adim);
            }

            // Ek isiklar (mesale, mantar, kristal) icin basamakli aydinlatma katkisi.
            half3 EkIsikToonHesapla(Light isik, half3 normalWS, half3 albedo)
            {
                half ndotl = saturate(dot(normalWS, isik.direction));
                half basamak = ToonBasamak(ndotl * isik.shadowAttenuation, _RampSteps, _RampSmoothness);

                // Mesafe azalmasini hafif basamaklandirarak isik havuzlarini okunur tut.
                half atten = isik.distanceAttenuation;
                half attenHalka = ToonBasamak(saturate(atten * 2.0h), _RampSteps, _RampSmoothness * 2.0h);
                half karmisAtten = lerp(atten, attenHalka * max(atten, 0.35h), 0.25h);

                return albedo * isik.color * (basamak * karmisAtten);
            }

            Varyings ToonVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs posInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInput = GetVertexNormalInputs(input.normalOS);

                output.positionCS = posInput.positionCS;
                output.positionWS = posInput.positionWS;
                output.normalWS = NormalizeNormalPerVertex(normInput.normalWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInput.positionCS.z);
                return output;
            }

            half4 ToonFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                UygulaDitherKesme(input.positionCS.xy, _BaseColor.a);

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half3 emissionSample = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;

                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(input.positionCS);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif

                // Forward+ (Cluster) dongusu icin InputData doldurulur.
                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = shadowCoord;
                inputData.fogCoord = input.fogFactor;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.bakedGI = SampleSH(normalWS);
                inputData.shadowMask = half4(1.0h, 1.0h, 1.0h, 1.0h);

                AmbientOcclusionFactor aoFactor = CreateAmbientOcclusionFactor(inputData.normalizedScreenSpaceUV, 1.0h);

                #ifdef _LIGHT_LAYERS
                    uint meshRenderingLayers = GetMeshRenderingLayer();
                #endif

                // --- Ortam + Ana Yonlu Isik (Lineer uzayda koyu yeralti paletlerini okunur tutar) ---
                Light anaIsik = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
                half anaNdotL = dot(normalWS, anaIsik.direction) * 0.5h + 0.5h;
                half anaHam = saturate(anaNdotL + _ShadowThreshold) * anaIsik.shadowAttenuation * anaIsik.distanceAttenuation;
                half anaRamp = ToonBasamak(anaHam, _RampSteps, _RampSmoothness);

                // Koyu yeralti ortam isigini lineer ezilmeden kurtar (tam siyahsa 0 kalir)
                half3 ortamIsik = sqrt(max(inputData.bakedGI, half3(0.0h, 0.0h, 0.0h))) * 6.5h;
                half3 anaAydinlatma = anaIsik.color * 3.8h * lerp(_ShadowColor.rgb, half3(1.0h, 1.0h, 1.0h), anaRamp);
                half3 yayinikRenk = albedo * (ortamIsik * aoFactor.indirectAmbientOcclusion + anaAydinlatma * aoFactor.directAmbientOcclusion);

                // --- Ek Isiklar (Nokta/Spot isiklari; Forward ve Forward+ uyumlu) ---
                #if defined(_ADDITIONAL_LIGHTS)
                    uint ekIsikSayisi = GetAdditionalLightsCount();

                    #if USE_CLUSTER_LIGHT_LOOP
                    [loop] for (uint lightIndex = 0u; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
                    {
                        CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                        Light ekIsik = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, aoFactor);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(ekIsik.layerMask, meshRenderingLayers))
                        #endif
                        {
                            yayinikRenk += EkIsikToonHesapla(ekIsik, normalWS, albedo) * aoFactor.directAmbientOcclusion;
                        }
                    }
                    #endif

                    LIGHT_LOOP_BEGIN(ekIsikSayisi)
                        Light ekIsik = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, aoFactor);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(ekIsik.layerMask, meshRenderingLayers))
                        #endif
                        {
                            yayinikRenk += EkIsikToonHesapla(ekIsik, normalWS, albedo) * aoFactor.directAmbientOcclusion;
                        }
                    LIGHT_LOOP_END
                #endif

                // Ek parlaklik carpani (cevrede 1.0, dusmanlarda 1.25 ile zeminden net ayirim)
                yayinikRenk *= _Parlaklik;

                // --- Kenar (Rim) Isigi: zeminden siluet ayirimi ---
                half fresnel = 1.0h - saturate(dot(normalWS, viewDirWS));
                half rimHam = pow(fresnel, _RimPower);
                half rimMaske = smoothstep(_RimThreshold - _RampSmoothness, _RimThreshold + _RampSmoothness, rimHam);
                yayinikRenk += _RimColor.rgb * (rimMaske * _RimStrength);

                // Yayinik isigi sinirla ki normal yuzeyler bloom esigini asmasin; sadece HDR emisyon parlasin.
                yayinikRenk = min(yayinikRenk, _MaxDiffuseBrightness.xxx);

                // --- HDR Emisyon (yalnizca vurgu ve altin hucreleri parlar) ---
                half3 emisyon = emissionSample * _EmissionColor.rgb * _EmissionStrength;
                half3 sonRenk = yayinikRenk + emisyon;

                // --- Kuresel Yeralti Yukseklik/Derinlik Solmasi ve Sis ---
                sonRenk = UygulaYeraltiSolma(sonRenk, input.positionWS.y);
                sonRenk = MixFog(sonRenk, input.fogFactor);

                return half4(sonRenk, 1.0h);
            }
            ENDHLSL
        }

        // =====================================================================
        // 2. GECIS: Ters Kabuk (Inverted Hull) Dis Hat — Ortografik Uyumlu
        // =====================================================================
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            Cull Front
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _SAYDAMLIK_DITHER

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float  fogFactor  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings OutlineVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                if (_OutlineWidth <= 0.001)
                {
                    output.positionCS = float4(0.0, 0.0, 0.0, 0.0);
                    return output;
                }

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(positionWS);

                // Normali ekran duzlemine izdusurerek ortografik ve perspektif kamerada tutarli ince cizgi uret.
                float3 normalVS = TransformWorldToViewDir(normalWS, true);
                float2 normalCS = mul((float2x2)UNITY_MATRIX_P, normalVS.xy);
                float len = length(normalCS);
                float2 yon = len > 0.0001 ? (normalCS / len) : float2(0.0, 0.0);

                float2 pikselNdc = 2.0 / _ScreenParams.xy;
                float cozunurlukOlcegi = _ScreenParams.y / 1080.0;
                // Ortografik kamerada (unity_OrthoParams.w == 1) size=9 bazli; perspektifte uzaklikla hafif incelir.
                float kameraOlcegi = lerp(
                    saturate(15.0 / max(positionCS.w, 0.1)),
                    9.0 / max(unity_OrthoParams.y, 0.5),
                    unity_OrthoParams.w);

                positionCS.xy += yon * (_OutlineWidth * cozunurlukOlcegi * kameraOlcegi) * pikselNdc * positionCS.w;

                output.positionCS = positionCS;
                output.positionWS = positionWS;
                output.fogFactor = ComputeFogFactor(positionCS.z);
                return output;
            }

            half4 OutlineFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                UygulaDitherKesme(input.positionCS.xy, _BaseColor.a);

                half3 renk = UygulaYeraltiSolma(_OutlineColor.rgb, input.positionWS.y);
                renk = MixFog(renk, input.fogFactor);
                return half4(renk, 1.0h);
            }
            ENDHLSL
        }

        // =====================================================================
        // 3. GECIS: Golge Atma (ShadowCaster)
        // =====================================================================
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
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings ShadowVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 ShadowFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return 0;
            }
            ENDHLSL
        }

        // =====================================================================
        // 4. GECIS: Derinlik (DepthOnly)
        // =====================================================================
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _SAYDAMLIK_DITHER

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                UygulaDitherKesme(input.positionCS.xy, _BaseColor.a);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // =====================================================================
        // 5. GECIS: Derinlik ve Normaller (DepthNormals — SSAO destegi icin)
        // =====================================================================
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #pragma multi_compile_local_fragment _ _SAYDAMLIK_DITHER
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RealtimeLights.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = NormalizeNormalPerVertex(TransformObjectToWorldNormal(input.normalOS));
                return output;
            }

            void DepthNormalsFrag(
                Varyings input,
                out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                UygulaDitherKesme(input.positionCS.xy, _BaseColor.a);

                #if defined(_GBUFFER_NORMALS_OCT)
                    float3 n = normalize(input.normalWS);
                    float2 octN = PackNormalOctQuadEncode(n);
                    float2 remapped = saturate(octN * 0.5 + 0.5);
                    outNormalWS = half4(PackFloat2To888(remapped), 0.0h);
                #else
                    float3 n = NormalizeNormalPerPixel(input.normalWS);
                    outNormalWS = half4(n, 0.0h);
                #endif

                #ifdef _WRITE_RENDERING_LAYERS
                    outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }

    Fallback Off
}
