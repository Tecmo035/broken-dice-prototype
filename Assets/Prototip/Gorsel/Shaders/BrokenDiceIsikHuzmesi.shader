Shader "BrokenDice/IsikHuzmesi"
{
    Properties
    {
        [MainColor] _BaseColor("Huzme Rengi", Color) = (0.62, 0.78, 0.88, 0.07)
        _KenarYumusaklik("Kenar Yumusaklik Gucu", Range(0.5, 6.0)) = 2.6
        _AltSolma("Alt Yumusaklik", Range(0.01, 0.8)) = 0.38
        _UstSolma("Ust Yumusaklik", Range(0.01, 0.6)) = 0.28
        _TitremeHizi("Hafif Titreme Hizi", Range(0.0, 2.0)) = 0.35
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
            Name "IsikHuzmesiForward"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex HuzmeVert
            #pragma fragment HuzmeFrag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half  _KenarYumusaklik;
                half  _AltSolma;
                half  _UstSolma;
                float _TitremeHizi;
            CBUFFER_END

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

            Varyings HuzmeVert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                VertexPositionInputs posInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInput = GetVertexNormalInputs(input.normalOS);
                o.positionCS = posInput.positionCS;
                o.positionWS = posInput.positionWS;
                o.normalWS = NormalizeNormalPerVertex(normInput.normalWS);
                o.uv = input.uv;
                o.fogFactor = ComputeFogFactor(posInput.positionCS.z);
                return o;
            }

            half4 HuzmeFrag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // Koni kenarlarinda yumusak fresnel solmasi (keskin cizgi olusmasin)
                half kenar = pow(saturate(abs(dot(n, v))), _KenarYumusaklik);

                // Dikey UV.y: 0 = zemin, 1 = tavan catlagi (yere degdigi yer yumusak erir)
                half altGecis = smoothstep(0.0h, _AltSolma, (half)input.uv.y);
                altGecis *= altGecis;
                half ustGecis = smoothstep(1.0h, 1.0h - _UstSolma, (half)input.uv.y);

                // Cok hafif toz/hava dalgalanmasi
                half dalga = 0.90h + 0.10h * (half)sin(_Time.y * _TitremeHizi + input.uv.x * 6.28318);

                half alfa = _BaseColor.a * kenar * altGecis * ustGecis * dalga;
                half3 renk = _BaseColor.rgb;
                return half4(renk, saturate(alfa));
            }
            ENDHLSL
        }
    }

    Fallback Off
}
