using Together.Fly;
using Together.Player;
using UnityEngine;

namespace Together.Ships
{
    /// <summary>The boat pool in her stern: the sea stands in it, a gate shuts it, and a small craft lies there and goes along. The gate is worked by the lever beside it, by an
    /// order, and by itself for whoever comes in or goes out with the boat.</summary>
    public partial class Ship
    {
        /// <summary>The gate should be open; how far it is, 0..1.</summary>
        public bool GateOpen; float _gateAt, _gateTill; public float GateAt => _gateAt;
        /// <summary>The small craft that belongs in her pool (also while it is out), or null.</summary>
        public SmallCraft Boat { get; private set; }
        public bool HasPool => plan.well != null && plan.well.min != null && plan.well.inside != null;
        public Vector3 PoolIn => ShipPlan.V(plan.well.inside); public Vector3 PoolOut => ShipPlan.V(plan.well.outside);

        /// <summary>A swan, a speedboat or a waterbike from the builder set down in her pool: it is her small boat then, and nobody's furniture (unless the pool has a boat already).</summary>
        string _put; /// <summary>What the builder has put in her pool, or null.</summary>
        public string PutIn => string.IsNullOrEmpty(state.boat) ? _put : null; static string Floats(string id) => id == SmallCraft.Swan ? id : ShipSmall.Is(id) && SmallCraft.Known(id.Substring(5)) ? id.Substring(5) : null;
        bool Swims(ShipRooms.Line l) => l != null && Floats(l.id) != null && string.IsNullOrEmpty(state.boat) && InWell(l.at) && l.at.z > plan.well.min[2] - 0.5f;
        void PoolMade() { _gateAt = 0; }
        void PoolGone() { if (Boat != null) Destroy(Boat.gameObject); Boat = null; }
        bool InWell(Vector3 l) { if (!HasPool) return false; var a = plan.well.min; var b = plan.well.max; return l.x > a[0] && l.x < b[0] && l.z > a[2] - 4f && l.z < b[2]; }

        string Gate(bool open)
        {
            if (!HasPool) return "She has no boat pool."; if (!open) { if (!GateOpen) return "The pool's gate is shut."; GateOpen = false; _gateTill = 0; return "The pool's gate is closing."; }
            if (GateOpen) return "The pool's gate is open."; if (Flying) return "Not up here: the gate opens on the water."; if (Mathf.Abs(Air.vF) > 3.5f) return "She is going too fast to open the pool. Take in sail first."; GateOpen = true; _gateTill = Time.time + 180; return "The pool's gate is opening.";
        }

        void PoolTick(float dt)
        {
            _gateAt = Mathf.MoveTowards(_gateAt, GateOpen ? 1 : 0, dt * 0.24f); if (!HasPool) return; string kind = Sinking ? null : state.boat; if (string.IsNullOrEmpty(kind)) kind = !Sinking ? _put : null;
            if (Boat != null && Boat.kind != kind) { Destroy(Boat.gameObject); Boat = null; } else if (Boat == null && kind != null && SmallCraft.Known(kind)) Boat = SmallCraft.Make(this, kind);
            if (!Mine || !GateOpen) return; if (Flying || Mathf.Abs(Air.vF) > 4.2f) { GateOpen = false; return; } if (Boat != null && Boat.Between) _gateTill = Time.time + 3; else if (Time.time > _gateTill) { GateOpen = false; _moving = Time.time + 1.5f; }
        }

        // ------------------------------------------------------------------ into the boat from the walkway beside it

        bool BoatHere(FirstPersonController me) => Boat != null && Boat.docked && me.AboardSpot < 0 && FlatFar(me.AboardAt, PoolIn) < 4.2f && Mathf.Abs(me.AboardAt.y - PoolIn.y) < 1.6f && Vector3.Dot((Boat.transform.position + Vector3.up * 0.4f - me.EyePoint).normalized, me.head != null ? me.head.forward : me.transform.forward) > 0.62f;
        static float FlatFar(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        /// <summary>Beside the pool, where one steps out of the boat.</summary>
        public Vector3 PoolSide(Vector3 near) { var b = plan.well.max; float s = near.x < 0 ? -1 : 1; return Floor(new Vector3(s * (b[0] + 0.55f), plan.levels.Find(l => l.id == "crew") is ShipPlan.Level l0 && l0.At(s * (b[0] + 0.75f), PoolIn.z, out float y) ? y : 0.5f, PoolIn.z)); }
    }
}
