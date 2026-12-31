// What Undertow is made of (World/SeaTown.Draw.cs): every model once, and a long list of where it stands. A corner knows its paint, the light it has
// of its own, how much it gets of the lamps in its home, how open it lies and how far it is from its root; the shader makes rock, shell, leaf and
// jelly of that, and moves what moves in the water.
#ifndef TG_SEA_THING
#define TG_SEA_THING
#include "TownLight.hlsl"
#include "SeaWater.hlsl"
#include "OpenHome.hlsl"
#define UNITY_INDIRECT_DRAW_ARGS IndirectDrawIndexedArgs
#include "UnityIndirect.cginc"
struct Stand { float4 at; float4 turn; float4 light; float4 lamp; };      // at.w: how big; light.w: a number of its own; lamp.w: how awake (a sheep that is stroked, a house whose people are home)
StructuredBuffer<Stand> _Stands; StructuredBuffer<uint> _Which;
float _First, _Move, _Bend, _Hard, _Inner, _SeaClock; half4 _SeaUp, _SeaLow, _SeaStir;      // (_SeaStir: where somebody swims fast: xyz, how strong)
float4 _SeaBell; half4 _SeaBellLight;      // the Bell: where its middle is, how far its light goes; its color
struct A { float4 p : POSITION; float4 n : NORMAL; half4 c : COLOR; half4 k : TEXCOORD0; half4 g : TEXCOORD1; half4 e : TEXCOORD2; };
struct P { float3 ws; float3 n; half4 light, lamp; float size; };
float3 seaTurn(float4 q, float3 v) { return v + 2 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }
// (in the dry air under the Bell nothing swims: who would come through there isn't seen while it is in there)
float seaOutBell(float3 p) { float3 q = (p - _SeaBell.xyz + float3(0, 0.4, 0)) / float3(13.6, 7.4, 13.6); return smoothstep(1.0, 1.16, length(q)); }
P seaPlace(A i, uint id)
{
    Stand s = _Stands[_Which[(uint)(_First + 0.5) + id]]; float t = _SeaClock, e = s.light.w; float3 v = i.p.xyz, n = i.n.xyz; float w = saturate(i.n.w); P o;
    if ((int)(_Move + 0.5) == 2)           // a lamp jelly: it opens and closes; what hangs under it trails
    {
        float b = sin(t * 1.7 + e * 40), k = 1 + 0.10 * b * (1 - 0.6 * w); v *= seaOutBell(s.at.xyz); v.xz *= k; v.y *= 1 - 0.07 * b; v.x += sin(t * 1.3 + e * 30 - w * 5) * _Bend * w; v.z += cos(t * 1.1 + e * 50 - w * 4) * _Bend * w; v.y += 0.10 * sin(t * 1.7 + e * 40 - 0.9) / s.at.w * 0.6;
    }
    else if ((int)(_Move + 0.5) == 3) v.x += sin(w * 4.2 - t * (7 + 3 * e) + e * 60) * _Bend * w * (0.3 + w);                         // a fish
    else if ((int)(_Move + 0.5) == 5) { v.x += sin(v.y * 7 + t * 2.1) * 0.008; v.z += sin(v.x * 9 + t * 3.3) * _Bend * w * 0.5; }      // the cuttlefish keeps its place, its fringe runs
    else if ((int)(_Move + 0.5) == 6) { float b = sin(t * 0.62); v.xz *= 1 + 0.022 * b * saturate(1 - v.y / 11); v.x += sin(t * 0.55 + w * 4 + v.z) * _Bend * w; v.z += cos(t * 0.47 + w * 5 + v.x) * _Bend * w; }      // the Bell and its long arms
    o.n = seaTurn(s.turn, n); float3 ws = s.at.xyz + seaTurn(s.turn, v * s.at.w);
    if ((int)(_Move + 0.5) == 1 || (int)(_Move + 0.5) == 4)      // what is rooted leans with the swell, more the further from its root
    {
        float a = w * w * _Bend * s.at.w, f = t * 0.55 + ws.x * 0.045 + ws.z * 0.07; float2 d = float2(0.75, 0.35) * sin(f) + float2(-0.35, 0.6) * sin(t * 0.83 + e * 40 + w * 2.6) * 0.55 + float2(0.2, -0.3) * sin(t * 2.3 + e * 90 + w * 7) * 0.12;
        float3 from = ws - _SeaStir.xyz; float near = exp(-dot(from, from) * 0.35) * _SeaStir.w; ws.xz += d * a + normalize(from.xz + 1e-4) * near * min(a * 3, 0.35) * w; ws.y -= dot(d, d) * a * 0.18;
    }
    if ((int)(_Move + 0.5) == 3)      // a shoal goes along: each fish a stretch of its own, coming out of the dark and going into it
    {
        float len = 15 + 9 * e, q = frac(t * (0.030 + 0.016 * e) + e * 7); float3 ahead = seaTurn(s.turn, float3(0, 0, 1)); float small = smoothstep(0, 0.12, q) * smoothstep(1, 0.88, q); float3 mid = s.at.xyz + ahead * ((q - 0.5) * len); small *= seaOutBell(mid); ws = s.at.xyz + seaTurn(s.turn, v * s.at.w * small) + ahead * ((q - 0.5) * len) + float3(0, sin(t * 0.7 + e * 20) * 0.35, 0);
    }
    o.ws = ws; o.light = half4(s.light.rgb, e); o.lamp = s.lamp; o.size = s.at.w; return o;
}
half3 seaOwn(half4 g) { return g.rgb * g.rgb * (g.a * g.a * _Hard); }
// how wide one dot of the picture is so far off
float seaDot(float d) { return d * 2 / (abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y); }
half seaMost(half3 c) { return max(c.r, max(c.g, c.b)); }
// The light a corner has of its own, fit for how far away it is (Shine.cs). A shining spot narrower than a dot or two of the picture would come and go as one moves, and the
// glow round what is bright would make a flash of it: by then its surroundings shine evenly instead, with as much light all together; and what is only a few dots wide
// stays below where that glow begins.
half3 seaShine(half4 own, half4 round_, half wide, float size, float d)
{
    float q = wide * wide * 0.5 * size / max(seaDot(d), 1e-5); half3 g = seaOwn(own), far = seaOwn(round_); g *= lerp(min(1, 0.75 / max(seaMost(g), 1e-3)), 1, smoothstep(2.5, 7, q)); far *= min(1, 0.6 / max(seaMost(far), 1e-3)); return lerp(far, g, smoothstep(1.0, 3.0, q));
}
half3 seaBellOn(float3 ws, half3 n) { float3 d = _SeaBell.xyz - ws; float r2 = max(dot(d, d), 9); half c = saturate(dot(n, d) / sqrt(r2) * 0.7 + 0.3); return _SeaBellLight.rgb * (c / r2); }
#endif
