// What a polished floor, a tile or a varnished table shows of the room standing on it (Reflections.shader, World/Reflections.cs).
// Everything is worked out anew for every picture from that picture alone, always the same way: no dice, nothing kept from the
// picture before. Where a look bounced off a surface goes is followed over the picture, against how far away things are.
//
// How smooth a surface is comes in the fourth number of the picture of which way things face (_CameraNormalsTexture, whose
// numbers go from -1 to 1): LESS than nought is smooth (-1: a mirror), nought is dull, and MORE than nought is the mark the ink
// lines go round (Town.shader, InkOutline.shader). A thing is one or the other.
#ifndef TG_REFLECTIONS
#define TG_REFLECTIONS

float _TgGloss;             // how much of all this there is (0: none, and then none of it is drawn)
float4 _ReflSize;           // the picture: its width and height in dots, and one over them
float4 _ReflHalf;           // the small one everything is worked out in: the same (a dot p of it stands for the dot 2p of the big one)
TEXTURE2D(_ReflScene);      // the picture so far, small, with ever smaller copies of itself
TEXTURE2D(_ReflFound);      // what is seen in each dot's surface (times how surely, and how surely; -1: nothing there is smooth)

#define REFL_FAR 300.0      // how far a look is followed, in meters

// ---- from the picture to where things are, seen from the eye (x right, y up, z toward the one who looks: what is ahead has z < 0).
// Only the numbers the things themselves were drawn with are used, so it holds whichever way up the picture is stored.
float2 reflClip(float2 uv)
{
    float2 c = uv * 2.0 - 1.0;
#if UNITY_UV_STARTS_AT_TOP
    c.y = -c.y;
#endif
    return c;
}
float3 reflAt(float2 uv, float eye)
{
    float4x4 m = UNITY_MATRIX_P;
    return float3((reflClip(uv) + float2(m._m02, m._m12)) / float2(m._m00, m._m11) * eye, -eye);
}
float2 reflOn(float3 vs)
{
    float4x4 m = UNITY_MATRIX_P; float w = max(-vs.z, 1e-4);
    float2 c = (float2(m._m00, m._m11) * vs.xy + float2(m._m02, m._m12) * vs.z) / w;
#if UNITY_UV_STARTS_AT_TOP
    c.y = -c.y;
#endif
    return c * 0.5 + 0.5;
}

// how far what stands still is at a dot of the big picture (people are not in this one), and which way it faces and how smooth it is
float reflEye(int2 q) { return LinearEyeDepth(LOAD_TEXTURE2D_X(_CameraDepthTexture, q).r, _ZBufferParams); }
float4 reflFace(int2 q) { return LOAD_TEXTURE2D_X(_CameraNormalsTexture, q); }
float3 reflNormal(float3 ws) { return normalize(mul((float3x3)UNITY_MATRIX_V, ws)); }

// far off a reflection would be finer than the dots: it is gone before that
half reflNear(float eye) { return 1.0 - smoothstep(14.0, 32.0, eye); }
#endif
