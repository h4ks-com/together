// The look on this computer (World/Looks.cs, World/LookRig.cs) as the shaders see it. Every dial is nought in Painted,
// so Painted is drawn exactly as it always was.
#ifndef TG_LOOK_COMMON
#define TG_LOOK_COMMON
// _TgLook:  x more or less wrap of light round a shape, y more or less violet in the shade, z a higher ceiling on bright
//           light, w more or less of the far distance hidden by air
// _TgLook2: x the violet in creases and contact shadows turned grey, y glass and wet stone mirror the real sky, z the real
//           sky lies on the water
// _TgCel:   x light in hard steps (anime cel shading), y the shade turned blue-violet, z the fill light flattened (one
//           flat shade colour instead of a soft roll), w the brushwork in the paint flattened (flat colour fields)
half4 _TgLook, _TgLook2, _TgCel;

// light in hard steps: none, half, full (a sliver of softness, so the steps do not shimmer)
half tgCelSteps(half a) { return smoothstep(0.14, 0.2, a) * 0.5 + smoothstep(0.52, 0.58, a) * 0.5; }

// how much of a light reaches a point: its facing times its shadow, in hard steps and with sharp shadow edges as far as
// the look asks (Painted: facing times shadow, as always)
half tgCelReach(half facing, half shadow)
{
    half s = lerp(shadow, smoothstep(0.3, 0.7, shadow), _TgCel.x);
    return lerp(facing * s, tgCelSteps(facing * s), _TgCel.x);
}

// the fill light's colour: in the anime look the shade is painted blue-violet
half3 tgCelShade() { return lerp(half3(1, 1, 1), half3(0.72, 0.77, 1.1), _TgCel.y); }

// what the painted look tints contact shadow and creases, and the same turned a neutral grey as the look asks
half3 lookShadeTint(half3 painted) { return lerp(painted, dot(painted, half3(0.3333, 0.3333, 0.3333)).xxx, _TgLook2.x); }
#endif
