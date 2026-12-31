// Together: how a meadow looks from further off than its blades can be told apart. One sum for both: the blades themselves draw toward it
// with distance (Grass.shader), and the ground between and beyond them is painted by it (TownGround.shader), so there is no line where the
// one gives way to the other. What grows where, how thick, in what colors, and which flowers stand among it are pictures of the land round
// about, made by World/Grass.cs: one to three hundred meters, a wider and coarser one to two kilometers.
// Include TownLight.hlsl and Wind.hlsl before it. (No clock in here and nothing quick: what moves is the gusts, and they are broad.)
#ifndef TG_GRASS_FAR
#define TG_GRASS_FAR
#include "GrassStroke.hlsl"
TEXTURE2D(_GrRootW); TEXTURE2D(_GrTipW); TEXTURE2D(_GrBloomW); TEXTURE2D(_GrRootL); TEXTURE2D(_GrTipL); TEXTURE2D(_GrBloomL); TEXTURE2D(_GrRootF); TEXTURE2D(_GrTipF); TEXTURE2D(_GrBloomF); SAMPLER(sampler_GrRootW);
float4 _GrAtW, _GrAtF, _GrAtL;      // a picture's middle (x, z), how far it is good for from there (m), is it there
float4 _GrStand;            // x: how much of the blades stands just now (0 to 1), y: how far the ground lies deep under them (m), z: how high the eye is over the ground
static const float GrCellW = 2, GrSizeW = 320, GrCellF = 4, GrSizeF = 320, GrCellL = 16, GrSizeL = 256;

struct GrHere { half3 tip; half thick, tall, known; half4 bloom; };      // the color the blades go to, how thick and how tall (1: a meter and a half) they stand, is it known at all; the flowers' color and their share
GrHere grHere(float2 xz)
{
    GrHere h; h.tip = 0; h.thick = h.tall = h.known = 0; h.bloom = 0; float2 q = abs(xz - _GrAtW.xy); float w = _GrAtW.w > 0 ? saturate((_GrAtW.z - max(q.x, q.y)) / 40) : 0; w = w * w * (3 - 2 * w) * _GrAtW.w;
    q = abs(xz - _GrAtL.xy); float l = _GrAtL.w > 0 ? saturate((_GrAtL.z - max(q.x, q.y)) / 300) * _GrAtL.w : 0; half4 a = 0, b = 0, c = 0;
    q = abs(xz - _GrAtF.xy); float f = _GrAtF.w > 0 ? saturate((_GrAtF.z - max(q.x, q.y)) / 60) : 0; f = f * f * (3 - 2 * f) * _GrAtF.w * (1 - w); l *= 1 - w - f;
    UNITY_BRANCH if (w > 0) { float2 uv = (xz / GrCellW + 0.5) / GrSizeW; a = SAMPLE_TEXTURE2D_LOD(_GrRootW, sampler_GrRootW, uv, 0) * w; b = SAMPLE_TEXTURE2D_LOD(_GrTipW, sampler_GrRootW, uv, 0) * w; c = SAMPLE_TEXTURE2D_LOD(_GrBloomW, sampler_GrRootW, uv, 0) * w; }
    UNITY_BRANCH if (f > 0) { float2 uv = (xz / GrCellF + 0.5) / GrSizeF; a += SAMPLE_TEXTURE2D_LOD(_GrRootF, sampler_GrRootW, uv, 0) * f; b += SAMPLE_TEXTURE2D_LOD(_GrTipF, sampler_GrRootW, uv, 0) * f; c += SAMPLE_TEXTURE2D_LOD(_GrBloomF, sampler_GrRootW, uv, 0) * f; }
    UNITY_BRANCH if (l > 0) { float2 uv = (xz / GrCellL + 0.5) / GrSizeL; a += SAMPLE_TEXTURE2D_LOD(_GrRootL, sampler_GrRootW, uv, 0) * l; b += SAMPLE_TEXTURE2D_LOD(_GrTipL, sampler_GrRootW, uv, 0) * l; c += SAMPLE_TEXTURE2D_LOD(_GrBloomL, sampler_GrRootW, uv, 0) * l; }
    h.known = w + f + l; float k = 1 / max(h.known, 1e-3); h.thick = a.a * k; h.tip = b.rgb * k; h.tall = b.a * k; h.bloom = c * k; return h;
}

// how far a thing at this distance has gone over into the quiet whole (0: every blade for itself, 1: one meadow)
half grFar(float d) { return smoothstep(14, 165, d); }

// how much of a tuft's own shape is still to be seen from there: its foot in shade, its top in the light (0: it is lower than a dot or two of the picture, and the paint is all there is)
half grBody(float tall, float away) { return smoothstep(1.0, 4.0, tall * abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y * 0.5 / max(away, 1)); }

// from far off and from the air: grass stands in cushions, these lighter, those deeper, always the same ones in the same places; each size of them is gone before it is finer than some dots
half grTufts(float2 xz, float tall, float away)
{
    float dots = abs(UNITY_MATRIX_P._m11) * _ScaledScreenParams.y * 0.5 / max(away, 1), k = smoothstep(18, 46, away) * saturate(0.62 + tall * 1.2);
    return max(0.55, 1 + k * ((tn2(xz * 2.7 + 5) - 0.5) * 1.05 * smoothstep(1.6, 4, dots * 0.37) + (tn2(xz * 1.15 + 3) - 0.5) * 0.95 * smoothstep(2.5, 6, dots * 0.87) + (tn2(xz * 0.41 + 17) - 0.5) * 0.62 * smoothstep(2.5, 6, dots * 2.4)));
}

// the light on grass: soft all round, as light is in what is thin and stands close, so that no hard edge of shade lies over rolling meadows; and the
// violet of the evening is let through it greener than it came
half3 grFill(half3 n) { half3 f = townFill(n); return lerp(f, dot(f, half3(0.30, 0.45, 0.25)) * half3(0.90, 1.08, 1.02), 0.42); }
half3 grSun(half3 n, half3 to, half3 sun, half shadow) { half f = saturate((dot(n, to) + 0.32) / 1.32); return sun * (smoothstep(0.02, 0.66, f) * lerp(shadow, smoothstep(0.3, 0.7, shadow), _TgCel.x)); }

// the meadow's own color as a whole: mostly its tips, a little of its depth, more of that the steeper one looks down; and its flowers
half3 grMean(half3 soil, half3 tip, half4 bloom, half down) { half3 m = lerp(tip, soil * half3(0.40, 0.58, 0.66), 0.16 + 0.16 * down); return lerp(m, bloom.rgb, bloom.a * 0.34); }
// under the moon the greens go silver-blue, as they do for the eye; the brightness of the horizon says how much of a night it is
half grMoonlit() { return 1 - smoothstep(0.14, 0.36, _TgAirNear.w); }
// and by a low sun they go over into rose
half grLate(half3 to) { return (1 - smoothstep(0.06, 0.26, to.y)) * (1 - grMoonlit()); }
half3 grHour(half3 c, half3 to)
{
    half late = grLate(to) * saturate(0.25 + 2.2 * (c.g - max(c.r, c.b)) / max(c.g, 0.02)); c = lerp(c, dot(c, half3(0.28, 0.52, 0.20)) * half3(1.62, 1.12, 1.30), late * 0.10);
    c *= lerp(half3(1, 1, 1), lerp(half3(0.34, 1.10, 1.25), half3(0.70, 1.06, 1.08), smoothstep(0.10, 0.30, to.y)), (1 - smoothstep(0.45, 0.80, to.y)) * saturate(2.6 * (c.g - max(c.r, c.b)) / max(c.g, 0.02)) * (1 - grMoonlit()));      // (a golden sun makes olive of green; the eye does not see it so)
    return lerp(c, dot(c, half3(0.28, 0.52, 0.20)) * half3(1.24, 1.58, 2.00), 0.66 * grMoonlit());
}

// a gust as it is seen: the ridge of the wave that rolls with it, near by broad rolls inside it (some ten meters from one to the next, going with the wind); from far off only the slow wide gusts
half grWave(float2 xz, half gust, float away)
{
    half roll = SAMPLE_TEXTURE2D_LOD(_TgGust, sampler_TgGust, xz / 74.5 - _TgGustAt.zw * 2, 0).y; return gust * lerp(1, 0.55 + 0.75 * roll, 1 - smoothstep(70, 240, away));
}

// the silk of it: the light that runs along leaning blades toward the eye, wide and soft, and the sky's own along their backs. It goes by how
// the whole meadow leans there, never by one blade, so that it lies over it as broad bands which the wind moves along. n: the land's own way;
// v: toward the eyes; to, sun: the way to the sun and its light there (shadow and all)
half3 grSilk(half3 c, half3 n, half3 v, half3 to, half3 sun, half wave)
{
    half crest = smoothstep(0.30, 1.0, wave) * wave;      // (only where the wave stands high: between the waves the green is its own)
    half3 t = normalize(n + TgWindWay * (0.12 + 1.15 * wave)); half a = dot(t, to), b = dot(t, v), s = saturate(sqrt(saturate((1 - a * a) * (1 - b * b))) - a * b); s *= s; s *= s * s;
    half graze = 1 - saturate(abs(dot(n, v))); graze *= graze; graze *= graze; half dim = 1 + 4.0 * saturate(1 - max(sun.r, sun.b) * 1.8) + 1.1 * saturate(1 - to.y * 3.2);      // (by the moon the eyes are wide open for it: silver)
   
    half late = grLate(to);      // (and a low sun lays rose on the waves)
    return sun * late * half3(0.36, 0.20, 0.46) * (wave * (0.10 + 0.16 * graze)) + sun * dim * (lerp(half3(1, 1, 1) * 0.42, c * 1.5, 0.35) * (s * (0.02 + 0.58 * crest))) + lerp((half3)_TgAirFar.rgb, _TgAirNear.rgb, 0.7) * ((0.10 + 0.90 * graze) * (0.004 + 0.150 * crest));
}

// the sun through the blades, seen against it: a low sun makes a meadow glow gold-green
half grThrough(half3 v, half3 to) { half t = saturate(0.30 - dot(v, to) * 0.70); t *= t; return t * t * (1.9 - 1.5 * saturate(to.y)); }
static const half3 GrThrough = half3(1.14, 1.12, 0.92);

// the whole meadow in its light. m: grMean; light: what falls on level grass there (fill and sun); sun: the sun's color times its shadow
half3 grMeadow(half3 m, half3 light, half3 n, half3 v, half3 to, half3 sun, half wave)
{
    m = lerp(m, m * half3(1.42, 1.24, 1.02) + half3(0.014, 0.020, 0), wave); half crest = smoothstep(0.42, 0.95, wave); return m * light * (0.80 + 0.26 * wave) + m * half3(0.98, 1.04, 0.92) * sun * (0.20 * crest) + m * GrThrough * sun * (grThrough(v, to) * 0.62) + grSilk(m, n, v, to, sun, wave);
}

// ---- for the ground. How much of a spot is meadow (0 to 1). open_: how much of it nothing is laid on (no paving, road, sand, rock)
half grOver(GrHere h, half open_) { return smoothstep(0.06, 0.55, h.thick) * open_ * h.known; }
// the ground's color before its light: deep and cool under blades that stand; under a shorn lawn the lawn's own green
half3 grUnder(half3 col, half over, GrHere h, float away) { half green = saturate(3.0 * (col.g - max(col.r, col.b)) / max(col.g, 0.02)); col = lerp(col, grHour(col, _MainLightPosition.xyz), green);      // (what is green goes with the hour, whether blades stand on it or not)
    half shorn = smoothstep(0.04, 0.16, h.tall), near = _GrStand.x * (1 - smoothstep(_GrStand.y * 0.10, _GrStand.y * 0.62, away)); return lerp(col, lerp(grHour(lerp(col, h.tip, 0.8), _MainLightPosition.xyz) * half3(0.42, 0.58, 0.52), col * half3(0.080, 0.150, 0.185), shorn), over * over * near); }
// and what is seen of it in the end. lit: that color in its light; col: the ground's own color; light: its light; sun, shadow: the sun's color, and how much of it gets there. Close by it is what lies between the blades, further off the meadow itself
half3 grGround(half3 lit, half3 col, half3 light, GrHere h, half over, float3 ws, half3 n, half3 to, half3 sun, half shadow, float away)
{
    half far = max(grFar(away * 1.25), 1 - _GrStand.x), k = over * far; if (k > 0.004)
    {
    half3 v = (half3)((_WorldSpaceCameraPos - ws) / max(away, 0.01));
    half wave = grWave(ws.xz, tgGust(ws.xz), away) * (1 - smoothstep(900, 2200, away)) + 0.35 * smoothstep(900, 2200, away);
    half3 stroke = grStrokes(ws.xz, away, abs(v.y)); k = far * saturate(over + (stroke.g - 1) * 5 * over * (1 - over)); half3 ours = townCeiling(grFill(n) + grSun(n, to, sun, shadow) + tgFire(ws, n)), lamps = max(0, light - townCeiling(townFill(n) + sun * shadow) - 0.25);      // (a lamp on the ground is a lamp on the meadow)
    lit = lerp(lit, grMeadow(grHour(grMean(col, h.tip, half4(h.bloom.rgb, h.bloom.a * grDrift(stroke)), abs(v.y)) * stroke, to), ours + lamps, n, v, to, sun * shadow, wave) * (1 - 0.20 * grBody(h.tall * 1.2, away) * _GrStand.x) * grTufts(ws.xz, h.tall, away), k);
    }
    return lit;
}
#endif
