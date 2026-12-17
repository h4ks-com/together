// Together: the ball of light thrown with the comet gloves. A skin of light with threads of electricity running over it, hot in
// the middle, its edge lit in another of its colours; it heaves a little as it throbs.
Shader "Together/Heart"
{
    Properties { _A ("First", Color) = (1,0.5,0.7,1) _B ("Second", Color) = (1,0.8,0.4,1) _C ("Third", Color) = (0.5,0.8,1,1) _Throb ("Throb", Float) = 1 _Fade ("Fade", Float) = 1 _Fine ("Fineness", Float) = 1 _Heave ("Heave", Float) = 0.05 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _A, _B, _C; float _Throb, _Fade, _Fine, _Heave;
            CBUFFER_END
            struct A { float4 p : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; };
            float hash(float3 p) { p = frac(p * 0.3183099 + float3(0.71, 0.113, 0.419)); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float thread(float3 p) { float r = 1 - abs(noise(p) * 2 - 1); return r; }
            V vert(A i)
            {
                V o; float3 d = normalize(i.p.xyz);
                float h = noise(d * 3 + _Time.y * 1.3) - 0.5 + 0.5 * (noise(d * 7 - _Time.y * 2.1) - 0.5);
                o.ws = TransformObjectToWorld(i.p.xyz * (1 + h * _Heave)); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(d); o.d = d; return o;
            }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y; float3 d = normalize(i.d), v = normalize(GetCameraPositionWS() - i.ws);
                float facing = abs(dot(normalize(i.n), v)), rim = 1 - facing;
                float3 bend = float3(noise(d * 2.3 + t * 0.4), noise(d * 2.3 + 9.1 - t * 0.35), noise(d * 2.3 + 17.7 + t * 0.3));
                float a = thread(d * 3.0 * _Fine + bend * 2.2 + t * 0.55), b = thread(d * 6.5 * _Fine - bend * 2.8 - t * 0.9), c = thread(d * 14 * _Fine + bend * 3 + t * 1.7);
                float fil = pow(a, 14) * 1.2 + pow(b, 16) * 0.9 + pow(c, 18) * 0.45;
                float heat = pow(facing, 2.6);
                half3 base = lerp(_A.rgb, _B.rgb, smoothstep(0.3, 0.7, noise(d * 1.7 * _Fine + bend - t * 0.25)));
                base = lerp(base, _C.rgb, rim * rim * 0.75);
                half3 col = base * (0.42 + 0.55 * heat) + base * fil * 1.9 + fil * 0.75 + heat * heat * 0.42 + lerp(_B.rgb, _C.rgb, 0.5) * pow(rim, 3) * 1.3;
                col *= _Throb; float alpha = saturate(0.34 + 0.42 * heat + fil * 0.8);
                return half4(col * _Fade, alpha * _Fade);
            }
            ENDHLSL
        }
    }
}
