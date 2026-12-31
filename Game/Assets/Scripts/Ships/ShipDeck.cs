using System.Collections.Generic;
using System.Linq;
using Together.Cooking;
using Together.Fly;
using Together.Net;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>What a fight shows on a ship without anybody telling: the black flag at her foremast (it climbs while it doesn't count yet, and comes down as slowly as it still
    /// counts, so as long as one sees it she may be fired on), and who her crew looks like.</summary>
    public partial class Ship
    {
        GameObject _black; Mesh _cloth; Vector3[] _cv; Transform _clothAt; const int CX = 12, CY = 4; float _clothW, _clothH;
        /// <summary>How far up her black flag hangs, 0 to 1.</summary>
        public float BlackHigh => state.blackFlag ? _flagNow ? 1 : 1 - Mathf.Clamp01(FlagLeft / FlagUp) : _flagNow ? Mathf.Clamp01(FlagLeft / FlagDown) : 0;

        void DeckTick()
        {
            ShipToil.Ensure(); if (_folk != null || state.crew > 0) { FacesTick(); using (Hitches.Took("ship crews")) using (ShipCost.Took(ShipCost.Of.Folk)) (_folk ??= new ShipFolk(this)).Tick(Mathf.Min(Time.deltaTime, 0.05f), _faces); }
            if (!NetGame.Headless && !Town.Town.Blind) FlagShown((Drone.Eye - transform.position).sqrMagnitude);
        }
        void FlagShown(float d)
        {
            float up = BlackHigh; var m = plan.masts.Count > 0 ? plan.masts[0] : null; var fall = m != null && state.fallen.Contains(m.id) ? _falls.Find(q => q.m == m) : null; bool on = up > 0 && m != null && (fall != null && fall.flag != Vector3.zero || !state.fallen.Contains(m.id)) && d < 1600f * 1600f; if (!on) { if (_black != null && _black.activeSelf) _black.SetActive(false); return; }
            if (_black == null) Sew(); if (!_black.activeSelf) _black.SetActive(true); var top = ShipPlan.V(m.top); var foot = ShipPlan.V(m.foot); float deck = Mathf.Lerp(foot.y, top.y, 0.45f); var at = Vector3.Lerp(foot, top, Mathf.InverseLerp(foot.y, top.y, Mathf.Lerp(deck, top.y - _clothH, Mathf.SmoothStep(0, 1, up)))); if (fall != null) _clothAt.position = fall.t.TransformPoint(fall.flag); else _clothAt.localPosition = at;      // (it goes over the side with its mast, never gone from one picture to the next)
            var w = ShipWind.At(transform.position) - Velocity; w.y = 0; if (w.sqrMagnitude > 0.2f) _clothAt.rotation = Quaternion.Slerp(_clothAt.rotation, Quaternion.LookRotation(Vector3.Cross(w.normalized, Vector3.up), Vector3.up), 1 - Mathf.Exp(-Time.deltaTime * 0.8f)); if (d > 260f * 260f) return;
            // (long slow waves that run out along the cloth, bigger toward its free end)
            float t = Time.time * 2.6f; for (int j = 0; j <= CY; j++) for (int i = 0; i <= CX; i++) { float x = i / (float)CX, y = j / (float)CY; _cv[j * (CX + 1) + i] = new Vector3(0.12f + x * _clothW * 0.96f, (y - 0.5f) * _clothH - x * x * 0.16f * _clothH, Mathf.Sin(x * 7f - t + y * 0.7f) * 0.13f * x * _clothW * 0.5f); } _cloth.SetVertices(_cv); _cloth.RecalculateNormals();
        }
        void Sew()
        {
            _clothH = plan.length * 0.045f; _clothW = _clothH * 1.6f; _black = new GameObject("black flag"); _clothAt = _black.transform; _clothAt.SetParent(transform, false); _cv = new Vector3[(CX + 1) * (CY + 1)]; var uv = new Vector2[_cv.Length]; var tri = new List<int>();
            for (int j = 0; j <= CY; j++) for (int i = 0; i <= CX; i++) { int k = j * (CX + 1) + i; uv[k] = new Vector2(i / (float)CX, j / (float)CY); _cv[k] = new Vector3(0.12f + uv[k].x * _clothW, (uv[k].y - 0.5f) * _clothH, 0); if (i < CX && j < CY) tri.AddRange(new[] { k, k + CX + 1, k + 1, k + 1, k + CX + 1, k + CX + 2 }); }
            _cloth = new Mesh { name = "black flag" }; _cloth.MarkDynamic(); _cloth.vertices = _cv; _cloth.uv = uv; _cloth.SetTriangles(tri, 0); _cloth.RecalculateNormals(); _cloth.bounds = new Bounds(new Vector3(_clothW / 2, 0, 0), new Vector3(_clothW * 1.3f, _clothH * 1.5f, _clothW)); _black.AddComponent<MeshFilter>().sharedMesh = _cloth; var r = _black.AddComponent<MeshRenderer>(); r.sharedMaterial = BlackCloth();
        }
        static Material _blackCloth;
        static Material BlackCloth() { if (_blackCloth != null) return _blackCloth; var k = new ShipLook { flag = "skull" }; return _blackCloth = ShipDress.Mat("flag", k); }

        // ------------------------------------------------------------------ her crew (what they do: ShipFolk)
        // (who they look like: the game that decides picks from the looks the street's people have, and says it to the others now and then, news 39)
        internal void FacesForTest(string[] f) { _faces = f; }
        string[] _faces; float _facesNext, _facesTold;
        void FacesTick()
        {
            if (Time.time < _facesNext) return; _facesNext = Time.time + 0.8f; if (!Kitchen.Decides) return; if (state.crew > 0 && Restaurant.Looks.Shown) PickFaces(); if (_faces != null && Time.time > _facesTold) { _facesTold = Time.time + 20f; var f = string.Join("|", _faces); Say(39, key, w => w.Put(f)); }
        }
        void PickFaces()
        {
            var pool = Restaurant.Looks.Pool; if (pool.Count == 0) { if (_faces == null) Restaurant.Looks.Choose(); return; } if (_faces != null) return; int h = 17; foreach (char c in key) h = h * 31 + c; _faces = new string[ShipFolk.Most]; for (int i = 0; i < _faces.Length; i++) _faces[i] = pool[(int)(((uint)h + (uint)i * 5u) % (uint)pool.Count)];
        }
        internal static void DeckEars() { Ears[39] = (from, k, r) => { var f = r.GetString(); if (Kitchen.Decides) return; var s = Of(k); if (s != null && !string.IsNullOrEmpty(f)) s._faces = f.Split('|').Take(ShipFolk.Most).ToArray(); }; }
        void DeckGone() { if (_cloth != null) Destroy(_cloth); _folk?.Away(); _folk = null; }
    }
}
