// The first and the last step of Wonder.shader, which read the depth everything was drawn with (leaves, grass and people too). DOTS: how many places in every
// dot of the picture it holds; there is one pass for each number of them.
#if DOTS > 1
Texture2DMS<float, DOTS> _TgDepth;
#define DEEP(p, s) LinearEyeDepth(_TgDepth.Load(p, s).r, _ZBufferParams)
#else
Texture2D<float> _TgDepth;
#define DEEP(p, s) LinearEyeDepth(_TgDepth.Load(int3(p, 0)).r, _ZBufferParams)
#endif
// the nearest and the furthest of the four by four dots under one of the small picture
float2 deep(Varyings i) : SV_Target
{
    int2 p = (int2)i.positionCS.xy * 4, m = (int2)_AirSize.zw - 1; float2 o = float2(1e9, 0);
    for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) { float z = DEEP(min(p + int2(x, y), m), (x + y) % DOTS); o = float2(min(o.x, z), max(o.y, z)); }
    return min(o, 60000.0);
}

TEXTURE2D(_AirDeepAt); TEXTURE2D(_AirA); TEXTURE2D(_AirB);
// each dot of the picture takes from the four small ones round it what lies at its own distance, so no edge of a leaf or a roof has a rim
float4 lay(Varyings i) : SV_Target
{
    int2 p = (int2)i.positionCS.xy; float4 sum = 0; float all_ = 0, z0 = DEEP(p, 0), z1 = DEEP(p, DOTS - 1); float2 f = (p + 0.5) * 0.25 - 0.5; int2 b = (int2)floor(f), m = (int2)_AirSize.xy - 1; f -= b;
    for (int k = 0; k < 4; k++)
    {
        int2 q = clamp(b + int2(k & 1, k >> 1), 0, m); float2 d = LOAD_TEXTURE2D(_AirDeepAt, q).rg; float w = ((k & 1) ? f.x : 1 - f.x) * ((k >> 1) ? f.y : 1 - f.y), one = max(d.y - d.x, d.x * 0.01 + 0.02);
        float2 z = float2(z0, z1), go = saturate((z - d.x) / one), off = max(max(d.x - z, z - d.y), 0) / (z * 0.14 + 0.3); w *= 0.5 * dot(1 / (1 + off * off * 40), 1) + 1e-4;
        sum += lerp(LOAD_TEXTURE2D(_AirA, q), LOAD_TEXTURE2D(_AirB, q), dot(go, 0.5)) * w; all_ += w;
    }
    sum /= all_;
    UNITY_BRANCH if (_TgWonderSky.y > 0.002) { float z = min(z0, z1); float on = smoothstep(260.0, 1700.0, z) * step(z, _ProjectionParams.z * 0.985); if (on > 0) sum.rgb += tgBow(normalize(rayAt((p + 0.5) / _AirSize.zw))) * (on * _TgWonderSky.y * 0.20 * sum.a); }
    return float4(tgSafe(sum.rgb), saturate(sum.a));
}
