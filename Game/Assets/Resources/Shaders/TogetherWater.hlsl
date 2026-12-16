// Water's shared parts: the waves, the rings where something went in, and the net of light on the bottom.
#ifndef TG_WATER
#define TG_WATER
float4 _TgRip[12];      // x, z, when it began, how strong
float _TgWaterTime;

// the slope of small painted ripples at a spot
float2 TgRipples(float2 p, float t)
{
    float2 g = 0;
    float2 q = p + 0.35 * float2(sin(p.y * 0.9 + t * 0.6), cos(p.x * 0.8 - t * 0.5));
    g += float2(0.8, 0.6) * cos(dot(q, float2(0.8, 0.6)) * 3.1 + t * 1.5);
    g += float2(-0.5, 0.87) * cos(dot(q, float2(-0.5, 0.87)) * 4.3 + t * 1.9) * 0.8;
    g += float2(0.97, -0.26) * cos(dot(q, float2(0.97, -0.26)) * 6.7 - t * 2.4) * 0.6;
    g += float2(-0.17, -0.98) * cos(dot(q, float2(-0.17, -0.98)) * 9.1 + t * 2.9) * 0.4;
    return g * 0.35;
}
// rings spreading from where things went in; w: the crest, for a bright line
float3 TgRings(float2 p)
{
    float3 o = 0;
    for (int i = 0; i < 12; i++)
    {
        float4 r = _TgRip[i];
        float age = _TgWaterTime - r.z;
        if (r.w <= 0 || age > 4) continue;
        float2 d = p - r.xy; float l = max(length(d), 1e-3);
        float front = age * 1.7;
        float x = l - front;
        float w = r.w * exp(-x * x * 5.0) * exp(-age * 1.15) / (1 + l * 0.35);
        float c = cos(x * 11.0);
        o.xy += d / l * c * w; o.z += saturate(c) * w;
    }
    return o;
}
// the swell of open water: height, for a wave this big
float TgSwell(float2 p, float t, float amp)
{
    return amp * (sin(dot(p, float2(0.083, 0.041)) + t * 0.7) * 0.5 + sin(dot(p, float2(-0.056, 0.104)) + t * 0.9) * 0.3 + sin(dot(p, float2(0.19, -0.12)) + t * 1.3) * 0.2);
}
// the net of light the ripples throw on the bottom
float TgCaustic(float2 p, float t)
{
    const float TAU = 6.2831853;
    float2 q = fmod(abs(p * 0.62) * TAU, TAU) - 250.0, i = q;
    float c = 1.0;
    for (int n = 0; n < 4; n++)
    {
        float s = t * 0.55 * (1.0 - 3.5 / (n + 1.0));
        i = q + float2(cos(s - i.x) + sin(s + i.y), sin(s - i.y) + cos(s + i.x));
        c += 1.0 / length(float2(q.x / (sin(i.x + s) / 0.005), q.y / (cos(i.y + s) / 0.005)));
    }
    c = 1.17 - pow(c / 4.0, 1.4);
    return saturate(pow(abs(c), 8.0));
}
#endif
