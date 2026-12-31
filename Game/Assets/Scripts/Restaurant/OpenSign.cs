using System.Linq;
using Together.Build;
using Together.Cooking;
using Together.Net;
using Together.Player;
using UnityEngine;

namespace Together.Restaurant
{
    /// <summary>
    /// The Open sign: a painted board hanging in a little wooden frame, with two plaques hanging under it, Rush and
    /// Relaxed. Point at a plaque and press E to open for that kind of shift; point at the board while open to close.
    /// Its lettering is written on it by the game, on both faces, so it shows the time left in a rush.
    /// </summary>
    public class OpenSign : MonoBehaviour, IUsable, IWorded
    {
        Placed _p;
        Vector3 _board = new Vector3(0, 1.1f, 0), _rush = new Vector3(-0.16f, 0.8f, 0), _relaxed = new Vector3(0.16f, 0.8f, 0);
        float _faceZ = 0.02f;
        TextMesh[] _boardWords = new TextMesh[2], _boardSmall = new TextMesh[2];
        float _redrawAt;

        void Start()
        {
            _p = GetComponent<Placed>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                var l = transform.InverseTransformPoint(t.position);
                if (t.name.EndsWith("__at_board")) { _board = l; _faceZ = Mathf.Abs(l.z); }
                else if (t.name.EndsWith("__at_rush")) _rush = l;
                else if (t.name.EndsWith("__at_relaxed")) _relaxed = l;
            }
            if (NetGame.Headless || Application.isBatchMode) return;
            // both faces: the street sees one, the dining room the other
            float plaqueZ = Mathf.Max(Mathf.Abs(_rush.z), 0.006f);
            for (int side = 0; side < 2; side++)
            {
                float s = side == 0 ? 1f : -1f;
                // (a TextMesh is read from its -z side: each face's words look out of that face)
                var facing = Quaternion.LookRotation(-s * transform.forward, transform.up);
                Vector3 W(Vector3 l, float z) => transform.TransformPoint(new Vector3(l.x, l.y, s * (z + 0.004f)));
                _boardWords[side] = Supermarket.Words(transform, "CLOSED", W(_board + Vector3.up * 0.035f, _faceZ), facing, 0.11f, new Color(0.98f, 0.93f, 0.82f), "Board words");
                _boardSmall[side] = Supermarket.Words(transform, "", W(_board - Vector3.up * 0.09f, _faceZ), facing, 0.045f, new Color(0.98f, 0.86f, 0.62f), "Board clock");
                Supermarket.Words(transform, "Rush", W(_rush, plaqueZ), facing, 0.05f, new Color(0.32f, 0.2f, 0.14f), "Rush words");
                Supermarket.Words(transform, "Relaxed", W(_relaxed, plaqueZ), facing, 0.042f, new Color(0.32f, 0.2f, 0.14f), "Relaxed words");
            }
        }

        bool Mine => _p != null && Restaurants.OpenSign == _p.key;

        void Update()
        {
            using var tookHere = Hitches.Took("restaurants");
            if (_boardWords[0] == null || Time.time < _redrawAt) return;
            _redrawAt = Time.time + 0.5f;
            string big, small;
            if (Mine)
            {
                var v = Restaurants.View;
                bool closing = (bool?)v["closing"] ?? false;
                float left = (float?)v["left"] ?? -1;
                big = closing ? "CLOSING" : "OPEN";
                small = (string)v["mode"] == Shift.Rush ? (closing ? "last orders" : $"rush  {Mathf.FloorToInt(left / 60f)}:{Mathf.FloorToInt(left % 60f):00}") : (closing ? "last orders" : "come in, take a seat");
            }
            else { big = "CLOSED"; small = "sorry!"; }
            for (int i = 0; i < 2; i++) { _boardWords[i].text = big; _boardSmall[i].text = small; }
        }

        enum Part { Board, Rush, Relaxed }

        Part Pointed(FirstPersonController me)
        {
            if (me == null || !me.LookingAt(out var hit)) return Part.Board;
            var l = transform.InverseTransformPoint(hit.point);
            float r = Flat(l - _rush), x = Flat(l - _relaxed);
            if (l.y > (_board.y + _rush.y) / 2f) return Part.Board;
            return r < x ? Part.Rush : Part.Relaxed;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.y).magnitude;

        public string Word(FirstPersonController me)
        {
            var part = Pointed(me);
            if (Mine)
            {
                if ((bool?)Restaurants.View["closing"] ?? false) return "Closing: the last customers are finishing";
                return part == Part.Board ? "Close up (those eating finish first, then the money is shared)" : "Open already: point at the board to close";
            }
            if (Restaurants.Open) return "Another restaurant is open: close that one first";
            return part == Part.Rush ? $"Open for a rush ({Mathf.RoundToInt(Restaurants.RushLength / 60f)} minutes, busy, tips for streaks)"
                : part == Part.Relaxed ? "Open, relaxed (real cooking pace, until you close)"
                : "Point at Rush or Relaxed below to open";
        }

        public void Use(FirstPersonController by)
        {
            if (_p == null) return;
            var part = Pointed(by);
            if (Mine) { if (part == Part.Board) Restaurants.Ask("close", null, _p.key); return; }
            if (part == Part.Board) { Together.Games.GamesHub.Hint("Point at Rush or Relaxed, under the board, to open.", 4f); return; }
            Restaurants.Ask("open", part == Part.Rush ? Shift.Rush : Shift.Relaxed, _p.key);
            Together.Games.Sounds.Play("tap", transform.position + Vector3.up, 0.5f);
        }
    }

    /// <summary>The name board over a restaurant's door: its name, written on by the game.</summary>
    public class Fascia : MonoBehaviour
    {
        TextMesh _words;
        Vector3 _at = new Vector3(0, 0.2f, 0.06f);
        float _at2;

        void Start()
        {
            if (NetGame.Headless || Application.isBatchMode) { enabled = false; return; }
            foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name.EndsWith("__at_words")) _at = transform.InverseTransformPoint(t.position);
            float front = _at.z < 0 ? -1f : 1f;      // (the model's front: the side its words mark is on)
            _words = Supermarket.Words(transform, "", transform.TransformPoint(new Vector3(_at.x, _at.y, _at.z + front * 0.004f)), Quaternion.LookRotation(-front * transform.forward, transform.up), 0.2f, new Color(0.98f, 0.9f, 0.7f), "Name");
        }

        void Update()
        {
            using var tookHere = Hitches.Took("restaurants");
            if (Time.time < _at2) return;
            _at2 = Time.time + 3f;
            var plot = Street.PlotAt(PlanDoc.Plan(transform.position));
            _words.text = plot != null && !plot.shop ? plot.name : "";
        }
    }
}
