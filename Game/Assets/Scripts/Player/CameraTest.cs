using System.Collections;
using System.Linq;
using Together.Avatars;
using Together.Build;
using Together.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Together.Player
{
    /// <summary>-tg-cameratest host|guest: the view and the body apart. Through my own eyes: a small turn of the view turns
    /// only the head; a big one, and the feet step the body round (no foot that is down slides); the look key looks over
    /// the shoulder while the body stays and walks on its own way, and the view comes back when it is let go. Behind my
    /// head: the camera goes all round me while I stand, I turn to its way when I walk, and the wheel takes it from my own
    /// eyes out to its furthest and back. The guest says what it saw of the host's head and feet. Silent, nothing saved.</summary>
    public class CameraTest : MonoBehaviour
    {
        public static string Role() { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-tg-cameratest"); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static void Log(string s) => Debug.Log("[Camera] " + s);
        int _wrong;
        void Check(bool ok, string what) { if (!ok) _wrong++; Log((ok ? "ok: " : "WRONG: ") + what); }

        FirstPersonController _me;
        float BodyYaw => _me.transform.eulerAngles.y;

        IEnumerator Hold(float seconds, params string[] keys)
        {
            float until = Time.time + seconds;
            while (Time.time < until) { foreach (var k in keys) Controls.Press(k); yield return null; }
        }

        IEnumerator Start()
        {
            HouseLayout.SaveEnabled = false;
            string role = Role();
            yield return new WaitForSeconds(role == "guest" ? 6f : 12f);
            _me = Media.Radio.LocalPlayer(); NetGame.AutoWalkPaused = true;
            if (role == "guest") { yield return Guest(); yield break; }
            if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
            _me.scripted = true;
            // out on the lawn in front of the house, clear of walls (the camera is drawn in by a wall behind it)
            var cc = _me.GetComponent<CharacterController>();
            var open = PlanDoc.World(13f, -7f, 0);
            float gy = World.Ground.Ready ? World.Ground.Height(new Vector2(13f, -7f)) : float.NaN;
            cc.enabled = false; _me.transform.position = new Vector3(open.x, (float.IsNaN(gy) ? open.y : gy) + 0.3f, open.z); cc.enabled = true;
            _me.SetThirdPerson(false);
            yield return new WaitForSeconds(1.5f);
            AvatarBody body = null;
            for (int i = 0; i < 200 && body == null; i++) { body = _me.GetComponentInChildren<AvatarBody>(); yield return new WaitForSeconds(0.1f); }
            Log($"standing at {_me.transform.position:0.0}, size {_me.Size:0.00}, {(body != null ? "with my avatar" : "with no avatar (the feet and the head can't be checked)")}");
            var headBone = body != null && body.Animator != null ? body.Animator.GetBoneTransform(HumanBodyBones.Head) : null;
            float HeadShown() { if (headBone == null) return 0; var f = Vector3.ProjectOnPlane(body.HeadForwardNow, Vector3.up); return Vector3.SignedAngle(_me.transform.forward, f, Vector3.up); }

            // ---- through my own eyes, standing
            float y0 = BodyYaw; _me.SetLook(y0, 0); yield return new WaitForSeconds(0.6f);
            y0 = BodyYaw; float head0 = HeadShown(); int steps0 = body != null ? body.TurnStepsTaken : 0;
            _me.SetLook(y0 + 35f, 0); yield return new WaitForSeconds(0.7f);
            Check(Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)) < 1f && Mathf.Abs(_me.HeadTurn - 35f) < 1f, $"own eyes, the view 35° to the right: my body stays ({Mathf.DeltaAngle(y0, BodyYaw):0.0}°), my head is turned {_me.HeadTurn:0}°");
            if (body != null) Check(Mathf.Abs(HeadShown() - head0 - 35f) < 9f && body.TurnStepsTaken == steps0, $"my avatar's head is turned {HeadShown() - head0:0}° on its neck, and no step was taken");
            if (body != null) body.ForgetSlip();
            _me.SetLook(y0 + 120f, 0);
            float sawStepping = 0; for (float t = 0; t < 1.6f; t += Time.deltaTime) { if (_me.SteppingRound) sawStepping += Time.deltaTime; yield return null; }
            Check(Mathf.Abs(Mathf.DeltaAngle(y0 + 120f, BodyYaw)) < 4f && sawStepping > 0.15f, $"the view 120° round: my body came around to it in {sawStepping:0.00} s (now {Mathf.DeltaAngle(y0, BodyYaw):0}° from where it was)");
            if (body != null) Check(body.TurnStepsTaken - steps0 >= 2 && body.PlantedSlip < 0.02f * Mathf.Max(0.2f, _me.Size), $"my feet stepped round: {body.TurnStepsTaken - steps0} steps, a foot that was down moved {body.PlantedSlip * 1000f:0.0} mm at most in a frame; feet now {body.FeetBehind.x:0}° and {body.FeetBehind.y:0}° from square");

            // ---- the look key: over my shoulder
            y0 = BodyYaw;
            _me.SetLook(y0 + 140f, 0); yield return Hold(0.6f, "look");
            Check(Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)) < 1f && _me.FreeLook && Mathf.Abs(_me.LookTurn - 140f) < 1f, $"look key held, the view 140° round: my body stays ({Mathf.DeltaAngle(y0, BodyYaw):0.0}°), I look {_me.LookTurn:0}° over my shoulder");
            _me.SetLook(y0 + 175f, 0); yield return Hold(0.2f, "look");
            Check(Mathf.Abs(_me.LookTurn - FirstPersonController.ShoulderRange) < 1f, $"and no further round than {FirstPersonController.ShoulderRange:0}° ({_me.LookTurn:0}°)");
            var from = _me.transform.position; yield return Hold(1.0f, "look", "forward");
            var went = Vector3.ProjectOnPlane(_me.transform.position - from, Vector3.up);
            Check(went.magnitude > 0.3f * _me.Size && Vector3.Angle(went, Quaternion.Euler(0, y0, 0) * Vector3.forward) < 10f, $"walking with it held: I go the way my body faces ({went.magnitude:0.00} m, {Vector3.Angle(went, Quaternion.Euler(0, y0, 0) * Vector3.forward):0}° off it), still looking {_me.LookTurn:0}° round");
            yield return new WaitForSeconds(0.8f);
            Check(Mathf.Abs(_me.LookTurn) < 1f && Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)) < 1f, $"let go: the view comes back to the front ({_me.LookTurn:0.0}°), my body where it was");

            // ---- walking: the body goes the way I look
            y0 = BodyYaw; _me.SetLook(y0 - 90f, 0); from = _me.transform.position; yield return Hold(1.0f, "forward");
            went = Vector3.ProjectOnPlane(_me.transform.position - from, Vector3.up);
            Check(Mathf.Abs(Mathf.DeltaAngle(y0 - 90f, BodyYaw)) < 2f && Vector3.Angle(went, Quaternion.Euler(0, y0 - 90f, 0) * Vector3.forward) < 12f, $"walking with the view turned 90°: my body turns to it ({Mathf.DeltaAngle(y0, BodyYaw):0}°) and I go that way");
            yield return new WaitForSeconds(0.5f);

            // ---- behind my head
            _me.ZoomStep(1); yield return new WaitForSeconds(0.8f);
            Check(_me.ThirdPerson && Mathf.Abs(_me.Zoom - _me.ZoomNearNow) < 0.01f, $"the wheel out, from my own eyes: the camera is behind my head, {_me.Zoom:0.00} m back (the nearest for my height)");
            for (int i = 0; i < 5; i++) _me.ZoomStep(1);
            yield return new WaitForSeconds(1.2f);
            y0 = BodyYaw; _me.SetLook(y0, 10f); yield return new WaitForSeconds(0.8f);
            float Back() => Vector3.Dot(_me.head.position - _me.EyePoint, -(Quaternion.Euler(0, BodyYaw, 0) * Vector3.forward));
            float behind = Back();
            _me.SetLook(y0 + 180f, 10f); yield return new WaitForSeconds(1.0f);
            float front = Back();
            Check(Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)) < 1f && behind > 0.3f * _me.Size && front < -0.3f * _me.Size, $"standing, the camera swung half way around: my body stays ({Mathf.DeltaAngle(y0, BodyYaw):0.0}°); the camera was {behind:0.00} m behind me and is now {-front:0.00} m in front of me, looking at my face");
            Check(Mathf.Abs(_me.HeadTurn) < 1f, $"my face stays to the front while the camera looks at it (head turned {_me.HeadTurn:0}°)");
            _me.SetLook(y0 + 60f, 10f); yield return new WaitForSeconds(0.5f);
            Check(Mathf.Abs(_me.HeadTurn - 60f) < 1f && Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)) < 1f, $"the camera 60° to my side: my head turns to look that way ({_me.HeadTurn:0}°), my body stays");
            _me.SetLook(y0 + 135f, 10f); from = _me.transform.position; yield return Hold(1.0f, "forward");
            went = Vector3.ProjectOnPlane(_me.transform.position - from, Vector3.up);
            Check(Mathf.Abs(Mathf.DeltaAngle(y0 + 135f, BodyYaw)) < 2f && Vector3.Angle(went, Quaternion.Euler(0, y0 + 135f, 0) * Vector3.forward) < 12f, $"walking: I turn to the camera's way ({Mathf.DeltaAngle(y0, BodyYaw):0}°) and go that way ({went.magnitude:0.00} m)");
            yield return new WaitForSeconds(0.4f);

            // ---- the wheel, all the way out and all the way in
            for (int i = 0; i < 40; i++) _me.ZoomStep(1);
            float far = _me.Zoom; yield return new WaitForSeconds(1.5f);
            float farAt = (_me.head.position - _me.EyePoint).magnitude;
            int notches = 0; while (_me.ThirdPerson && notches < 60) { _me.ZoomStep(-1); notches++; }
            yield return new WaitForSeconds(0.3f);
            Check(Mathf.Abs(far - _me.ZoomFarNow) < 0.01f && far >= FirstPersonController.ZoomFar && farAt > 1.5f * Mathf.Min(1f, _me.Size) && farAt < far * _me.Size + 0.6f, $"the wheel all the way out: {far:0.0} m for my size, the camera {farAt:0.00} m from my eyes");
            Check(!_me.ThirdPerson && notches > 6 && notches < 32, $"and all the way in: through my own eyes again after {notches} notches");
            _me.ZoomStep(-1);
            Check(!_me.ThirdPerson, "the wheel in again, from my own eyes: nothing more");
            yield return Flying(body, headBone);
            Log($"done: {_wrong} wrong");
        }

        /// <summary>Flying with the autopilot holding my flight (her report of 2026-12-24: "the character should LOCK when
        /// autopilot"): my body stays as it was while the camera goes all round me and my flight goes on; through my own
        /// eyes the view goes as far as a neck; taken back, my body comes round to the view and does not jump. On wings,
        /// in the flying shoes and under the helicopter hat. And what goes by ME goes by me, with the camera far out in
        /// front of me and under me, looking up (her report: "the crows all go down there"): my pets, my ears, the way I
        /// am taken to look, the phone in my hand.</summary>
        IEnumerator Flying(AvatarBody body, Transform headBone)
        {
            var net = NetGame.Instance; var pets = Together.Animals.Pets.One; var ground = _me.transform.position;
            float Behind() => Vector3.Dot(_me.head.position - _me.HeadPoint, -(Quaternion.Euler(0, BodyYaw, 0) * Vector3.forward));
            // through my own eyes my head is where the camera is, and so are my ears
            var ear = FindFirstObjectByType<AudioListener>();
            Check(!_me.ThirdPerson && ear != null && Vector3.Distance(ear.transform.position, _me.head.position) < 0.01f && Vector3.Distance(_me.HeadPoint, _me.EyePoint) < 0.05f,
                $"through my own eyes: my ears are at the camera ({(ear != null ? Vector3.Distance(ear.transform.position, _me.head.position) : -1):0.000} m from it), my head {Vector3.Distance(_me.HeadPoint, _me.EyePoint):0.000} m from where my eyes are");
            // four crows and a fox of mine (nothing of hers is read or saved: this game was started for a test)
            if (pets != null)
            {
                var crow = Together.Animals.Species.Get("crow"); var fox = Together.Animals.Species.Get("fox");
                for (int i = 0; i < 4; i++) pets.Adopt(crow, 21 + i, ground + Vector3.up * (1.5f + 0.2f * i), 0);
                pets.Adopt(fox, 7, ground + Vector3.right * 0.8f, 0);
                yield return new WaitForSeconds(2f);
            }
            foreach (var (id, what) in new[] { ("wings_angel", "on wings"), ("shoes_comet", "in the flying shoes"), ("hat_heli", "under the helicopter hat") })
            {
                _me.aiDriven = false; _me.SetThirdPerson(false); _me.Warp(ground + Vector3.up * 0.05f); _me.SetLook(0f, 0f); yield return new WaitForSeconds(0.6f);
                string key = HouseLayout.NewKey();
                net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = true, pos = ground + Vector3.right * 1.2f, rot = Quaternion.identity }); yield return new WaitForSeconds(1f);
                var wings = Together.Fly.Wings.ByKey(key); var shoes = Together.Fly.Shoes.ByKey(key);
                if (wings != null) wings.Use(_me); else if (shoes != null) shoes.Use(_me); else { Check(false, $"{what}: there was nothing to put on"); continue; }
                yield return new WaitForSeconds(1f);
                // up, away from the house, then level and steady
                _me.aiDriven = true; _me.aiFly = true; _me.aiClimb = 4f; _me.aiMove = new Vector3(0, 0, 8f); yield return new WaitForSeconds(6f);
                _me.aiClimb = 0f; yield return new WaitForSeconds(2.5f);
                bool up = _me.InFlight; var p0 = _me.transform.position; yield return new WaitForSeconds(0.5f); var vel = (_me.transform.position - p0) / 0.5f;
                bool on = _me.AutopilotForTest(true); _me.aiMove = Vector3.zero; _me.aiClimb = 0; float y0 = BodyYaw;

                // ---- the camera behind my head, as far out as it goes: swung half way round me
                _me.SetThirdPerson(true); for (int i = 0; i < 40; i++) _me.ZoomStep(1);
                _me.SetLook(y0, 10f); yield return new WaitForSeconds(1.5f);
                float behind = Behind(); var a0 = _me.transform.position; float ta = Time.time;
                _me.SetLook(y0 + 180f, 10f); yield return new WaitForSeconds(1.5f);
                float front = Behind(); var went = (_me.transform.position - a0) / (Time.time - ta);
                Check(on && up && _me.Autopilot && _me.InFlight && Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)) < 1f && behind > 1f && front < -1f && Vector3.Angle(went, vel) < 8f && Mathf.Abs(went.magnitude - vel.magnitude) < vel.magnitude * 0.15f + 0.3f,
                    $"{what}, the autopilot holding {vel.magnitude:0.0} m/s, the camera swung half way round: my body stays as it was ({Mathf.DeltaAngle(y0, BodyYaw):0.0}°); the camera was {behind:0.0} m behind me and is now {-front:0.0} m in front of me, looking at my face; I fly on at {went.magnitude:0.0} m/s, {Vector3.Angle(went, vel):0.0}° off my way");
                float faceOn = Vector3.Angle(Vector3.ProjectOnPlane(_me.LookFrame * Vector3.forward, Vector3.up), _me.transform.forward);
                Check(Mathf.Abs(_me.HeadTurn) < 1f && Mathf.Abs(_me.HeadPitch) < 1f && faceOn < 2f, $"and my face stays to the front, level, while the camera looks at it (head turned {_me.HeadTurn:0}°, tipped {_me.HeadPitch:0}°; I am taken to look {faceOn:0}° from straight ahead)");
                _me.SetLook(y0 + 60f, 10f); yield return new WaitForSeconds(0.6f);
                float side = Vector3.SignedAngle(_me.transform.forward, Vector3.ProjectOnPlane(_me.LookFrame * Vector3.forward, Vector3.up), Vector3.up);
                Check(Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)) < 1f && Mathf.Abs(_me.HeadTurn - 60f) < 1f && Mathf.Abs(side - 60f) < 2f, $"the camera 60° to my right: my head turns that way ({_me.HeadTurn:0}°), my body stays ({Mathf.DeltaAngle(y0, BodyYaw):0.0}°); I am taken to look {side:0}° to my right");

                if (id == "wings_angel")
                {
                    // ---- my ears, with the camera far from me
                    ear = FindFirstObjectByType<AudioListener>();
                    Check(ear != null && Vector3.Distance(ear.transform.position, _me.HeadPoint) < 0.05f && Vector3.Distance(ear.transform.position, _me.head.position) > 3f,
                        $"my ears are on my own head ({(ear != null ? Vector3.Distance(ear.transform.position, _me.HeadPoint) : -1):0.00} m from it), {(ear != null ? Vector3.Distance(ear.transform.position, _me.head.position) : -1):0.0} m from the camera");
                    // ---- the phone in my hand goes round with my face, not out to where the camera points
                    if (body != null && body.Animator != null && body.Animator.isHuman && headBone != null)
                    {
                        Hands.PhonePose = AvatarBody.PhoneLocal;
                        float Held() { var h = body.HandPosition(true) ?? body.Animator.GetBoneTransform(HumanBodyBones.RightHand).position; return Vector3.SignedAngle(_me.transform.forward, Vector3.ProjectOnPlane(h - headBone.position, Vector3.up), Vector3.up); }
                        _me.SetLook(y0, 0f); yield return new WaitForSeconds(1.5f); yield return new WaitForEndOfFrame(); float ahead = Held();
                        _me.SetLook(y0 + 60f, 0f); yield return new WaitForSeconds(1.5f); yield return new WaitForEndOfFrame(); float right = Held();
                        _me.SetLook(y0 + 180f, 0f); yield return new WaitForSeconds(1.5f); yield return new WaitForEndOfFrame(); float faced = Held();
                        Check(body.rightHand.on && Mathf.Abs(Mathf.DeltaAngle(ahead, right) - 60f) < 20f && Mathf.Abs(Mathf.DeltaAngle(ahead, faced)) < 12f,
                            $"the phone in my hand: held {ahead:0}° round from straight ahead of my head; with the camera 60° to my right, {right:0}° (it goes round with my face); with the camera in front of me, looking at my face, {faced:0}° (not out to where the camera points)");
                        // ---- through my own eyes: the hand round the phone itself, where each joint of it is, in the phone's own measure
                        if (Camera.main != null)
                        {
                            _me.SetThirdPerson(false); _me.SetLook(y0, 0f); string camAsked = ""; Vector3 asked = default; int askedAt = -1; body.rightHand.phone = () => { var q = Together.Phone.PhoneDevice.BeforeEyes(Camera.main, body.PhoneSize, 1f, body.EyesSoon(Camera.main.transform)); asked = q.at; askedAt = Time.frameCount; camAsked = $"size {q.size:0.000}, lens {Camera.main.fieldOfView:0.0}, camera {(Camera.main.transform.position - _me.transform.position).ToString("0.000")} from my feet at {_me.transform.position.ToString("0.000")}"; return q; };  yield return new WaitForSeconds(1.5f); yield return new WaitForEndOfFrame();
                            var (pa, pr, ps) = Together.Phone.PhoneDevice.BeforeEyes(Camera.main, body.PhoneSize, 1f); string J(HumanBodyBones b) { var t = body.Animator.GetBoneTransform(b); if (t == null) return "-"; var l = Quaternion.Inverse(pr) * (t.position - pa) / ps * 1000f; return $"({l.x:0}, {l.y:0}, {l.z:0})"; }
                            var vp = Camera.main.WorldToViewportPoint(pa); var wristBone = body.Animator.GetBoneTransform(HumanBodyBones.RightHand); var fore = body.Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                            Check(body.rightHand.miss < 0.02f, $"the phone in my hand through my own eyes: its middle at {vp.x:0.00}, {vp.y:0.00} of my view, {vp.z * 100:0} cm away; the wrist {body.rightHand.miss * 1000:0} mm from where it goes, (the arm was posed for a phone {Vector3.Distance(asked, pa) * 1000:0} mm from there, {Time.frameCount - askedAt} frames ago: {camAsked}; now size {ps:0.000}, lens {Camera.main.fieldOfView:0.0}, camera {(Camera.main.transform.position - _me.transform.position).ToString("0.000")} from my feet at {_me.transform.position.ToString("0.000")} (in my head {Camera.main.transform.localPosition.ToString("0.000")} of {Camera.main.transform.parent?.name}, that in {Camera.main.transform.parent?.parent?.name} {_me.head.localPosition.ToString("0.000")}); at {Time.deltaTime * 1000:0.0} ms a frame) bent {Vector3.Angle(wristBone.position - fore.position, body.Animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal).position - wristBone.position):0}°. In mm from the phone's middle (it is 74 wide, 156 high, 8 thick; +z is behind it): elbow {J(HumanBodyBones.RightLowerArm)}, wrist {J(HumanBodyBones.RightHand)}, "
                                + $"index {J(HumanBodyBones.RightIndexProximal)} {J(HumanBodyBones.RightIndexIntermediate)} {J(HumanBodyBones.RightIndexDistal)}, middle {J(HumanBodyBones.RightMiddleProximal)} {J(HumanBodyBones.RightMiddleIntermediate)} {J(HumanBodyBones.RightMiddleDistal)}, little {J(HumanBodyBones.RightLittleProximal)} {J(HumanBodyBones.RightLittleIntermediate)} {J(HumanBodyBones.RightLittleDistal)}, thumb {J(HumanBodyBones.RightThumbProximal)} {J(HumanBodyBones.RightThumbIntermediate)} {J(HumanBodyBones.RightThumbDistal)}");
                            body.rightHand.phone = null; _me.SetThirdPerson(true);
                        }
                        Hands.PhonePose = null;
                    }
                    // ---- my pets, with the camera out in front of me and under me, looking up
                    if (pets != null)
                    {
                        _me.SetLook(y0 + 180f, -60f); yield return new WaitForSeconds(7f);
                        Vector3 headAt = _me.HeadPoint, camAt = _me.head.position; int birds = 0, mine = 0; float mean = 0, furthest = 0;
                        foreach (var p in Together.Animals.Pets.Mine)
                        {
                            var sp = Together.Animals.Species.Get(p.species); if (sp == null || !sp.bird || p.body == null) continue;
                            birds++; float d = Vector3.Distance(p.pos, headAt); mean += d; furthest = Mathf.Max(furthest, d); if (d < Vector3.Distance(p.pos, camAt)) mine++;
                        }
                        mean /= Mathf.Max(1, birds);
                        Check(birds == 4 && mine == birds && mean < 7f && Vector3.Distance(camAt, headAt) > 6f && camAt.y < headAt.y - 3f && Vector3.Distance(pets.GatherAt, headAt) < 1f,
                            $"flying, the camera {Vector3.Distance(camAt, headAt):0.0} m from me and {headAt.y - camAt.y:0.0} m under me, looking up: {mine} of my {birds} crows are nearer to me than to the camera ({mean:0.0} m from my head on the whole, the furthest {furthest:0.0} m); they gather round a point {Vector3.Distance(pets.GatherAt, headAt):0.00} m from my head");
                        var fox = Together.Animals.Pets.Mine.FirstOrDefault(p => p.species == "fox");
                        float looks = fox != null && fox.body != null && fox.body.lookAt.HasValue ? Vector3.Distance(fox.body.lookAt.Value, _me.HeadPoint) : -1f;
                        Check(looks >= 0f && looks < 1f, $"and my fox looks at my head, not at the camera (it looks at a point {looks:0.00} m from my head, {(fox != null && fox.body != null && fox.body.lookAt.HasValue ? Vector3.Distance(fox.body.lookAt.Value, camAt) : -1):0.0} m from the camera)");
                    }
                }

                // ---- through my own eyes: as far as a neck goes
                _me.SetThirdPerson(false); _me.SetLook(y0, 0f); yield return new WaitForSeconds(0.6f);
                _me.SetLook(y0 + 170f, 0f); yield return new WaitForSeconds(0.6f);
                Check(_me.Autopilot && Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)) < 1f && Mathf.Abs(_me.LookTurn - 115f) < 1f, $"{what}, through my own eyes, the view thrown 170° round: my body stays ({Mathf.DeltaAngle(y0, BodyYaw):0.0}°) and I look {_me.LookTurn:0}° over my shoulder, as far as a neck goes");
                // ---- taken back: my body comes round to the view
                float was = BodyYaw, fastest = 0, took = -1; _me.AutopilotForTest(false); float t0 = Time.time;
                while (Time.time - t0 < 1.5f)
                {
                    yield return null; float now = BodyYaw; fastest = Mathf.Max(fastest, Mathf.Abs(Mathf.DeltaAngle(was, now)) / Mathf.Max(Time.deltaTime, 1e-4f)); was = now;
                    if (took < 0 && Mathf.Abs(_me.LookTurn) < 1f) took = Time.time - t0;
                }
                Check(!_me.Autopilot && took > 0.05f && took < 0.7f && fastest < 700f, $"taken back: my body comes round to the view in {took:0.00} s (at {fastest:0}° a second at the most: it does not jump)");

                // down again, and what I had on away
                _me.aiMove = Vector3.zero; _me.aiClimb = -6f; t0 = Time.time; while (_me.InFlight && Time.time - t0 < 25f) yield return null;
                _me.aiFly = false; _me.aiClimb = 0; yield return new WaitForSeconds(1f);
                _me.WingsOff(); _me.ShoesOff(); yield return new WaitForSeconds(0.5f);
                net.SendHandPlace(new HouseLayout.State { key = key, id = id, present = false }); yield return new WaitForSeconds(0.3f);
            }
            // ---- the flying bicycle: the autopilot keeps its heading, and the camera behind my head goes all round me
            _me.aiDriven = false; _me.SetThirdPerson(false); _me.Warp(ground + Vector3.up * 0.05f); _me.SetLook(0f, 0f); yield return new WaitForSeconds(0.6f);
            string bikeKey = HouseLayout.NewKey();
            HouseLayout.Apply(new HouseLayout.State { key = bikeKey, id = "bike_swallow", present = true, pos = ground + Vector3.right, rot = Quaternion.identity }, true); yield return null;
            var bike = Ride.ByKey(bikeKey);
            if (bike == null || bike.kind == null) Check(false, "the flying bicycle: there was none to ride");
            else
            {
                _me.aiDriven = true; bike.Use(_me); _me.SetLook(0f, 0f); yield return new WaitForSeconds(0.5f);
                bool got = _me.Steering; _me.aiFly = true; _me.aiClimb = 3f; _me.aiMove = new Vector3(0, 0, 6f);
                for (float t = 0; t < 8f; t += Time.deltaTime) { _me.SetLook(0f, 0f); yield return null; }
                _me.aiClimb = 0f; for (float t = 0; t < 2.5f; t += Time.deltaTime) { _me.SetLook(0f, 0f); yield return null; }
                float y0 = BodyYaw; bool on = _me.AutopilotForTest(true);
                _me.SetThirdPerson(true); for (int i = 0; i < 40; i++) _me.ZoomStep(1);
                float drift = 0; var a0 = _me.transform.position;
                for (float t = 0; t < 2.5f; t += Time.deltaTime) { _me.SetLook(y0 + 180f, 10f); yield return new WaitForEndOfFrame(); drift = Mathf.Max(drift, Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw))); }
                float front = Behind(), flew = Vector3.Distance(_me.transform.position, a0);
                Check(got && on && _me.Autopilot && _me.Flying && drift < 3f && front < -1f && flew > 6f, $"on the flying bicycle, the autopilot on, the camera swung half way round for 2.5 s: it keeps its heading (within {drift:0.0}°) and flies on {flew:0} m; the camera is {-front:0.0} m in front of me, looking at my face");
                _me.SetThirdPerson(false);
                for (float t = 0; t < 1f; t += Time.deltaTime) { _me.SetLook(y0 + 170f, 0f); yield return new WaitForEndOfFrame(); drift = Mathf.Max(drift, Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw))); }
                Check(_me.Autopilot && drift < 3f && Mathf.Abs(_me.LookTurn - 115f) < 1.5f, $"through my own eyes, the view thrown 170° round: I look {_me.LookTurn:0}° over my shoulder, and it still keeps its heading (within {drift:0.0}°)");
                _me.SetLook(y0, 0f); yield return null; _me.AutopilotForTest(false);
                // (mine to steer again, it goes where I look as it always did: the camera behind my head leads it by what a neck turns and no more)
                _me.SetThirdPerson(true); float lead = 0;
                for (float t = 0; t < 1.5f; t += Time.deltaTime) { _me.SetLook(_me.Yaw + 200f * Time.deltaTime, 10f); yield return new WaitForEndOfFrame(); lead = Mathf.Max(lead, Mathf.Abs(_me.LookTurn)); }
                Check(!_me.Autopilot && lead > 60f && lead < 116f && Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)) > 20f, $"steering it myself again, the camera behind my head swung round: the bicycle turns after it ({Mathf.Abs(Mathf.DeltaAngle(y0, BodyYaw)):0}° round in a second and a half), the camera leading it by {lead:0}° at the most");
                _me.SetThirdPerson(false);
                _me.aiMove = Vector3.zero; _me.aiClimb = -1.15f; float t1 = Time.time; while (_me.Flying && Time.time - t1 < 60f) yield return null;
                _me.aiFly = false; _me.aiClimb = 0; yield return new WaitForSeconds(1f);
                if (_me.Riding != null) _me.ToggleRideForTest(); yield return new WaitForSeconds(0.5f);
            }
            HouseLayout.Apply(new HouseLayout.State { key = bikeKey, id = "bike_swallow", present = false }, true); yield return null;
            _me.aiDriven = false; _me.SetThirdPerson(false);
        }

        IEnumerator Guest()
        {
            var net = NetGame.Instance; RemotePlayer them = null;
            for (int i = 0; i < 300 && them == null; i++) { them = net.Others.FirstOrDefault(); yield return new WaitForSeconds(0.1f); }
            if (them == null) { Log("guest: nobody to watch"); yield break; }
            float most = 0, least = 0, yawWas = them.transform.eulerAngles.y, turnedStanding = 0; int steps = -1; AvatarBody body = null; float until = Time.time + 34f;
            while (Time.time < until)
            {
                most = Mathf.Max(most, them.headTurn); least = Mathf.Min(least, them.headTurn);
                if (body == null) body = them.GetComponentInChildren<AvatarBody>();
                float y = them.transform.eulerAngles.y;
                if (body != null && body.speed < 0.3f) turnedStanding += Mathf.Abs(Mathf.DeltaAngle(yawWas, y));
                yawWas = y;
                if (body != null) steps = body.TurnStepsTaken;
                yield return null;
            }
            Check(most > 100f && least < -1f || most > 100f, $"the one watching saw their head turned as far as {most:0}° one way and {least:0}° the other");
            if (body != null) Check(steps >= 2, $"and their feet take steps as they turn on the spot ({steps} steps over {turnedStanding:0}° of turning while standing)");
            else Log("the one watching never had their avatar: the steps weren't seen");
            Log($"guest done: {_wrong} wrong");
        }
    }
}
