using Together.Fly;
using Together.Ships;
using UnityEngine;

namespace Together.Player
{
    /// <summary>
    /// The camera at the wheel of a ship. The wish, 2026-12-30: "maybe we should treat the ship as the 'player' and camera that up as usual". So with the camera behind (not through
    /// my own eyes), the ship is what it looks at: from outside, behind her, all of her in the picture. The mouse looks round her, the wheel of the mouse is nearer and further, and
    /// all the way in is my own eyes at the wheel, as everywhere. Behind my head there is no steady room on a deck (the cabins, the masts, the stairs, all of it swaying), and it went
    /// in and out of my eyes and into the cabin.
    /// It never looks for room between her own parts and never slides in to my eyes: over the sea and over the ground it only stays above them, softly. She may lean and dip under it;
    /// it stays level.
    /// </summary>
    public partial class FirstPersonController
    {
        float _shipCam, _shipUp, _shipUpV;
        /// <summary>The camera is out there with the whole ship in its picture.</summary>
        public bool SeesHerShip => ThirdPerson && _shipCam > 0.5f;
        /// <summary>For the test: the camera behind my head at the wheel, as it was.</summary>
        internal static bool HeadViewForTest;
        internal int SlidForTest; bool _slidWas;

        /// <summary>Down out of the air onto a deck: whatever carried me lets go, and I stand there and go with her.</summary>
        internal void LandAboard(Craft c, Vector3 local) { if (Winging) Fold(); if (Soaring) Alight(); _kneel = 0; WalkAboard(c, local); }
        /// <summary>My feet have something under them (on my own legs, not carried).</summary>
        /// <summary>For the tests: through the air in the flying shoes at this speed.</summary>
        internal void SoarForTest(Vector3 v) { if (Aboard != null || Swimming || _kneel > 0) return; if (!Soaring) { StopTumbling(); Soaring = true; } aiFly = true; _soarV = v; }
        internal bool OnSomething => _cc != null && _cc.enabled && _cc.isGrounded;

        void ShipView(Vector3 back)
        {
            if (_camIn != _slidWas) { _slidWas = _camIn; SlidForTest++; }
            var s = Aboard as Ship; if (s == null) { _shipCam = 0; return; } float dt = Time.deltaTime; bool on = AtHelm && !HeadViewForTest;
            _shipCam = Mathf.MoveTowards(_shipCam, on ? 1 : 0, dt / (on ? 1.1f : 0.8f)); if (_shipCam <= 0) { _shipUp = _shipUpV = 0; return; }
            float L = s.plan.length, r = ZoomNow / ZoomUsual, near = Mathf.Min(0.95f, ZoomNearNow / ZoomUsual), far = L * (r < 1 ? Mathf.Lerp(0.68f, 1.2f, Mathf.InverseLerp(near, 1, r)) : Mathf.Lerp(1.2f, 2.1f, Mathf.InverseLerp(1, ZoomFarNow / ZoomUsual, r)));
            float sea = Ship.World_Sea; var p = s.transform.position; var cam = new Vector3(p.x, sea + s.High + s.plan.height * 0.24f, p.z) + back * far;
            // over the swell and over whatever ground is under it or close by
            float ground = sea; if (World.BigLand.There) for (int k = 0; k < 5; k++) ground = Mathf.Max(ground, World.BigLand.At(cam.x + (k == 1 ? 9 : k == 2 ? -9 : 0), cam.z + (k == 3 ? 9 : k == 4 ? -9 : 0)));
            float want = Mathf.Max(0, ground + 3f - cam.y), least = Mathf.Max(0, ground + 1.2f - cam.y); _shipUp = Mathf.Max(least, Mathf.SmoothDamp(_shipUp, want, ref _shipUpV, 0.35f, 1e4f, dt)); cam.y += _shipUp;
            float e = Mathf.SmoothStep(0, 1, _shipCam); head.position = Vector3.Lerp(head.position, cam, e) + Vector3.up * (Mathf.Sin(e * Mathf.PI) * L * 0.12f);      // (out to it, and back to my head, in one slow curve over the deck)
        }
    }
}
