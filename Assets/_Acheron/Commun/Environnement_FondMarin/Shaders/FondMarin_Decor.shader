// Decor du fond marin : couleur par sommet, grain, caustiques animees, balancement des algues.
// Aucune lumiere temps reel : l'eclairage est peint dans les sommets (pense pour Quest autonome).
// Couleur de sommet : rgb = teinte (lineaire), a = amplitude du balancement (0 = immobile).
// Le brouillard lineaire est calcule ici, sans mot-cle : il suit RenderSettings (regle par
// AmbianceSousMarine) et ne peut pas etre supprime a la compilation.
Shader "Acheron/Fond Marin Decor"
{
    Properties
    {
        [MainTexture] _BaseMap ("Grain", 2D) = "white" {}
        _CausticMap ("Caustiques", 2D) = "black" {}
        _CausticColor ("Couleur des caustiques", Color) = (0.25, 0.6, 0.6, 1)
        _CausticScale ("Taille des caustiques (m)", Float) = 7
        _CausticSpeed ("Vitesse des caustiques", Float) = 0.02
        _SwayAmp ("Balancement (m)", Float) = 0.35
        _SwaySpeed ("Vitesse du balancement", Float) = 0.8
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Cull [_Cull]

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_CausticMap); SAMPLER(sampler_CausticMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _CausticColor;
            float _CausticScale;
            float _CausticSpeed;
            float _SwayAmp;
            float _SwaySpeed;
            float _Cull;
        CBUFFER_END

        float3 Balancer(float3 ws, half amplitude)
        {
            float t = _Time.y * _SwaySpeed;
            float2 o = float2(sin(t + ws.x * 0.45 + ws.y * 0.5), cos(t * 0.83 + ws.z * 0.4 + ws.y * 0.4));
            ws.xz += o * (_SwayAmp * amplitude);
            return ws;
        }
        ENDHLSL

        Pass
        {
            Name "Decor"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;      // xy = grain, zw = caustiques
                half4 color : TEXCOORD1;    // rgb = teinte, a = exposition aux caustiques
                half fog : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = Balancer(TransformObjectToWorld(v.positionOS.xyz), v.color.a);
                o.positionCS = TransformWorldToHClip(ws);
                o.uv.xy = TRANSFORM_TEX(v.uv, _BaseMap);
                o.uv.zw = ws.xz / _CausticScale + _Time.y * _CausticSpeed * float2(1.0, 0.6);
                o.color.rgb = v.color.rgb;
                o.color.a = saturate(TransformObjectToWorldNormal(v.normalOS).y);
                float dist = -TransformWorldToView(ws).z;
                o.fog = saturate(dist * unity_FogParams.z + unity_FogParams.w);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half grain = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv.xy).r;
                half c = SAMPLE_TEXTURE2D(_CausticMap, sampler_CausticMap, i.uv.zw).r;
                c = saturate(c * 1.45 - 0.45);
                half3 col = i.color.rgb * (grain * 2.0);
                col += col * _CausticColor.rgb * (c * i.color.a * 4.0);
                col = lerp(unity_FogColor.rgb, col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma multi_compile_instancing

            struct AttributesD
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct VaryingsD
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsD vertDepth(AttributesD v)
            {
                VaryingsD o = (VaryingsD)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformWorldToHClip(Balancer(TransformObjectToWorld(v.positionOS.xyz), v.color.a));
                return o;
            }
            half4 fragDepth(VaryingsD i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
}
