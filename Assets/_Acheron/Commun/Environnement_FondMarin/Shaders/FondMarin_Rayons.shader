// Rayons de lumiere venant de la surface : additif, sans texture, intensite peinte dans l'alpha des sommets.
// Ils s'attenuent dans le brouillard d'eau et "respirent" lentement.
Shader "Acheron/Fond Marin Rayons"
{
    Properties
    {
        [MainColor] _BaseColor ("Couleur", Color) = (0.2, 0.55, 0.6, 1)
        _Intensite ("Intensite", Range(0, 1)) = 0.25
        _Vitesse ("Vitesse", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Rayons"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Intensite;
                float _Vitesse;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;    // a = intensite, r = phase de l'animation
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half intensite : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(ws);
                float dist = -TransformWorldToView(ws).z;
                half fog = saturate(dist * unity_FogParams.z + unity_FogParams.w);
                half anim = 0.7 + 0.3 * sin(_Time.y * _Vitesse + v.color.r * 6.2832);
                o.intensite = v.color.a * _Intensite * anim * fog;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(_BaseColor.rgb * (i.intensite * i.intensite * 4.0), 0);
            }
            ENDHLSL
        }
    }
}
