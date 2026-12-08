Shader "BrokenDice/ToonRuh"
{
    Properties
    {
        [MainTexture] _BaseMap("Palet Dokusu", 2D) = "white" {}
        [MainColor]   _BaseColor("Ana Renk", Color) = (1, 1, 1, 1)

        [NoScaleOffset] _EmissionMap("Emisyon Dokusu", 2D) = "black" {}
        _EmissionColor("Emisyon Rengi", Color) = (0.55, 0.90, 0.95, 1.0)
        _EmissionStrength("Emisyon Siddeti (HDR)", Range(0.0, 6.0)) = 1.6

        [Header(Ruh Gorunumu)]
        _RuhRenk("Ruh Soguk Tonu", Color) = (0.45, 0.80, 0.88, 1.0)
        _RuhTonKarisim("Ruh Tonu Karisimi", Range(0.0, 1.0)) = 0.58
        _Alpha("Saydamlik", Range(0.0, 1.0)) = 0.55

        [Header(Fresnel Kenar Parlamasi)]
        _FresnelColor("Fresnel Rengi", Color) = (0.58, 0.96, 1.0, 1.0)
        _FresnelPower("Fresnel Keskinligi", Range(0.5, 8.0)) = 2.4
        _FresnelStrength("Fresnel Siddeti", Range(0.0, 3.0)) = 1.2

        [Header(Hafif Toon)]
        _RampSteps("Basamak Sayisi", Range(2.0, 4.0)) = 2.0
        _ShadowColor("Golge Rengi", Color) = (0.14, 0.24, 0.30, 1.0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "ToonRuhForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex RuhVertex
            #pragma fragment RuhFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // SRP Batcher uyumlu malzeme tamponu
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4  _BaseColor;
                half4  _EmissionColor;
                half   _EmissionStrength;
                half4  _RuhRenk;
                half   _RuhTonKarisim;
                half   _Alpha;
                half4  _FresnelColor;
                half   _FresnelPower;
                half   _FresnelStrength;
                half   _RampSteps;
                half4  _ShadowColor;
            CBUFFER_END

            // Kuresel yeralti solma parametreleri
            float4 _YeraltiUstSolma;
            half4  _YeraltiUstRenk;
            float4 _YeraltiAltSolma;
            half4  _YeraltiAltRenk;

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

            Varyings RuhVertex(Attributes input)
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

            half4 RuhFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 paletRenk = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                half3 ruhTaban = lerp(paletRenk, _RuhRenk.rgb, _RuhTonKarisim);
                half3 emisyonOrnek = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;

                half3 normalWS = normalize(input.normalWS);
                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // Hafif basamakli aydinlatma ile hayalet hacmini belirginlestir.
                Light anaIsik = GetMainLight();
                half ndotl = dot(normalWS, anaIsik.direction) * 0.5h + 0.5h;
                half adim = max(floor(_RampSteps + 0.5h), 2.0h);
                half ramp = saturate(floor(ndotl * adim + 0.5h) / adim);
                half3 aydinlik = lerp(_ShadowColor.rgb, half3(1.0h, 1.0h, 1.0h), ramp);

                // Soguk fresnel kenar parlamasi
                half fresnel = pow(1.0h - saturate(dot(normalWS, viewDirWS)), _FresnelPower);
                half3 kenarParlama = _FresnelColor.rgb * (fresnel * _FresnelStrength);

                half3 emisyon = emisyonOrnek * _EmissionColor.rgb * _EmissionStrength;
                half3 sonRenk = ruhTaban * aydinlik + kenarParlama + emisyon;

                sonRenk = UygulaYeraltiSolma(sonRenk, input.positionWS.y);
                sonRenk = MixFog(sonRenk, input.fogFactor);

                // Kenarlarda hafifce daha opak, ortada nefes animasyonuna acik saydamlik
                half sonAlfa = saturate(_Alpha + fresnel * 0.32h);
                return half4(sonRenk, sonAlfa);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
