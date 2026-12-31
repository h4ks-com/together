// Together: hairs of light in the sky town: moving air one can see, and the threads everything hangs by. Each is a flat ribbon that turns to
// whoever looks; one that would be thinner than a pixel is drawn a pixel wide and that much fainter, so nothing shimmers.
Shader "Together/OmLine"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-8" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "OmLight.hlsl"
            struct A { float4 p : POSITION; float3 t : NORMAL; float4 u : TEXCOORD0; float2 w : TEXCOORD1; };      // t: the way it runs; u: side, how far along, how thick, how clear; w: 0 air 1 thread, which stream
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float4 u : TEXCOORD1; nointerpolation float2 w : TEXCOORD2; };
            float4 _OmLoud;      // how clearly the streams 1..4 are seen just now (the wind of Wanderday only on its day)
            float4 _OmLoud2;
            V vert(A i)
            {
                V o; float3 ws = TransformObjectToWorld(i.p.xyz), t = TransformObjectToWorldDir(i.t), to = ws - _WorldSpaceCameraPos; float d = max(0.05, dot(to, -UNITY_MATRIX_V[2].xyz)); float3 s = cross(t, normalize(to)); s /= max(1e-3, length(s));
                if (i.w.x < 0.5) { float a = _OmClock * 0.7 + i.u.y * 0.11 + i.w.y; ws += (s * sin(a) + cross(s, t) * cos(a * 0.8)) * 0.10; }
                float px = 2 * d / (UNITY_MATRIX_P._m11 == 0 ? 1 : abs(UNITY_MATRIX_P._m11)) / _ScreenParams.y, r = i.u.z, wide = max(r, px * 0.75); ws += s * i.u.x * wide; o.ws = ws; o.cs = TransformWorldToHClip(ws); o.u = float4(i.u.x, i.u.y, wide, i.u.w * saturate(r / wide)); o.w = i.w; return o;
            }
            half4 frag(V i) : SV_Target
            {
                half2 reach = omReach(i.ws); half night = omNight(), side = 1 - i.u.x * i.u.x;
                if (i.w.x > 0.5) { half a = saturate(i.u.w * smoothstep(0, 0.35, side)); half3 c = half3(1, 0.93, 0.80) * (omSurround(half3(0, 0.8, 0), reach.y) * 0.75 + 0.18 + 0.28 * night); return omVeil(half4(omAir(c, i.ws) * a, a)); }
                float st = i.w.y; half loud = st < 0.5 ? 1 : st < 4.5 ? _OmLoud[(int)(st - 0.5)] : _OmLoud2[(int)min(3, st - 4.5)]; float go = i.u.y * 0.16 - _OmClock * 1.25; half run = 0.40 + 0.60 * pow(0.5 + 0.5 * sin(go + sin(go * 0.37) * 1.7), 2);
                half a = i.u.w * side * run * loud; half3 c = lerp(half3(0.78, 1, 0.95), half3(1, 0.96, 0.84), 0.5 + 0.5 * sin(i.u.y * 0.05)) * (0.85 + 0.55 * night); return omVeil(half4(c * a, a * 0.42));
            }
            ENDHLSL
        }
    }
}
