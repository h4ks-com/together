// Together: a cloud with a body. The box holds, for every place in it, how far it is from the cloud's skin (_Sd) and how much light finds its
// way there, from which side more (_Lit; both made by Art/world/towns/overmorrow_cloud.py). The line of sight goes through free air in long
// strides, feels its way at the skin, where small billows are added (_Puffs), and gathers what lies behind it, as far as the first solid thing.
// It says how far off the cloud begins, so that what stands before it keeps its smooth edges, and people (who are not in the picture of
// distances) are not covered by what is behind them. When one's own eyes are in it, it is drawn in two parts: all that is further away than
// one's own character, and last of all the thin mist before that (_Span).
Shader "Together/OmBank"
{
    // (all that differs from cloud to cloud has to be named here and stand in the block below: else the card keeps the first cloud's numbers for all)
    Properties
    {
        _Sd ("Distance to the skin", 3D) = "black" {}
        _Lit ("Light", 3D) = "white" {}
        _Puffs ("Billows", 3D) = "gray" {}
        _BoxLo ("", Vector) = (0, 0, 0, 0)
        _BoxSize ("", Vector) = (1, 1, 1, 0)
        _LitScale ("", Vector) = (1, 1, 1, 0)
        _Own0 ("", Vector) = (1, 0, 0, 0)
        _Own1 ("", Vector) = (0, 1, 0, 0)
        _Own2 ("", Vector) = (0, 0, 1, 0)
        _SunOwn ("", Vector) = (0, 1, 0, 0)
        _UpOwn ("", Vector) = (0, 1, 0, 0)
        _Span ("", Vector) = (0, 10000000, 1, 0)
        _Scale ("", Float) = 1
        _Unit ("", Float) = 0.3
        _Home ("", Float) = 0
        _Steps ("", Float) = 90
        _Clear ("", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-60" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front ZWrite Off ZTest LEqual Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #include "OmLight.hlsl"
            #include "Assets/Resources/Shaders/SkyCommon.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            TEXTURE3D(_Sd); SAMPLER(sampler_Sd); TEXTURE3D(_Lit); SAMPLER(sampler_Lit); TEXTURE3D(_Puffs); SAMPLER(sampler_Puffs);
            CBUFFER_START(UnityPerMaterial)
            float4 _BoxLo, _BoxSize, _LitScale; // the box, in the cloud's own meters; how much of the light's box it is
            float4 _Own0, _Own1, _Own2;         // from the world into it (three rows)
            float4 _SunOwn, _UpOwn, _Span;      // the sun's and the sky's direction in it; the stretch of the line of sight this part draws, and how thick it is there
            float _Scale;                       // how many of the world's meters one of its own is
            float _Unit, _Home, _Steps, _Clear; // meters a count of distance is; 1: the town's own cloud, that its lights shine on; how many steps at most; how solid it is (a cloud that comes or goes)
            CBUFFER_END
            float4 _OmGlowAt[4]; float4 _OmGlowOf[4];      // the town's lights as the cloud sees them (its own meters; w: how far they reach)
            struct A { float4 p : POSITION; };
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            V vert(A i) { V o; o.ws = TransformObjectToWorld(i.p.xyz); o.cs = TransformWorldToHClip(o.ws); return o; }
            float ign(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }

            static half3 paintLight, paintShade, paintDeep;
            half3 shade(float3 u, float3 p, float3 d, half n, half thin, float px)
            {
                half4 l = SAMPLE_TEXTURE3D_LOD(_Lit, sampler_Lit, u * _LitScale.xyz, 0); half3 c1 = (l.gba * 255 - 128) / 127; half c0 = l.r;
                half sun = saturate(c0 + dot(c1, _SunOwn.xyz)), up = saturate(c0 + 0.85 * dot(c1, _UpOwn.xyz)), low = saturate(c0 - 0.85 * dot(c1, _UpOwn.xyz)), open = saturate(pow(max(c0, 0.02), 0.42) * 1.12);
                half3 c = lerp(paintDeep, paintShade, saturate(open + 0.35 * (up - low))); half lit = smoothstep(0.04, 0.80, sun); c = lerp(c, paintLight, saturate(lit * 0.92 + 0.22 * up * open));
                // deep inside, where the eye has got used to less, small differences are seen: from violet hollows to creamy light where the sun nearly comes through
                half3 inn = lerp(lerp(paintDeep, paintShade, 0.72), paintLight * half3(1.0, 0.965, 0.94), smoothstep(0.03, 0.27, sun) * 0.82 + 0.10); c = lerp(inn, c, smoothstep(0.20, 0.34, c0));
                // every billow has a side toward the light
                float3 toward = c1 + _UpOwn.xyz * 0.02; toward /= max(1e-3, length(toward)); half n2 = SAMPLE_TEXTURE3D_LOD(_Puffs, sampler_Puffs, (p + toward * (2.0 + px)) / 27.0, log2(max(1, px * 64 / 27.0))).r * 2 - 1, n1 = SAMPLE_TEXTURE3D_LOD(_Puffs, sampler_Puffs, p / 27.0, log2(max(1, px * 64 / 27.0))).r * 2 - 1; half small = saturate(1.35 - px * 1.15); c *= lerp(1, lerp(0.80, 1.13, saturate(0.5 + (n2 - n1) * 0.95)), small);
                float s1 = SAMPLE_TEXTURE3D_LOD(_Sd, sampler_Sd, u, 0).r, s2 = SAMPLE_TEXTURE3D_LOD(_Sd, sampler_Sd, u + toward * 11.0 / _BoxSize.xyz, 0).r; half form = saturate(0.5 + (s2 - s1) * 255 * _Unit / 22.0); c *= lerp(1, lerp(half3(0.80, 0.77, 0.90), half3(1.09, 1.07, 1.03), form), saturate(0.25 + px * 1.2) * smoothstep(0.10, 0.30, c0));
                // the light goes on inside: warm where the sun is behind it, and a bright rim when one looks toward the sun through its edge
                half to = saturate(dot(d, _SunOwn.xyz)); c += _OmSun.rgb * (lit * 0.10 + pow(to, 7) * 0.42 * thin * (0.25 + 0.75 * sun)); c *= lerp(0.84, 1.07, saturate(0.5 - n * 0.42));
                if (_Home > 0.5) [unroll] for (int i = 0; i < 4; i++) { float3 q = _OmGlowAt[i].xyz - p; c += _OmGlowOf[i].rgb / (1 + dot(q, q) / (_OmGlowAt[i].w * _OmGlowAt[i].w)); }
                return c;
            }
            float off(float2 uv, float k)      // how far off the first solid thing is there
            {
                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                return raw <= 0.0 ? 1e7 : LinearEyeDepth(raw, _ZBufferParams) * k;
            #else
                return raw >= 1.0 ? 1e7 : LinearEyeDepth(raw, _ZBufferParams) * k;
            #endif
            }
            half4 frag(V i, out float zed : SV_Depth) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(i.cs), e = 1.0 / _ScaledScreenParams.xy; float3 rd = normalize(i.ws - _WorldSpaceCameraPos); float k = 1.0 / max(1e-3, dot(rd, -UNITY_MATRIX_V[2].xyz)) / _Scale;
                float far = off(uv, k), most = max(max(far, off(uv + float2(e.x, 0), k)), max(max(off(uv - float2(e.x, 0), k), off(uv + float2(0, e.y), k)), off(uv - float2(0, e.y), k)));
                float4 e1 = float4(_WorldSpaceCameraPos, 1); float3 o = float3(dot(_Own0, e1), dot(_Own1, e1), dot(_Own2, e1)), d = float3(dot(_Own0.xyz, rd), dot(_Own1.xyz, rd), dot(_Own2.xyz, rd)) * _Scale; d = abs(d) < 1e-5 ? 1e-5 : d;
                float3 a = (_BoxLo.xyz - o) / d, b = (_BoxLo.xyz + _BoxSize.xyz - o) / d, mn = min(a, b), mx = max(a, b); float t0 = max(max(mn.x, mn.y), max(mn.z, _Span.x)), t1 = min(min(mx.x, mx.y), min(mx.z, min(most, _Span.y))); if (t1 <= t0) discard;
                // From outside it is painted with the sky's own clouds' paints, so that it is one of them; in the town's hollow it keeps the light the town was made in
                paintLight = _OmLight.rgb; paintShade = _OmShade.rgb; paintDeep = _OmDeep.rgb; half3 paintFar = _OmFar.rgb;
                half3 mid = (o - _BoxLo.xyz) / _BoxSize.xyz * 2 - 1; half rich = saturate(_TgSkyRich) * (_Home > 0.5 ? smoothstep(1.0, 1.5, max(abs(mid.x), max(abs(mid.y), abs(mid.z)))) : 1);
                UNITY_BRANCH if (rich > 0.001)
                {
                    TgSky s = tgSkyNow(); TgTone tone = tgrich_tone(s); float m = saturate(dot(rd, normalize(s.sunDir))); float3 air = tgrich_air(s, tone, rd, max(rd.y, 0)), l, sh, dp; tgrich_paints(s, tone, air, m * m, l, sh, dp);
                    paintLight = lerp(paintLight, l, rich); paintShade = lerp(paintShade, lerp(sh, l, 0.12), rich); paintDeep = lerp(paintDeep, lerp(dp, sh, 0.4), rich); paintFar = lerp(paintFar, air, rich);
                }
                float jit = ign(i.cs.xy), t = t0 + 0.01, T = 1, near = -1; half3 C = 0; int count = (int)_Steps;
                float cone = 2 / abs(UNITY_MATRIX_P._m11) / _ScreenParams.y;      // how wide a pixel is, a meter off
                [loop] for (int n0 = 0; n0 < count; n0++)
                {
                    if (near >= 0 && t >= far) break;      // (begun before a solid thing: it ends there)
                    float3 p = o + d * t, u = (p - _BoxLo.xyz) / _BoxSize.xyz; float sd = (SAMPLE_TEXTURE3D_LOD(_Sd, sampler_Sd, u, 0).r * 255 - 128) * _Unit; float px = cone * t, amp = 2.3 * saturate(1.25 - px * 0.10), edge = (1.0 + px * 0.8) * (1 + 2.5 * rich * smoothstep(150, 700, t * _Scale));      // (further off its skin is feathered)
                    if (sd > amp * 1.35 + edge) { t += max((sd - amp) * 0.78, 0.6); if (t >= t1) break; continue; }
                    float3 q = p / 27.0; half n = SAMPLE_TEXTURE3D_LOD(_Puffs, sampler_Puffs, q, log2(max(1, px * 64 / 27.0))).r * 2 - 1; n = n * 0.72 + (SAMPLE_TEXTURE3D_LOD(_Puffs, sampler_Puffs, q * 3.7 + 0.31, log2(max(1, px * 237 / 27.0))).r * 2 - 1) * 0.28 * saturate(1.4 - px * 0.6);
                    float v = sd + amp * n, rho = smoothstep(edge, -edge * 1.6, v), st = max(0.95 + px * 1.1 + t * 0.002, (v - edge) * 0.6); st = min(st * (0.8 + 0.4 * frac(jit + n0 * 0.618)), t1 - t + 0.02);
                    if (rho > 0.004) { if (near < 0) near = t; half al = 1 - exp(-0.20 * rho * st * _Clear * _Span.z); C += (T * al) * shade(u, p, d, n, saturate(T * 1.2), px); T *= 1 - al; if (T < 0.012) { C /= 1 - T; T = 0; break; } }
                    t += st; if (t >= t1) break;
                }
                half A = 1 - T; if (A < 0.003) discard;
                // the air between: thinner up high
                half h = (1 - exp(-near * _Scale * 0.00016)) * 0.75; C = lerp(C, paintFar * A, h);
                float4 cs = TransformWorldToHClip(_WorldSpaceCameraPos + rd * (near * _Scale)); zed = _Span.w > 0.5 || cs.w < _ProjectionParams.y * 1.02 ? (UNITY_NEAR_CLIP_VALUE > 0 ? 1.0 : 0.0) : saturate(cs.z / cs.w); return half4(C, A);
            }
            ENDHLSL
        }
    }
}
