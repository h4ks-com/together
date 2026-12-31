using Together.Fireworks;
using UnityEngine;
using UnityEngine.AI;
using Display = Together.Fireworks.Display;

namespace Together.Build
{
    /// <summary>
    /// Fireworks: whoever is free comes out, stands about loosely a good way off from the box, looks up, and now and then says something softly to whoever
    /// is near. Whoever works in the store keeps the store. When it is over their day goes on. (Heads: FireThings.Watch, in every game by itself.)
    /// </summary>
    public partial class Npc
    {
        static readonly string[] SoftWords = { "Ooh.", "Oh, how lovely.", "Look at that one!", "That one's my favorite.", "Aah.", "So pretty.", "Did you see that?", "I could watch this all night.", "Look, look!", "What a sky." };
        Show _show; Vector3? _showAt; float _wordAt; static float _anyWordAt; static int _lastWord = -1;

        /// <summary>Their day waits: they are watching a show, or on the way to one.</summary>
        bool ShowHolds()
        {
            var s = Display.Playing;
            if (s == null || !FireThings.Showing) { if (_show != null) { if (_showAt != null) _lookAfter = null; _show = null; _showAt = null; _routineAt = Time.time + Random.Range(2f, 9f); return true; } return false; }
            if (_show != s) { _show = s; _showAt = null; _wordAt = Time.time + Random.Range(25f, 70f); if (Comes(s)) Spot(); }
            if (_showAt == null) return false; var up = FireThings.SkyPoint; _lookAfter = new Vector3(up.x, _pos.y, up.z);
            if (Display.Into > 6f && Time.time > _wordAt)
            {
                _wordAt = Time.time + Random.Range(45f, 110f);
                if (Time.time - _anyWordAt > 14f && FireThings.InTheSky() != null) { _anyWordAt = Time.time; int w; do w = Random.Range(0, SoftWords.Length); while (w == _lastWord); _lastWord = w; if (_body != null) _body.SetFace("happy", 5f); SayAside(SoftWords[w]); }
            }
            return true;
        }

        /// <summary>Do they come? Not from work, not for a single firework, not from far away; one in ten stays where they are.</summary>
        bool Comes(Show s) => !(_shouldWork && StoreStaff) && !_offStreet && !_atTable && !_goingToEat && !RiteHolds && who.num % 10 != 3 && s.Length > 25f && FlatDistance(_pos, FireThings.ShowAt) < 130f && Mathf.Abs(_pos.y - FireThings.ShowAt.y) < 14f;

        void Spot()
        {
            var c = FireThings.ShowAt; var from = Flat(_pos - c); if (from.sqrMagnitude < 1f) from = Vector3.forward;
            for (int i = 0; i < 9; i++)
            {
                var p = c + Quaternion.Euler(0, Random.Range(-75f, 75f), 0) * from.normalized * Random.Range(12f, 25f); if (!NavMesh.SamplePosition(p, out var hit, 4f, NavMesh.AllAreas) || FlatDistance(hit.position, c) < 9f) continue; bool taken = false;
                foreach (var o in All) if (o != null && o != this && o._showAt != null && FlatDistance(o._showAt.Value, hit.position) < 1.3f) { taken = true; break; }
                if (taken || Physics.Raycast(hit.position + Vector3.up * 2.3f, Vector3.up, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!HandGo(hit.position, FireThings.SkyPoint, false, "to see the fireworks")) continue; _showAt = hit.position; _quietArrival = true; Note($"[Fireworks: \"{_show.name}\". You go out to watch them.]"); return;
            }
        }
    }
}
