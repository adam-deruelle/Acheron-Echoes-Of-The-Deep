// Planete vue de loin, tout en une passe (leger pour Quest) :
// jour eclaire par le soleil (lumiere principale), terminateur doux, nuages qui defilent,
// reflet du soleil sur les oceans, lumieres des villes cote nuit, liseré d'atmosphere.
Shader "Acheron/Terre"
{
    Properties
    {
        _Jour ("Jour (RGB), masque oceans (A)", 2D) = "white" {}
        _Nuages ("Nuages (R), lumieres des villes (G)", 2D) = "black" {}
        _CouleurVilles ("Couleur des villes", Color) = (1, 0.72, 0.38, 1)
        _IntensiteVilles ("Intensite des villes", Float) = 1.6
        _CouleurAtmo ("Couleur atmosphere", Color) = (0.32, 0.58, 1, 1)
        _IntensiteAtmo ("Intensite atmosphere", Float) = 1.3
        _VitesseNuages ("Vitesse des nuages", Float) = 0.0015
        _Reflet ("Reflet sur les oceans", Float) = 0.7
        _Exposition ("Exposition", Float) = 1.15
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Terre"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Jour);   SAMPLER(sampler_Jour);
            TEXTURE2D(_Nuages); SAMPLER(sampler_Nuages);

            CBUFFER_START(UnityPerMaterial)
                float4 _Jour_ST;
                float4 _Nuages_ST;
                half4 _CouleurVilles;
                half _IntensiteVilles;
                half4 _CouleurAtmo;
                half _IntensiteAtmo;
                float _VitesseNuages;
                half _Reflet;
                half _Exposition;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                o.uv = i.uv;
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N = normalize(i.normalWS);
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light soleil = GetMainLight();
                float3 L = soleil.direction;

                half4 jour = SAMPLE_TEXTURE2D(_Jour, sampler_Jour, i.uv);
                half nuages = SAMPLE_TEXTURE2D(_Nuages, sampler_Nuages, i.uv + float2(_Time.y * _VitesseNuages, 0)).r;
                half villes = SAMPLE_TEXTURE2D(_Nuages, sampler_Nuages, i.uv).g;

                half ndl = dot(N, L);
                half facteurJour = smoothstep(-0.12, 0.22, ndl);
                half diffus = saturate(ndl * 0.92 + 0.08);

                half3 couleur = jour.rgb * diffus * soleil.color;

                // reflet du soleil sur l'eau
                float3 H = normalize(L + V);
                couleur += pow(saturate(dot(N, H)), 70.0) * jour.a * _Reflet * facteurJour * soleil.color;

                // nuages eclaires
                couleur = lerp(couleur, diffus * 1.05 * soleil.color, nuages * 0.92);

                // villes visibles la nuit, cachees par les nuages
                couleur += villes * (1 - facteurJour) * (1 - nuages) * _CouleurVilles.rgb * _IntensiteVilles;

                // atmosphere sur le bord, cote eclaire
                half fresnel = pow(1 - saturate(dot(N, V)), 3.0);
                couleur += _CouleurAtmo.rgb * fresnel * _IntensiteAtmo * saturate(ndl + 0.35);

                return half4(couleur * _Exposition, 1);
            }
            ENDHLSL
        }
    }
}
