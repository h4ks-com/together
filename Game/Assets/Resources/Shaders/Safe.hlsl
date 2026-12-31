// A color fit to be handed on: never less than nothing, always a number, never brighter than the brightest lamp there is. One bad dot in the picture is a white flash for whoever
// looks at it, as the glow round everything bright spreads it; and it is another dot in the next picture.
#ifndef TG_SAFE
#define TG_SAFE
// A way of length one. Where ways that point apart have been mixed (the middle of a crown seen from afar, a leaf between two masses) hardly any way is left,
// and there is no making one of nothing: normalize would give what is not a number. There it is the other way, given with it. (In whole numbers, not halves:
// the square of a short way is nought in halves long before the way itself is.)
float3 tgUnit(float3 v, float3 els) { float l = dot(v, v); return l > 1e-5 ? v * rsqrt(l) : els; }
half3 tgSafe(half3 c) { return min(max(c, 0.0), 8.0); }
#endif
