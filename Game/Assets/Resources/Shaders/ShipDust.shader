// Together: fairy dust in the air behind a flying ship: soft veils and soft round motes. Its light is even and never changes by itself; it only fades out with age.
Shader "Together/ShipDust"
{
    Properties { _Tint ("Tint", Color) = (1, 1, 1, 1) _Round ("Round motes", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off Cull Off
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint; float _Round;
            CBUFFER_END
            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; half4 c : COLOR; float3 uv : TEXCOORD0; float3 ws : TEXCOORD1; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.positionCS = TransformWorldToHClip(o.ws); o.c = i.c; o.uv = float3(i.uv, ComputeFogFactor(o.positionCS.z)); return o; }
            half4 frag(V i) : SV_Target
            {
                half a; if (_Round > 0.5) { half r = length(i.uv.xy - 0.5) * 2; a = smoothstep(1, 0.15, r); } else { half across = 1 - abs(i.uv.x * 2 - 1); a = across * across * (3 - 2 * across); }
                float dist = length(GetWorldSpaceViewDir(i.ws)); a *= _Round > 0.5 ? smoothstep(6, 22, dist) : smoothstep(2, 14, dist);      // (nothing of it comes up close before the eyes: a mote that goes by near one crosses the picture in a few moments)
                Light sun = GetMainLight(); half3 lit = max(SampleSH(half3(0, 1, 0)) + sun.color * saturate(sun.direction.y) * 0.5, half3(0.55, 0.50, 0.50));      // (it has a little light of its own, so it is there at night)
                half3 c = MixFog(i.c.rgb * _Tint.rgb * lit, i.uv.z); return half4(c, a * i.c.a * _Tint.a);
            }
            ENDHLSL
        }
    }
}
