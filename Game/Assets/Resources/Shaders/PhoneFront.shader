// Together: what I hold right before my eyes lies in front of everything else. Drawn over its outline first, this puts the depth there as far away as it goes; the thing itself is drawn after it.
Shader "Together/PhoneFront"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} _Cutoff ("Cut away under", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "AlphaTest+30" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ColorMask 0 ZWrite On ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float _Cutoff;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o; o.positionCS = TransformWorldToHClip(TransformObjectToWorld(i.p.xyz)); o.uv = TRANSFORM_TEX(i.uv, _MainTex);
                #if UNITY_REVERSED_Z
                o.positionCS.z = o.positionCS.w * 1e-6;
                #else
                o.positionCS.z = o.positionCS.w * 0.999999;
                #endif
                return o;
            }
            half4 frag(V i) : SV_Target { if (_Cutoff > 0) clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
    }
}
