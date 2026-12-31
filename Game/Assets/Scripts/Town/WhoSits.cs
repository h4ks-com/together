using Together.Avatars;
using Together.Fly;
using Together.Media;
using Together.Net;

namespace Together.Town
{
    /// <summary>The body of whoever has this place on a craft: mine, a friend's, a companion's (null: nobody, or no body to be seen).</summary>
    public static class WhoSits
    {
        public static AvatarBody In(Craft c, int spot)
        {
            var net = NetGame.Instance; if (net == null || spot < 0 || c == null) return null; var me = Radio.LocalPlayer(); if (me != null && me.Aboard == c && me.AboardSpot == spot) return net.MyBody;
            foreach (var o in net.Others) if (o != null && o.aboard == c.key && o.aboardSpot == spot) return o.body; return null;
        }
    }
}
