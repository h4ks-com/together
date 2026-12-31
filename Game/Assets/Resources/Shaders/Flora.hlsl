// Together: what the trees, bushes, rocks and grass of the big land share: the wind, and one shape giving way to the
// next by a fine dither (never two things in one pixel, nothing jumping).
#ifndef TG_FLORA
#define TG_FLORA
float3 _TgFloraEye;                 // where the near trees are counted from (the player's own camera, whoever draws)
float4 _Band;                       // from where to where this shape comes in (x, y) and goes out again (z, w), in metres
float tgDither(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }
// Which of a dot's four parts are drawn: those whose number (evenly spread from 0 to 1, a little different from dot to dot) lies from 'from' up to 'to'. Two shapes that share out the numbers
// between them share out every dot, so what is half gone is evenly thin, and not a sieve of whole dots that stays where it is on the screen while the eye moves behind it. (Where a dot has
// one part only it is the first that counts, and it is a sieve again.)
uint tgParts(float2 px, float from, float to)
{
    float d = tgDither(px); uint turn = (uint)(frac(d * 7.31 + 0.37) * 4), parts = 0; [unroll] for (uint k = 0; k < 4; k++) { float q = (((k + turn) & 3) + d) * 0.25; if (q >= from && q < to) parts |= 1u << k; } return parts;
}
// No two trees of a kind are quite the same green: whole groves lean warm or cool, and each tree a little for itself. Always the same for the same tree.
half3 tgLeafTint(float2 foot) { float a = frac(dot(foot, float2(0.7548777, 0.5698403))), g = 0.5 + 0.5 * sin(foot.x * 0.019 + 1.7 * sin(foot.y * 0.013)) * cos(foot.y * 0.017 + 1.3 * sin(foot.x * 0.011)); return lerp(half3(0.80, 0.94, 1.06), half3(1.20, 1.06, 0.74), saturate(g * 0.62 + a * 0.38)); }
// The sun through leaves, seen against it: v the way one looks, n the way the leaf's mass faces. Most at the edge of a crown, where it is thin.
half tgThrough(half3 v, half3 n, half3 sun) { half t = saturate(dot(v, sun) * 0.75 + 0.25), thin = 1 - abs(dot(v, n)); return t * t * t * (0.26 + 0.40 * thin * thin); }
// Which of a dot's four parts lie inside a painted edge (a: how far inside, 0.5 on it): the edge goes through the dot as the edge of a real shape
// does, so leaves are as clean as if each were cut out, and nothing is sifted or crawls. da: how a changes over a dot to the right and down.
uint tgInside(float a, float2 da)
{
    uint parts = 0; const float2 at[4] = { float2(-0.125, -0.375), float2(0.375, -0.125), float2(-0.375, 0.125), float2(0.125, 0.375) };
    [unroll] for (uint k = 0; k < 4; k++) if (a + dot(at[k], da) > 0.5) parts |= 1u << k; return parts;
}
// The sun through a crown from far off (thin: how much its leaves let through there, by its picture)
half tgFarGlow(half3 v, half3 n, half3 sun, half thin) { return thin * (0.55 * saturate(0.18 - 0.82 * dot(n, sun)) + 1.5 * tgThrough(v, n, sun)); }
#include "Assets/Resources/Shaders/Safe.hlsl"
#include "Assets/Resources/Shaders/Wind.hlsl"
#endif
