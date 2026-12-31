// Together: what the sky has now and then: a low northern light on some clear nights, slow as breathing, and a rainbow over against the sun
// when a shower has gone by (World/Wonder.cs says when; both come and go over many seconds). One call in the sky, after its stars and clouds and
// before what stands on its horizon: col = tgSkyWonder(col, d). It asks for nothing else, so anything that draws a sky may have it.
// All of it is broad: no edge in it is finer than a good degree of the sky, and nothing in it goes faster than a cloud.
#ifndef TG_SKY_WONDER
#define TG_SKY_WONDER
float4 _TgWonderSky;      // x: how much northern light there is; y: how much rainbow; z: this night's own shape
float4 _TgWonderWay;      // xyz: the way to the sun; w: which way the northern light stands (the angle from +z toward +x)

float tgW1(float x) { float i = floor(x), f = x - i; f = f * f * f * (f * (f * 6 - 15) + 10); return lerp(frac(sin(i * 12.9898 + 4.1) * 43758.5453), frac(sin((i + 1) * 12.9898 + 4.1) * 43758.5453), f); }

// one curtain: its lower hem runs along the sky in slow folds; above it the light goes up and thins out
half3 tgCurtain(float a, float up, float seed, float hem, float t)
{
    float fold = tgW1(a * 1.7 + seed * 7.3 + t * 0.021) + 0.45 * tgW1(a * 4.1 - seed * 3.1 - t * 0.017);
    float low = hem + 0.17 * (fold - 0.72), over = up - low;
    float tall = 0.10 + 0.17 * tgW1(a * 2.3 + seed * 11 - t * 0.013);
    // (long soft rays standing in it, and stretches where there is hardly any)
    float ray = 0.62 + 0.38 * tgW1(a * 9.5 + fold * 2.5 + t * 0.03 + seed * 5), part = smoothstep(0.24, 0.72, tgW1(a * 1.15 + seed * 17 + t * 0.011));
    float body = smoothstep(-0.028, 0.035, over) * exp(-max(over, 0) / tall) * ray * part, h = saturate(over / 0.42);
    half3 c = lerp(half3(0.10, 0.86, 0.60), half3(0.14, 0.55, 0.86), smoothstep(0.05, 0.42, h)); c = lerp(c, half3(0.58, 0.25, 0.86), smoothstep(0.30, 0.95, h));
    return c * body;
}

half3 tgAurora(float3 d)
{
    float s, c; sincos(_TgWonderWay.w, s, c); float f = d.x * s + d.z * c, r = d.x * c - d.z * s, a = atan2(r, f);      // (0 where it stands)
    float side = 1 - smoothstep(0.7, 1.75, abs(a)); if (side <= 0 || d.y <= 0) return 0;
    float t = _Time.y, n = _TgWonderSky.z; half3 o = 0;
    o += tgCurtain(a, d.y, n + 0.13, 0.17, t); o += tgCurtain(a * 1.12 + 0.6, d.y, n + 0.47, 0.27, t * 0.8) * 0.62; o += tgCurtain(a * 0.9 - 0.8, d.y, n + 0.81, 0.36, t * 0.65) * 0.36;
    o += half3(0.05, 0.30, 0.24) * exp(-abs(d.y - 0.14) * 7.5) * 0.5;      // (the glow all of it stands in)
    return o * (side * smoothstep(0.0, 0.13, d.y));
}

// painted bands, violet inside, rose outside. x: 0 to 1 across the bow
half3 tgBands(float x)
{
    half3 c = half3(0.52, 0.30, 0.92) * exp(-pow((x - 0.13) / 0.15, 2)) + half3(0.18, 0.52, 1.00) * exp(-pow((x - 0.33) / 0.14, 2)) + half3(0.26, 0.86, 0.48) * exp(-pow((x - 0.51) / 0.13, 2))
            + half3(1.00, 0.84, 0.26) * exp(-pow((x - 0.68) / 0.12, 2)) + half3(1.00, 0.36, 0.34) * exp(-pow((x - 0.86) / 0.13, 2));
    return c;
}
// what the rainbow adds along a way one looks. (how: how much of it there is there)
half3 tgBow(float3 d)
{
    float q = degrees(acos(clamp(-dot(d, _TgWonderWay.xyz), -0.9999, 0.9999)));
    half3 c = tgBands((q - 39.7) / 3.6) * 0.85 + tgBands((54.6 - q) / 5.2) * 0.20;
    c += half3(0.95, 0.97, 1.0) * (0.07 * (1 - smoothstep(24, 41, q)));      // (the sky inside it is a little lighter)
    return c * smoothstep(-0.12, 0.10, d.y);
}

half3 tgSkyWonder(half3 col, float3 d)
{
    UNITY_BRANCH if (_TgWonderSky.x > 0.002) col += tgAurora(d) * (_TgWonderSky.x * 0.27);
    UNITY_BRANCH if (_TgWonderSky.y > 0.002) col += tgBow(d) * (_TgWonderSky.y * 0.40) * (0.35 + 0.65 * saturate(dot(col, half3(0.3, 0.5, 0.2)) * 1.6));
    return col;
}
#endif
