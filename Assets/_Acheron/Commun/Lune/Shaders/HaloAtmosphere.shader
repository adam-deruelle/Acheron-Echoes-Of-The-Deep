// Halo d'atmosphere autour d'une planete : sphere un peu plus grande que la planete (rayon du mesh 0.5),
// faces arriere, additif. Calcul geometrique : distance entre le rayon de vue et le centre de la planete.
// Lumineux au ras de la planete, nul au bord du halo. Plus sombre cote nuit.
Shader "Acheron/HaloAtmosphere"
{
    Properties
    {
        _Couleur ("Couleur", Color) = (0.3, 0.55, 1, 1)
        _Intensite ("Intensite", Float) = 1
        _Rapport ("Taille du halo / taille de la planete", Float) = 1.15
        _Puissance ("Douceur", Float) = 2.5
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Halo"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite Off
            Blend One One

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Couleur;
                half _Intensite;
                float _Rapport;
                half _Puissance;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 centreWS : TEXCOORD1;
                float rayon : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.centreWS = TransformObjectToWorld(float3(0, 0, 0));
                o.rayon = length(TransformObjectToWorld(float3(0.5, 0, 0)) - o.centreWS);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 cam = GetCameraPositionWS();
                float3 d = normalize(i.positionWS - cam);
                float3 oc = i.centreWS - cam;
                float t = dot(oc, d);
                float3 proche = cam + d * t;                 // point du rayon le plus proche du centre
                float b = length(proche - i.centreWS);
                float rPlanete = i.rayon / _Rapport;
                half x = saturate((b - rPlanete) / (i.rayon - rPlanete));
                half halo = pow(1 - x, _Puissance);
                half eclaire = saturate(dot(normalize(proche - i.centreWS), GetMainLight().direction) + 0.45);
                return half4(_Couleur.rgb * halo * eclaire * _Intensite, 1);
            }
            ENDHLSL
        }
    }
}
