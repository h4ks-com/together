// How far away what one sees is, from the depth the things themselves were drawn with (leaves, grass and people too, which the depth picture made before them, _CameraDepthTexture,
// doesn't hold). DOTS: how many places in every dot of the picture it holds; the nearest of them counts. For Calm.shader, one pass for each number of them.
#if DOTS > 1
Texture2DMS<float, DOTS> _TgDepth;
#else
Texture2D<float> _TgDepth;
#endif
float4 _TgDepthSize;      // its size in dots, and how many of them (across) to one dot of what is made here
float4 _TgDepthPart;      // which part of it: from which dot, how many dots
#if UNITY_REVERSED_Z
#define NEARER(a, b) max(a, b)
#else
#define NEARER(a, b) min(a, b)
#endif
float depthAt(int2 p)
{
    p = clamp(p, 0, (int2)_TgDepthSize.xy - 1);
#if DOTS > 1
    float r = _TgDepth.Load(p, 0).r; [unroll] for (int s = 1; s < DOTS; s++) { float q = _TgDepth.Load(p, s).r; r = NEARER(r, q); } return r;
#else
    return _TgDepth.Load(int3(p, 0)).r;
#endif
}
float4 frag(Varyings i) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); int2 p = (int2)floor(_TgDepthPart.xy + i.texcoord * _TgDepthPart.zw); float r = depthAt(p);
    if (_TgDepthSize.z > 1.5) { r = NEARER(r, depthAt(p + int2(1, 0))); r = NEARER(r, depthAt(p + int2(0, 1))); r = NEARER(r, depthAt(p + int2(1, 1))); }
    return LinearEyeDepth(r, _ZBufferParams);
}
