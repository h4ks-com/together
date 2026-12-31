// Together: the glow round a ball of light: a square that always faces whoever looks, soft, with broad rays that turn as slowly as a cloud.
Shader "Together/Halo"
{
    Properties { _Color ("Colour", Color) = (1,0.6,0.8,1) _Second ("Second", Color) = (1,0.8,0.5,1) _Size ("Size", Float) = 1 _Strength ("Strength", Float) = 1 _Rays ("Rays", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color, _Second; float _Size, _Strength, _Rays;
            CBUFFER_END
            struct A { float4 p : POSITION; };
            struct V { float4 cs : SV_POSITION; float2 q : TEXCOORD0; };
            float n1(float x) { float i = floor(x), f = frac(x); f = f * f * (3 - 2 * f); return lerp(frac(sin(i * 127.1) * 43758.5), frac(sin((i + 1) * 127.1) * 43758.5), f); }
            V vert(A i)
            {
                V o; float3 c = TransformObjectToWorld(float3(0, 0, 0)), f = normalize(GetCameraPositionWS() - c);
                float3 r = cross(float3(0, 1, 0), f); r = r / max(length(r), 1e-4); float3 u = cross(f, r);
                o.q = i.p.xy * 2; o.cs = TransformWorldToHClip(c + (r * o.q.x + u * o.q.y) * _Size); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float d = length(i.q), a = atan2(i.q.y, i.q.x) / 6.2831853 + 0.5, fall = saturate(1 - d);
                float s = min(a, 1 - a) * 2;      // (the same both ways round, so the ring of rays has no seam)
                float rays = n1(s * 6 + _Time.y * 0.06) * (0.45 + 0.55 * n1(s * 11 - _Time.y * 0.09 + 40));
                float g = fall * fall * fall * 0.85 + fall * fall * rays * _Rays * 0.8;
                return half4(lerp(_Second.rgb, _Color.rgb, saturate(d * 1.6)) * g * _Strength, 0);
            }
            ENDHLSL
        }
    }
}
