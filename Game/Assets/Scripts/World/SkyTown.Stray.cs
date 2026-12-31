using System.Collections.Generic;
using Together.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace Together.World
{
    /// <summary>
    /// Now and then one single sock slips off a washing line in a village, and floats up instead of falling. It keeps a little ahead of whoever
    /// comes after it, waits for whoever falls back, and goes home: to the town in the clouds.
    /// </summary>
    public sealed partial class SkyTown
    {
        const float StrayNear = 75f, StrayPatience = 150f; GameObject _stray; TrailRenderer _strayTrail; Vector3 _strayAt, _strayGo; float _strayNext = 40f, _strayAge, _strayAlone; bool _strayAsked; static List<Vector3> _pegs;
        /// <summary>For the tests: the next one comes at once.</summary>
        public static bool StrayNow;
        /// <summary>For a test that draws nothing: it is under way there too.</summary>
        public static bool TestStray;
        /// <summary>Where one is under way, if one is.</summary>
        public Vector3? Stray => _stray != null ? _strayAt : (Vector3?)null;
        /// <summary>Every washing line of the villages, at the height of its pegs.</summary>
        static List<Vector3> Pegs()
        {
            if (_pegs != null) return _pegs; _pegs = new List<Vector3>(); foreach (var p in TownLays.Props()) if ((p.kind ?? "").StartsWith("shore_washing")) _pegs.Add(new Vector3(-p.x, Ground.Field.At(-p.x, -p.y) + 1.8f, -p.y)); return _pegs;
        }
        void StrayStep(Vector3 me)
        {
            float dt = Mathf.Min(0.1f, Time.deltaTime);
            if (_stray == null)
            {
                if (!StrayNow && (_strayNext -= dt) > 0) return; _strayNext = 15f; Vector3? from = null; float best = StrayNear; foreach (var p in Pegs()) { float d = (p - me).magnitude; if (d > 5f && d < best) { best = d; from = p; } } if (from == null) return;
                if (!StreetBuilder.Known("pick_sock")) { if (_strayAsked) return; _strayAsked = true; var q = Resources.LoadAsync<GameObject>("Catalogue/pick_sock"); q.completed += _ => { if (!StreetBuilder.Known("pick_sock")) StreetBuilder.Keep("pick_sock", q.asset as GameObject); }; _strayNext = 1f; return; }
                var model = StreetBuilder.Prefab("pick_sock"); if (model == null) return; StrayNow = false; _strayNext = Random.Range(420f, 900f); _strayAge = _strayAlone = 0; _strayAt = from.Value; _strayGo = Vector3.zero;
                _stray = new GameObject("a single sock"); _stray.transform.position = _strayAt; var o = Instantiate(model, _stray.transform); o.transform.localPosition = Vector3.zero; o.transform.localScale = model.transform.localScale * 2.4f; foreach (var c in o.GetComponentsInChildren<Collider>()) Destroy(c); foreach (var b in o.GetComponentsInChildren<Rigidbody>()) Destroy(b);
                _strayTrail = _stray.AddComponent<TrailRenderer>(); _strayTrail.sharedMaterial = _strayLine != null ? _strayLine : _strayLine = new Material(Shader.Find("Sprites/Default")) { name = "the sock's way" }; _strayTrail.time = 2.6f; _strayTrail.minVertexDistance = 0.25f; _strayTrail.numCapVertices = 2; _strayTrail.shadowCastingMode = ShadowCastingMode.Off; _strayTrail.widthCurve = new AnimationCurve(new Keyframe(0, 0.07f), new Keyframe(1, 0.0f));
                var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.97f, 0.88f), 0), new GradientColorKey(new Color(1f, 0.80f, 0.72f), 1) }, new[] { new GradientAlphaKey(0.75f, 0), new GradientAlphaKey(0, 1) }); _strayTrail.colorGradient = g;
                Games.Sounds.Play("rustle", _strayAt, 0.3f, 1.5f); UI.Hints.Once("straysock", "One single sock", "It slipped off the washing line over there, and it is falling up. It looks as if it knew where to.", "skytown", 9f); Debug.Log($"[SkyTown] a sock slips off the line at {_strayAt}"); return;
            }
            _strayAge += dt; var goal = At + new Vector3(0, -14f, 0); float far = (me - _strayAt).magnitude, left = (goal - _strayAt).magnitude, t = _strayAge; Vector3 want;
            if (_strayAge < 9f) want = new Vector3(Mathf.Sin(t * 1.4f) * 0.5f, 0.45f + 0.18f * t, Mathf.Cos(t * 1.1f) * 0.5f);      // (off the line, up past the roofs, taking its time)
            else
            {
                // near behind it: it is quick; far behind: it hangs there and turns in the air until one has caught up
                float quick = Mathf.Lerp(27f, 0f, Mathf.InverseLerp(8f, 30f, far)); want = (goal - _strayAt).normalized * quick + new Vector3(Mathf.Sin(t * 0.9f), Mathf.Sin(t * 1.3f) * 0.6f, Mathf.Cos(t * 0.7f)) * 0.9f; _strayAlone = far > 34f ? _strayAlone + dt : 0;
                float floor = Ground.Field.At(_strayAt.x, _strayAt.z) + 9f; if (_strayAt.y < floor) want.y = Mathf.Max(want.y, 5f);
            }
            _strayGo = Vector3.Lerp(_strayGo, want, 1 - Mathf.Exp(-dt * 1.6f)); _strayAt += _strayGo * dt; _stray.transform.SetPositionAndRotation(_strayAt, Quaternion.Euler(Mathf.Sin(t * 2.1f) * 22f, t * 38f, 90f + Mathf.Sin(t * 1.6f) * 24f));
            bool home = left < 34f; if (!home && _strayAlone < StrayPatience && far < 420f) return;
            Debug.Log(home ? "[SkyTown] the sock is home" : $"[SkyTown] nobody came after the sock ({far:0} m, {_strayAge:0} s)"); Destroy(_stray); _stray = null; _strayTrail = null;
        }
        Material _strayLine;
    }
}
