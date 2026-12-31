// Together: rock, shells, corals, weed and what stands in the homes of Undertow (World/SeaTown.Draw.cs).
Shader "Together/SeaSolid"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        HLSLINCLUDE
        #include "SeaThing.hlsl"
        // the skin of rock: bumps the model is too coarse for
        float3 seaRough(float3 ws, float3 n, float near)
        {
            if (near < 0.01) return n; const float e = 0.035; float3 p = ws * 2.3, q = ws * 7.1 + 4.7;
            float a = tg_noise(p) + 0.42 * tg_noise(q); float3 g = float3(tg_noise(p + float3(e * 2.3, 0, 0)) + 0.42 * tg_noise(q + float3(e * 7.1, 0, 0)), tg_noise(p + float3(0, e * 2.3, 0)) + 0.42 * tg_noise(q + float3(0, e * 7.1, 0)), tg_noise(p + float3(0, 0, e * 2.3)) + 0.42 * tg_noise(q + float3(0, 0, e * 7.1))) - a;
            g = g / e * 0.24 * near; return normalize(n - (g - n * dot(g, n)));
        }
        // the small lights that live on it
        half3 seaSparks(float3 ws, half much, float d)
        {
            // (gone before they are as small as a dot of the picture, and none too bright when they are a few dots wide: else they flash as one moves)
            if (much < 0.02) return 0; float dots = 0.065 / max(seaDot(d), 1e-5); float3 q = ws * 1.7, c = floor(q - 0.5); half3 o = 0; float soft = 0.030 + d * 0.0011; float most = saturate(1.35 - d / 60) * smoothstep(1.0, 3.0, dots);
            if (most <= 0) return 0;
            [unroll] for (int k = 0; k < 8; k++)
            {
                float3 i = c + float3(k & 1, (k >> 1) & 1, k >> 2); float h = tg_hash(i + 3.1); if (h > much * 1.2) continue; float3 r = float3(tg_hash(i + 17.3), tg_hash(i + 31.7), tg_hash(i + 53.9)); float l = length(q - i - 0.1 - 0.8 * r);
                half3 col = r.x < 0.42 ? half3(0.075, 0.90, 0.87) : r.x < 0.68 ? half3(0.06, 0.79, 0.42) : r.x < 0.86 ? half3(0.33, 0.20, 1.0) : half3(1.0, 0.095, 0.46); o += col * (smoothstep(0.075 + soft, 0.02, l) + 0.10 * smoothstep(0.34, 0.05, l)) * (0.75 + 0.25 * sin(_SeaClock * (0.7 + r.y) + r.z * 60));
            }
            return o * lerp(0.7, 2.3, smoothstep(2.5, 7, dots)) * most;
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; centroid half3 n : TEXCOORD1; centroid half4 c : COLOR; centroid half3 glow : TEXCOORD2; centroid half4 k : TEXCOORD3; centroid half4 light : TEXCOORD4; centroid half4 lamp : TEXCOORD5; nointerpolation half kind : TEXCOORD6; };
            V vert(A i, uint id : SV_InstanceID)
            {
                InitIndirectDrawArgs(0); P q = seaPlace(i, GetIndirectInstanceID(id)); V o; o.ws = q.ws; o.cs = TransformWorldToHClip(q.ws); o.n = q.n; o.c = half4(srgb(i.c.rgb), i.c.a); o.kind = round(i.k.x * 255); o.k = half4(o.kind, i.k.y * i.k.y * _Inner, i.k.z, 0); o.light = q.light; o.lamp = q.lamp;
                half3 g = seaShine(i.g, i.e, i.k.w, q.size, distance(q.ws, _WorldSpaceCameraPos)); if ((int)(_Move + 0.5) == 5) g *= 0.72 + 0.28 * sin(i.p.x * 3 + _SeaClock * 0.8) + 0.12 * sin(i.p.y * 31 + _SeaClock * 2.4); o.glow = g; return o;
            }
            half4 frag(V i) : SV_Target
            {
                tgOpen(i.ws); float3 to = _WorldSpaceCameraPos - i.ws; float d = length(to); float3 eye = to / max(d, 1e-3); half3 n = normalize(i.n); bool back = dot(n, eye) < 0; if (back) n = -n; half3 base = i.c.rgb; int kind = (int)(i.kind + 0.5); half3 glow = i.glow; half open = i.k.z;
                if (kind == 0) { float near = saturate(1.25 - d / 38); n = seaRough(i.ws, n, near); base *= lerp(1, 0.72 + 0.56 * tg_noise(i.ws * 3.1), 0.8 * near); glow += seaSparks(i.ws, i.c.a, d); }
                half up = n.y * 0.5 + 0.5; half3 sky = lerp(_SeaLow.rgb, _SeaUp.rgb, up * up) * open; half3 by = i.light.rgb * (1.7 / (max(i.light.r, max(i.light.g, i.light.b)) + 1.7)); half3 light = sky + by * (0.45 + 0.55 * open) + seaBellOn(i.ws, n) + ((int)(_Move + 0.5) == 4 ? half3(0.16, 0.20, 0.21) : 0);
                half3 col = base * light * tgCelShade();
                half3 lamp = i.lamp.rgb * i.k.y; bool shell = kind == 2; half most = max(lamp.r, max(lamp.g, lamp.b)); half full = most / (most + 1.5); half3 hue = lamp / max(most, 1e-4);      // (never white, however near the lamp: bright, and of its color)
                lamp = hue * full; if (shell && !back) col += base * lerp(base, 1, 0.30) * lamp * 1.55; else { half by1 = i.k.y / (i.k.y + 1.1), strong = saturate(max(i.lamp.r, max(i.lamp.g, i.lamp.b)) * 0.8); col += base * lerp(hue, 1, 0.12 * by1) * half3(1.04, 0.97, 0.80) * by1 * strong * 1.75; }      // (seen from outside, the lamps in a home shine through its wall, as through a lampshade)
                if (kind == 1 || kind == 3) col += base * (_SeaUp.rgb * 0.30 * open + by * 0.25) * saturate(1 - abs(dot(n, eye)));      // (thin: light comes through at its edges)
                half f = 1 - saturate(dot(n, eye)); half gloss = kind == 4 ? 0.30 : shell ? 0.13 : kind == 0 ? 0.05 : 0.07; half fr = gloss * (0.25 + 0.75 * f * f * f); half3 r = reflect(-eye, n);
                col += seaColor(r, i.ws.y) * fr * (0.6 + 1.6 * open) + (kind == 4 || shell ? lamp * 0.05 * f : 0); if (shell && !back) col += lerp(half3(0.95, 0.62, 0.72), half3(0.55, 0.80, 0.98), saturate(r.y * 0.5 + 0.5)) * f * f * (_SeaUp.rgb * 0.35 + 0.02);      // (mother of pearl)
                return half4(tgSafe(col + glow * (1 + i.lamp.w)), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            struct D { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            D vert(A i, uint id : SV_InstanceID) { InitIndirectDrawArgs(0); D o; o.ws = seaPlace(i, GetIndirectInstanceID(id)).ws; o.cs = TransformWorldToHClip(o.ws); return o; }
            half frag(D i) : SV_Target { tgOpen(i.ws); return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            struct N { float4 cs : SV_POSITION; centroid half3 n : TEXCOORD0; float3 ws : TEXCOORD1; };
            N vert(A i, uint id : SV_InstanceID) { InitIndirectDrawArgs(0); P q = seaPlace(i, GetIndirectInstanceID(id)); N o; o.ws = q.ws; o.cs = TransformWorldToHClip(q.ws); o.n = q.n; return o; }
            half4 frag(N i) : SV_Target { tgOpen(i.ws); half3 n = normalize(i.n); if (dot(n, _WorldSpaceCameraPos - i.ws) < 0) n = -n; return half4(n, 0); }
            ENDHLSL
        }
    }
}
