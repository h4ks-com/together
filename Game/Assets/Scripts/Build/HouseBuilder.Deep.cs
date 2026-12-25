using System.Collections.Generic;
using UnityEngine;

namespace Together.Build
{
    /// <summary>The underground stations' lifts: the house lifts' own works (Lift.cs) in the line's own car and gates.</summary>
    public static partial class HouseBuilder
    {
        public static LiftCar DeepLift(Transform root, PlanDoc.Lift l, LiftSpec spec, List<PlanDoc.Storey> served, GameObject model, LiftDoors[] hall)
        {
            var go = new GameObject("lift"); go.transform.SetParent(root, false); var car = new GameObject("Lift_car").transform; car.SetParent(go.transform, false); car.localPosition = PlanDoc.World(l.x, l.y, served[0].z);
            float half = spec.inner / 2 + spec.carWall, H = spec.height; var own = new LiftDoors(); var buttons = new List<LiftButton>();
            // its floor, walls and roof (thicker than they look: nobody falls through on the way)
            Solid(car.gameObject, new Vector3(0, -0.1f, 0), new Vector3(half * 2, 0.2f, half * 2)); Solid(car.gameObject, new Vector3(0, H + 0.1f, 0), new Vector3(half * 2, 0.2f, half * 2));
            foreach (float s in new[] { -1f, 1f }) Solid(car.gameObject, new Vector3(0, H / 2, s * (half + 0.02f)), new Vector3(half * 2, H, 0.08f)); Solid(car.gameObject, new Vector3(-half - 0.02f, H / 2, 0), new Vector3(0.08f, H, half * 2));      // (its door is at its +x here: toward the platform)
            var steel = Mat("metal_lift_steel", "B9BFC7"); var dark = Mat("metal_lift_dark", "3A3C42"); var brass = Mat("metal_lift_brass", "C9A35A");
            if (model != null)
            {
                var g = Object.Instantiate(model, car); g.name = "deep_lift_car"; g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity; foreach (var c in g.GetComponentsInChildren<Collider>()) { c.enabled = false; Object.Destroy(c); }
                foreach (var f in g.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) Flush.Layers(f.sharedMesh, f.transform.lossyScale);
                foreach (var t in g.GetComponentsInChildren<Transform>(true))
                {
                    if ((t.name.Contains("gate_a") || t.name.Contains("gate_b")) && t.GetComponentInChildren<Renderer>() != null) DeepGate(own, t);
                    else if (t.name.Contains("__at_button")) { bool up = t.name.Contains("button1"); var b = Button(t, car.TransformDirection(Inward(car.InverseTransformPoint(t.position))), steel, dark, brass); b.action = LiftButton.Act.Go; b.stop = up ? 1 : 0; buttons.Add(b); }
                    else if (t.name.Contains("__at_lamp")) { var lamp = new GameObject("Lift_car_light").AddComponent<Light>(); lamp.transform.SetParent(t, false); lamp.transform.position = t.position + Vector3.down * 0.15f; lamp.type = LightType.Point; lamp.range = 3.4f; lamp.intensity = 1.1f; lamp.color = new Color(1f, 0.86f, 0.64f); lamp.shadows = LightShadows.None; }
                }
            }
            var lift = go.AddComponent<LiftCar>(); lift.Setup(null, l, spec, served, car, hall, new Dictionary<char, LiftDoors> { ['W'] = own }, buttons, new List<LiftDisplay>()); return lift;
        }
        // which way a button on one of the car's walls looks: into the car
        static Vector3 Inward(Vector3 at) => Mathf.Abs(at.z) > Mathf.Abs(at.x) ? new Vector3(0, 0, -Mathf.Sign(at.z)) : new Vector3(-Mathf.Sign(at.x), 0, 0);
        static LiftButton Button(Transform at, Vector3 faces, Material steel, Material dark, Material brass)
        {
            var hold = new GameObject("Lift_call").transform; hold.SetParent(at, false); hold.SetPositionAndRotation(at.position, Quaternion.LookRotation(faces, Vector3.up)); return MakeButton("cage", hold, Vector3.zero, 0.03f, "", steel, dark, brass, false);
        }
        /// <summary>A lift's call button at a mark on the wall by its door.</summary>
        public static void DeepCall(LiftCar lift, Transform at, Vector3 faces, int stop)
        {
            if (lift == null) return; var b = Button(at, faces, Mat("metal_lift_steel", "B9BFC7"), Mat("metal_lift_dark", "3A3C42"), Mat("metal_lift_brass", "C9A35A")); b.action = LiftButton.Act.Call; b.stop = stop; b.Of(lift); lift.Add(b);
        }
        /// <summary>One leaf of a folding gate: along which of its own lines it folds is read from its shape, and it is solid.</summary>
        public static void DeepGate(LiftDoors doors, Transform t)
        {
            var f = t.GetComponent<MeshFilter>() ?? t.GetComponentInChildren<MeshFilter>(); if (f == null || f.sharedMesh == null) return; t = f.transform; var up = t.InverseTransformDirection(Vector3.up); var size = f.sharedMesh.bounds.size; int tall = Mathf.Abs(up.x) > 0.7f ? 0 : Mathf.Abs(up.y) > 0.7f ? 1 : 2, a = (tall + 1) % 3, b = (tall + 2) % 3;
            var c = t.gameObject.AddComponent<BoxCollider>(); c.center = f.sharedMesh.bounds.center; c.size = size; doors.Fold(t, size[a] > size[b] ? a : b);
        }
    }
}
