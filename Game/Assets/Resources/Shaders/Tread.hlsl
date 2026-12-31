// Together: what is trodden down by whoever walks or flies low, for whatever else grows in the grass (Blossom.shader, Meadow.shader): the same picture and the
// same sums as GrassBlade.hlsl's grTread, so that a flower leans over together with the grass round it. (A file of its own, because a shader may only use a
// texture's own sampler where that texture is read as well, and grTread borrows the one of the grass's roots.)
#ifndef TG_TREAD
#define TG_TREAD
#ifndef TG_GRASS_BLADE
Texture2D _GrTread; float4 _GrTreadAt, _GrFeet;
#endif
SamplerState tread_linear_repeat_sampler;
// which way it is pushed, and how much (its length, 0 to 1)
float2 tgTread(float3 foot)
{
    float2 q = abs(foot.xz - _GrTreadAt.xy); float in_ = _GrTreadAt.w > 0.5 ? saturate((_GrTreadAt.z - max(q.x, q.y)) / 5) : 0;
    float2 t = _GrTread.SampleLevel(tread_linear_repeat_sampler, foot.xz / max(_GrTreadAt.z * 2, 1), 0).xy * in_;
    if (_GrFeet.w > 0.5) { float2 off = foot.xz - _GrFeet.xz; float l = length(off); t += off / max(l, 0.05) * (saturate(1 - l / 0.75) * step(abs(_GrFeet.y - foot.y), 1.0)); }
    return t / max(length(t), 1);
}
#endif
