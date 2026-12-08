Shader "BrokenDice/ToonSu"
{
    Properties
    {
        [MainColor] _BaseColor("Ana Su Rengi", Color) = (0.384, 0.541, 0.259, 1.0)
        _DeepColor("Derin Su Rengi", Color) = (0.200, 0.306, 0.161, 1.0)
        _HighlightColor("Vurgu Parilti Rengi", Color) = (0.596, 0.722, 0.290, 1.0)
        _TemelEmisyon("Taban Zehirli Emisyon", Range(0.0, 1.5)) = 0.30
        _EmissionStrength("Parilti Emisyon Siddeti", Range(0.0, 5.0)) = 0.45

        [Header(Dalga ve Hareket)]
        _WaveSpeed("Dalga Hizi", Range(0.0, 4.0)) = 0.65
        _WaveScale("Dalga Olcegi", Range(0.2, 8.0)) = 1.25
        _WaveHeight("Dalga Yuksekligi", Range(0.0, 0.15)) = 0.022
        _RippleThreshold("Parilti Esigi", Range(0.3, 0.98)) = 0.74
        _SuFaz("Su Fazi", Float) = 0.0
        _DalgaGenlikCarpani("Dalga Genlik Carpani", Range(0.1, 2.5)) = 1.0

        [Header(Toon Golgelendirme)]
        _RampSteps("Basamak Sayisi", Range(2.0, 5.0)) = 3.0
        _RampSmoothness("Basamak Yumusakligi", Range(0.005, 0.2)) = 0.05
        _ShadowColor("Golge Rengi", Color) = (0.14, 0.20, 0.14, 1.0)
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

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _DeepColor;
            half4 _HighlightColor;
            half  _TemelEmisyon;
            half  _EmissionStrength;
            float _WaveSpeed;
            float _WaveScale;
            float _WaveHeight;
            half  _RippleThreshold;
            float _SuFaz;
            float _DalgaGenlikCarpani;
            half  _RampSteps;
            half  _RampSmoothness;
            half4 _ShadowColor;
        CBUFFER_END

        // Kuresel yeralti yukseklik solma parametreleri (YeraltiAtmosferi tarafindan atanir)
        float4 _YeraltiUstSolma;
        half4  _YeraltiUstRenk;
        float4 _YeraltiAltSolma;
        half4  _YeraltiAltRenk;

        // Etkin dalga zamanini hesaplar (SuYuzeyi bileseni _SuFaz verirse onu kullanir)
        float EtkinSuZamani()
        {
            return _SuFaz > 0.0001 ? _SuFaz : (_Time.y * _WaveSpeed);
        }

        // Dunya XZ koordinatlarina gore iki katmanli yumusak dalga yuksekligi
        float SuDalgasi(float2 xz, float zaman)
        {
            float2 p = xz * _WaveScale;
            float d1 = sin(p.x * 1.15 + zaman * 1.35 + cos(p.y * 0.85 - zaman * 0.9));
            float d2 = cos(p.y * 1.30 - zaman * 1.10 + sin(p.x * 0.95 + zaman * 0.7));
            return (d1 * 0.55 + d2 * 0.45);
        }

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
        ENDHLSL

        Pass
        {
            Name "ToonSuForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SuVertex
            #pragma fragment SuFragment

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float3 positionWS : TEXCOORD0;
                float  fogFactor  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            half ToonBasamak(half deger, half basamakSayisi, half yumusaklik)
            {
                half adim = max(floor(basamakSayisi + 0.5h), 2.0h);
                half olcekli = saturate(deger) * adim;
                half tam = floor(olcekli);
                half kesir = olcekli - tam;
                half gecis = smoothstep(0.5h - yumusaklik, 0.5h + yumusaklik, kesir);
                return saturate((tam + gecis) / adim);
            }

            Varyings SuVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float zaman = EtkinSuZamani();
                float dalga = SuDalgasi(posWS.xz, zaman);
                posWS.y += dalga * _WaveHeight * _DalgaGenlikCarpani;

                output.positionWS = posWS;
                output.positionCS = TransformWorldToHClip(posWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 SuFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float zaman = EtkinSuZamani();
                float2 xz = input.positionWS.xz;

                // Analitik sonlu fark ile yumusak dalga normali uret
                const float eps = 0.08;
                float hC = SuDalgasi(xz, zaman);
                float hX = SuDalgasi(xz + float2(eps, 0.0), zaman);
                float hZ = SuDalgasi(xz + float2(0.0, eps), zaman);
                float egim = 0.28 * _DalgaGenlikCarpani;
                half3 normalWS = normalize(half3((hC - hX) * egim / eps, 1.0h, (hC - hZ) * egim / eps));

                // Iki katmanli kayan yuzey deseni (zehirli balcik/akinti halkalari)
                float2 uv1 = xz * (_WaveScale * 0.55) + float2(zaman * 0.18, -zaman * 0.14);
                float2 uv2 = xz * (_WaveScale * 0.90) + float2(-zaman * 0.12, zaman * 0.20);
                float desen1 = sin(uv1.x * 2.1 + cos(uv1.y * 1.9));
                float desen2 = cos(uv2.y * 2.4 - sin(uv2.x * 2.2));
                half karma = saturate((half)((desen1 * 0.5 + desen2 * 0.5) * 0.5 + 0.5));

                // Basamakli toon renk gecisi: derin mor-yesil -> Orman ara ton yesil
                half tonBasamak = ToonBasamak(karma, _RampSteps, _RampSmoothness);
                half3 albedo = lerp(_DeepColor.rgb, _BaseColor.rgb, tonBasamak);

                // Ince vurgu parilti seritleri (sadece ust tepe noktalarinda bloom icin HDR)
                half pariltiMaske = smoothstep(_RippleThreshold, _RippleThreshold + 0.08h, karma);
                albedo = lerp(albedo, _HighlightColor.rgb, pariltiMaske * 0.55h);

                // Isiklandirma (ana + ek nokta isiklari)
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord = ComputeScreenPos(input.positionCS);
                #else
                    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif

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

                Light anaIsik = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
                half anaRamp = ToonBasamak(saturate(dot(normalWS, anaIsik.direction) * 0.5h + 0.5h) * anaIsik.shadowAttenuation,
                    _RampSteps, _RampSmoothness);
                half3 ortamIsik = sqrt(max(inputData.bakedGI, half3(0.0h, 0.0h, 0.0h))) * 5.0h;
                half3 aydinlatma = ortamIsik + anaIsik.color * 3.0h * lerp(_ShadowColor.rgb, half3(1.0h, 1.0h, 1.0h), anaRamp);

                #if defined(_ADDITIONAL_LIGHTS)
                    uint ekSayisi = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(ekSayisi)
                        Light ek = GetAdditionalLight(lightIndex, inputData, inputData.shadowMask, aoFactor);
                        half ndl = ToonBasamak(saturate(dot(normalWS, ek.direction)) * ek.shadowAttenuation,
                            _RampSteps, _RampSmoothness);
                        aydinlatma += ek.color * (ndl * ek.distanceAttenuation);
                    LIGHT_LOOP_END
                #endif

                half3 yayinik = min(albedo * aydinlatma, half3(0.95h, 0.95h, 0.95h));
                // Zehirli su yuzeyinin belirgin yesil okunmasi icin hafif taban emisyonu + dalga pariltisi
                half3 emisyon = albedo * _TemelEmisyon + _HighlightColor.rgb * (pariltiMaske * _EmissionStrength);
                half3 sonRenk = yayinik + emisyon;

                sonRenk = UygulaYeraltiSolma(sonRenk, input.positionWS.y);
                sonRenk = MixFog(sonRenk, input.fogFactor);
                return half4(sonRenk, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings DepthVert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
