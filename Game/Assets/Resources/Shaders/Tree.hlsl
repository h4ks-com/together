// Together: the grown trees (World/TreeShapes.cs; Art/overhaul/trees makes them): crowns of painted sprigs, bark laid round the trunk, and the shade
// inside the crown worked out beforehand. For Flora.shader (close by) and TreeBake.shader (their pictures from far off), so that the two are one tree.
#ifndef TG_TREE
#define TG_TREE
TEXTURE2D(_LeafMap); SAMPLER(sampler_LeafMap); TEXTURE2D(_LeafMapN); TEXTURE2D(_BarkMap); SAMPLER(sampler_BarkMap); TEXTURE2D(_BarkMapN);
float4 _Tree;       // x: 1 a grown tree (0: any other thing: nothing here is used), y: how far its leaves keep their own color from tree to tree, z: how deep its bark is, w: how much moss and lichen it may have
half4 _Thru;        // rgb: the color the sun takes going through a leaf, w: how much of it comes through
half4 _Moss;        // rgb: the color of its moss (as light)

// what a corner is (uv.x): 0 bark, .25 other solid things, .5 a painted sprig, 1 a leaf of its own shape
bool tgSprig(float kind) { return _Tree.x > 0.5 && kind > 0.37 && kind < 0.75; }
bool tgBark(float kind) { return _Tree.x > 0.5 && kind < 0.12; }

// The way up a picture on a surface: the directions in the world in which its u and its v grow (without a word about them on the corners).
void tgWays(float3 dx, float3 dy, float2 ux, float2 uy, float3 n, out float3 t, out float3 b)
{
    float3 p = cross(dy, n), q = cross(n, dx); float side = dot(dx, p) < 0 ? -1 : 1; t = (p * ux.x + q * uy.x) * side; b = (p * ux.y + q * uy.y) * side;
    float k = rsqrt(max(max(dot(t, t), dot(b, b)), 1e-20)); t *= k; b *= k;
}

struct Leafage { half3 c; float3 n; half thin; uint parts; };
// A sprig. n: the way its bough's mass faces; dx, dy: how the place changes over a dot; toEye unit.
Leafage tgLeafage(float2 uv, half3 base, float3 n, float3 dx, float3 dy, float3 toEye, half own)
{
    Leafage o; float2 ux = ddx(uv), uy = ddy(uv); half4 s = SAMPLE_TEXTURE2D_GRAD(_LeafMap, sampler_LeafMap, uv, ux, uy); half4 m = SAMPLE_TEXTURE2D_GRAD(_LeafMapN, sampler_LeafMap, uv, ux, uy);
    // (a sprig seen from its edge would be a line: its leaves grow small before that, and are gone)
    float3 flat_ = cross(dy, dx); float edge = abs(dot(flat_, toEye)) * rsqrt(max(dot(flat_, flat_), 1e-20)), a = s.a - 0.5 * (1 - smoothstep(0.14, 0.46, edge)); o.parts = tgInside(a, float2(ddx(s.a), ddy(s.a)));
    // (each leaf turned its own way while one can tell it from the next; further off the bough's mass alone)
    float dots = max(dot(ux, ux), dot(uy, uy)); dots = sqrt(dots) * 1024; float3 t, b; tgWays(dx, dy, ux, uy, n, t, b); float2 turned = (m.rg * 2 - 1) * (0.85 * (1 - smoothstep(3.0, 14.0, dots)));
    o.n = tgUnit(n + t * turned.x + b * turned.y, float3(0, 1, 0)); o.c = base * s.rgb * 2 * (0.93 + 0.14 * own); o.thin = m.b; return o;
}

// Bark: ridges, and what grows on it: lichen in patches, moss at the foot, on what lies level, and on the side the sun never sees.
half3 tgBarkOf(float2 uv, half3 base, inout float3 n, float3 dx, float3 dy, float3 ws, half mossy, half shade)
{
    float2 ux = ddx(uv), uy = ddy(uv); half4 s = SAMPLE_TEXTURE2D_GRAD(_BarkMap, sampler_BarkMap, uv, ux, uy), m = SAMPLE_TEXTURE2D_GRAD(_BarkMapN, sampler_BarkMap, uv, ux, uy);
    float3 t, b; tgWays(dx, dy, ux, uy, n, t, b); float2 slope = (m.rg * 2 - 1) * _Tree.z; half3 c = base * s.rgb * half3(2.05, 2.0, 1.86); half high = m.a;
    float size = max(length(dx), length(dy)), fine = 1 - smoothstep(0.02, 0.09, size);      // (meters to a dot: small stuff goes before it is finer than one)
    half n1 = tg_noise(ws * 1.7), n2 = lerp(0.5, tg_noise(ws * 9.0), fine), north = saturate(n.z * 0.8 + 0.1), up = saturate(n.y * 1.3 - 0.25);
    half lichen = smoothstep(0.50, 0.74, m.b + (n1 - 0.5) * 0.7 + north * 0.10) * _Tree.w * 0.30; c = lerp(c, half3(0.36, 0.38, 0.27) * (0.72 + 0.5 * high), lichen);
    half moss = smoothstep(0.42, 0.72, mossy * 1.05 + (up * 0.42 + north * 0.24) * _Tree.w + (n1 - 0.5) * 0.55 + (n2 - 0.5) * 0.22 + (0.5 - high) * 0.26 - 0.10) * _Tree.w;
    c = lerp(c, _Moss.rgb * (0.62 + 0.55 * n2 + 0.25 * n1), moss * 0.92); n = tgUnit(n - (t * slope.x + b * slope.y) * (1 - 0.65 * moss), n); return c;
}

// The shade inside a crown and under it: deep, and cool; in blossom a light rosy violet
// how white a petal is: 1 without any color, 0 for every leaf
half tgWhite(half3 c) { half most = max(c.r, max(c.g, c.b)); return saturate(1.25 - (most - min(c.r, min(c.g, c.b))) / max(most, 0.001) * 3.4) * smoothstep(0.18, 0.42, most); }
half3 tgInnerShade(half shade) { half s = shade * shade * (1.6 - 0.6 * shade); return lerp(half3(1, 1, 1), lerp(half3(0.32, 0.44, 0.58), half3(0.74, 0.60, 0.86), _Tree.y), s); }

// The sun through leaves. away from the sun the crown is a lamp of its own green: strongest where it is thin and open; and where one looks
// against the sun, more. v: the way one looks; sun: the way to it
half tgGlowing(half3 v, half3 n, half3 sun, half thin, half shade)
{
    half open = 1 - shade; half behind = saturate(0.18 - 0.82 * dot(n, sun)); return thin * open * (1.05 * behind + 2.3 * tgThrough(v, n, sun));
}

// How a sprig nods on its bough, each in its own time: its end goes most. Slow.
float3 tgNod(float own, float tip, float gust)
{
    float t = _Time.y, p = own * 6.2832; return tip * (0.014 + 0.050 * gust) * (1 + 0.7 * _TgBlow) * float3(sin(t * 1.7 + p), 0.8 * sin(t * 2.1 + p * 1.7), cos(t * 1.5 + p * 1.3));
}
#endif
