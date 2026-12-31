// Build mode in a home that is no building with a plan (a shell under the sea, a house in the clouds): what is between the camera and the room,
// from a hand's breadth over its floor upward, is not drawn (Build/BuildMode.Open.cs).
#ifndef TG_OPEN_HOME
#define TG_OPEN_HOME
float4 _TgOpen, _TgOpenTo;      // the middle of the room and how far round the line to the camera it opens (0: not at all); the way to the camera, and the height below which all stays
void tgOpen(float3 ws)
{
    if (_TgOpen.w <= 0) return; float3 d = ws - _TgOpen.xyz; float t = dot(d, _TgOpenTo.xyz); if (t > 0 && ws.y > _TgOpenTo.w && dot(d, d) - t * t < _TgOpen.w * _TgOpen.w) discard;
}
#endif
