// Together: the brush a far meadow is painted with, the same for its blades (GrassBlade.hlsl) and for the ground beyond them (GrassFar.hlsl).
// Needs tn2 (TownLight.hlsl, or GrassBlade.hlsl's own).
#ifndef TG_GRASS_STROKE
#define TG_GRASS_STROKE
// the brushwork of it: strokes that lie the way the wind goes, long and thin, finer and finer ones the nearer one is; each is gone before it is finer
// than a dot of the picture. away: how far off; down: how steep one looks
half3 grStrokes(float2 xz, float away, half down)
{
    float2 q = float2(dot(xz, float2(0.8645, 0.5026)), dot(xz, float2(-0.5026, 0.8645))); q.y += 3.0 * tn2(xz * 0.021); float dot_ = away * 0.0009 / max(down, 0.06); half s = (tn2(q * float2(0.0095, 0.030) + 53) - 0.5) * 0.34;      // (and very broad ones that carry on to the last meadow)
    s += (tn2(q * float2(0.030, 0.085)) - 0.5) * 0.30 * saturate(1.6 - dot_ * 0.22); s += (tn2(q * float2(0.12, 0.31) + 17) - 0.5) * 0.42 * saturate(1.6 - dot_ * 0.85);
    s += (tn2(xz * 0.62 + 71) - 0.5) * 0.26 * saturate(1.6 - dot_ * 2.4);      // (tussocks)
    s += (tn2(q * float2(0.45, 1.10) + 5) - 0.5) * 0.46 * saturate(1.6 - dot_ * 3.0); s += (tn2(q * float2(1.9, 3.1) + 31) - 0.5) * 0.30 * saturate(1.6 - dot_ * 8.5);
    return 1 + s * half3(1.18, 1.0, 0.72);      // (the lit ones a little warmer, the deep ones cooler)
}

// (a drift of flowers from afar is no round patch: it goes with the brush)
half grDrift(half3 stroke) { return smoothstep(0.90, 1.16, stroke.g); }
#endif
