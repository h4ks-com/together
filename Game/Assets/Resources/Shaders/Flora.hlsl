// Together: what the trees, bushes, rocks and grass of the big land share: the wind, and one shape giving way to the
// next by a fine dither (never two things in one pixel, nothing jumping).
#ifndef TG_FLORA
#define TG_FLORA
float3 _TgFloraEye;                 // where the near trees are counted from (the player's own camera, whoever draws)
float4 _Band;                       // from where to where this shape comes in (x, y) and goes out again (z, w), in metres
float tgDither(float2 px) { return frac(52.9829189 * frac(dot(px, float2(0.06711056, 0.00583715)))); }
// the wind: long gusts going over the land, and the flutter of what is thin
float3 tgWind(float3 ws, float high, float leaf, float seed)
{
    float t = _Time.y, gust = 0.55 + 0.45 * sin(t * 0.55 - dot(ws.xz, float2(0.021, 0.013)) + 2 * sin(dot(ws.xz, float2(0.006, -0.009))));
    float sway = (sin(t * 1.15 + seed * 6.28 - dot(ws.xz, float2(0.05, 0.03))) * 0.6 + 0.5) * gust;
    float3 o = float3(0.86, 0, 0.5) * sway * high;
    o += leaf * gust * float3(sin(t * 3.7 + ws.y * 2.3 + ws.x * 1.7), 0.7 * sin(t * 4.3 + ws.x * 2.1 + ws.z), cos(t * 3.1 + ws.z * 1.9));
    return o;
}
#endif
