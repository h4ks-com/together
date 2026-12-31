// Together: what the shade of a grown tree needs to know of its sprigs (Flora.shader's ShadowCaster): their outline. The rest is in Tree.hlsl.
#ifndef TG_TREECUT
#define TG_TREECUT
TEXTURE2D(_LeafMap); SAMPLER(sampler_LeafMap); float4 _Tree;
bool tgCutOut(float kind) { return _Tree.x > 0.5 && kind > 0.37 && kind < 0.75; }
#endif
