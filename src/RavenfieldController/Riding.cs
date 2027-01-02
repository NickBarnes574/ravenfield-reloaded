// Riding a motorcycle of ours (RidingModel.cs): what you ask of it with sticks or keys, how you see it, and the setting. Left stick steers, right stick leans, and up and down on it moves your weight; the right trigger is the gas, the left one the
// brakes and then backward; A slides the back. Holding RB looks around. On the keyboard W, S, A, D as in any car, it leans by itself; Q and E lean further, Shift and Ctrl move your weight back and ahead, Space slides.
using UnityEngine;
using BepInEx.Configuration;
using KB = SteelInput.KeyBinds;

namespace RavenfieldController
{
    internal static class Riding
    {
        static ConfigEntry<RidingHelp> help; public static RidingHelp Help { get { return help != null ? help.Value : RidingHelp.On; } }
        public static void Bind(ConfigFile c) { help = c.Bind("Vehicles", "RidingHelp", RidingHelp.On, "Motorcycles. On: the bike leans half as far as a turn needs by itself, the right stick does the rest, and you fall only from real mistakes. Full: it leans by itself and never falls. Off: all of the lean is yours, and it can go down in a turn, a wheelie or a hard brake."); }

        public static Vector2 Stick;      // the right stick while it leans the bike; none while RB looks around
        // The motorcycle you ride, null = none, or one with a sidecar, which drives like a car.
        public static OwnBike Yours { get { var a = LocalPlayer.actor; if (a == null || a.dead || !a.IsSeated()) return null; var b = OwnVehicles.Of(a.seat.vehicle) as OwnBike; return b != null && b.Yours ? b : null; } }

        internal static float[] Tries;      // the test ride's own sticks (tools/gun_lab): lean, weight, rear brake
        internal static RideAsk Ask(Actor driver)
        {
            var go = Vector2.ClampMagnitude(driver.controller.CarInput(), 1.42f); var a = new RideAsk { Steer = go.x, Gas = Mathf.Max(0f, go.y), Brake = Mathf.Max(0f, -go.y) }; if (Tries != null) { a.Lean = Tries[0]; a.Weight = Tries[1]; a.Rear = Tries[2] > 0f; return a; } if (MenuNav.MenuMode || Plugin.WheelOpen) { a.Alone = true; return a; }
            bool pad = UiInput.UsingPad; a.Alone = !pad; a.Lean = -SteelInput.GetAxis(KB.Lean); a.Weight = pad ? 0f : (SteelInput.GetButton(KB.Crouch) ? 1f : 0f) - (SteelInput.GetButton(KB.Sprint) ? 1f : 0f); a.Rear = SteelInput.GetButton(KB.Jump); if (pad) { a.Lean += Stick.x; a.Weight = Stick.y; } return a;
        }

        // ---------- your own eyes ----------
        // The view swings back to straight ahead once RB is let go; the mouse looks wherever it likes.
        internal static void Looks(OwnBike b, bool out_)
        {
            if (!out_ || !UiInput.UsingPad || Plugin.FreeLookActive) return; var me = LocalPlayer.controller; var root = me.fpParent != null ? me.fpParent.fpCameraRoot : null; if (root == null) return;
            root.localRotation = Quaternion.RotateTowards(root.localRotation, Quaternion.Euler(DriverView.Down(b.Spec_, 54.5f), 0f, 0f), 240f * Time.deltaTime);
        }
        // Your head stays more level than the bike: how many degrees the picture turns back, + to the left. Only for the picture (VehicleMotion).
        internal static float Level { get { var b = Yours; return b != null && b.Out ? b.Lean * .55f : 0f; } }

        // ---------- from behind ----------
        const float Back = 3.9f, High = .75f, Down = 9f, Ahead = 9f, Rolls = .16f, Wide = 9f;      // metres behind and over the bike's middle; degrees down; degrees into the corner at a full turn; the share of the lean the picture tilts; degrees wider at full speed
        static Camera cam; static float yaw, pitch, roll, fov, lookX, lookY, lookedAt = -9f; static Vector3 mid;
        internal static bool Apply(Camera c, Seat seat)
        {
            var b = Yours; if (b == null) { cam = null; return false; } var v = seat.vehicle; float dt = Time.deltaTime; var cp = CameraSettings.Of(v); var ahead = v.transform.forward; var go = v.Velocity(); float speed = go.magnitude; var at = v.transform.position;
            float to = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg; if (c != cam) { cam = c; yaw = to; pitch = roll = lookX = lookY = 0f; fov = c.fieldOfView; mid = at; }
            if (Mathf.Abs(ahead.y) < .9f) yaw = Mathf.LerpAngle(yaw, to, 1f - Mathf.Exp(-dt * 6f)); float slope = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(ahead.y, -1f, 1f)) * Mathf.Rad2Deg, -25f, 25f) * .5f; pitch = Mathf.Lerp(pitch, -slope, 1f - Mathf.Exp(-dt * 3f)); roll = Mathf.Lerp(roll, -b.Lean * Rolls, 1f - Mathf.Exp(-dt * 6f));
            mid = new Vector3(at.x, Mathf.Lerp(mid.y, at.y, 1f - Mathf.Exp(-dt * 9f)), at.z); if (Mathf.Abs(mid.y - at.y) > 1.5f) mid.y = at.y + Mathf.Sign(mid.y - at.y) * 1.5f;
            // Looking around: RB and the right stick, or the mouse.
            var look = MenuNav.MenuMode ? Vector2.zero : UiInput.UsingPad ? Plugin.FreeLookActive ? Plugin.OrbitStick * 150f * dt : Vector2.zero : new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2f; bool looks = look.sqrMagnitude > 1e-4f || UiInput.UsingPad && Plugin.FreeLookActive; if (looks) { lookedAt = Time.time; lookX = Mathf.Repeat(lookX + look.x + 180f, 360f) - 180f; lookY = Mathf.Clamp(lookY - look.y, -20f, 50f); }
            else if (Time.time - lookedAt > (UiInput.UsingPad ? .1f : Plugin.Instance.ChaseRecenterDelay)) { float k = 1f - Mathf.Exp(-dt * 5f); lookX = Mathf.LerpAngle(lookX, 0f, k); lookY = Mathf.Lerp(lookY, 0f, k); }
            float into = b.Ride.Turn / RidingModel.TurnMost * Ahead * Mathf.Min(1f, speed / 6f); var aim = Quaternion.Euler(Down + pitch + lookY, yaw + lookX + into, roll); var from = mid + Vector3.up * .35f; var pos = mid + Vector3.up * (High + cp.ThirdHeight) - aim * Vector3.forward * (Back * cp.ThirdDistance) + aim * Vector3.right * cp.Side;
            c.fieldOfView = fov + Wide * Mathf.Clamp01((speed - 8f) / 22f); c.transform.SetPositionAndRotation(CameraClearance.Resolve(c, v, from, pos, "Motorcycle"), aim); return true;
        }
    }
}
