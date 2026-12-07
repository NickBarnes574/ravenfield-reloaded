// HUD waypoint markers for aircraft. Tap X to mark what you aim at: an enemy vehicle (tracked until
// it's destroyed) or a spot on the ground. Tap again on a marker to remove it, hold X to clear.
// Drawn with IMGUI, clamped to the screen edge when off-screen.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RavenfieldController
{
    internal static class Markers
    {
        class Marker
        {
            public Vector3 point;
            public Vehicle vehicle;
            public Actor actor;
            public string name;
            public float placed;
            public Vector3 Position => actor != null ? actor.CenterPosition() : vehicle != null ? VehicleCenter(vehicle) : point;
        }

        static readonly List<Marker> markers = new List<Marker>();
        static int sceneHandle = -1;
        static Texture2D diamond;
        static GUIStyle label;
        const float RemoveAngle = 3f;
        const float VehicleConeAngle = 4f;
        const float MaxRange = 4000f;

        static Camera Cam()
        {
            var c = LocalPlayer.controller != null ? LocalPlayer.controller.GetActiveCamera() : null;
            return c != null ? c : Camera.main;
        }

        static Vector3 VehicleCenter(Vehicle v)
        {
            if (v.targetLockPoint != null) return v.targetLockPoint.position;
            if (v.rigidbody != null) return v.rigidbody.worldCenterOfMass;
            return v.transform.position;
        }

        static string VehicleName(Vehicle v)
        {
            string n = v.gameObject.name.Replace("(Clone)", "").Trim();
            return n.Length > 18 ? n.Substring(0, 18) : n;
        }

        static void Prune()
        {
            int h = SceneManager.GetActiveScene().handle;
            if (h != sceneHandle) { sceneHandle = h; markers.Clear(); }
            float life = Plugin.Instance.MarkerLifetime;
            markers.RemoveAll(m =>
                (m.name != null && m.actor == null && (m.vehicle == null || m.vehicle.dead)) ||
                (m.name != null && m.actor != null && m.actor.dead) ||
                (life > 0f && Time.time - m.placed > life));
        }

        public static void Clear() { markers.Clear(); }

        static Transform OwnVehicle()
        {
            var a = LocalPlayer.actor;
            return a != null && a.IsSeated() && a.seat.vehicle != null ? a.seat.vehicle.transform : null;
        }

        static int MyTeam() => LocalPlayer.actor != null ? LocalPlayer.actor.team : -1;

        public static void ToggleAtAim(int max)
        {
            Prune();
            var cam = Cam();
            if (cam == null) return;
            var ray = new Ray(cam.transform.position, cam.transform.forward);

            // Aiming at an existing marker removes it.
            int best = -1; float bestAngle = RemoveAngle;
            for (int i = 0; i < markers.Count; i++)
            {
                float a = Vector3.Angle(ray.direction, markers[i].Position - ray.origin);
                if (a < bestAngle) { bestAngle = a; best = i; }
            }
            if (best >= 0) { markers.RemoveAt(best); Plugin.Rumble(0.2f, 0.2f, 60); return; }

            // First thing hit that isn't our own aircraft.
            Transform own = OwnVehicle();
            Vector3? spot = null; Vehicle hitVehicle = null; float nearest = float.MaxValue;
            foreach (var h in Physics.RaycastAll(ray, MaxRange, ~0, QueryTriggerInteraction.Ignore))
            {
                if (own != null && h.collider.transform.IsChildOf(own)) continue;
                if (LocalPlayer.actor != null && h.collider.transform.IsChildOf(LocalPlayer.actor.transform)) continue;
                if (h.distance < nearest) { nearest = h.distance; spot = h.point; hitVehicle = h.collider.GetComponentInParent<Vehicle>(); }
            }

            Vehicle target = null;
            if (Plugin.Instance.MarkVehicles)
            {
                if (hitVehicle != null && !hitVehicle.dead) target = hitVehicle;
                else target = EnemyVehicleInCone(ray, spot.HasValue ? nearest : MaxRange);
            }

            // On foot (binoculars): an enemy soldier close to the aim line is tracked too.
            Actor soldier = target == null && OwnVehicle() == null ? EnemySoldierInCone(ray, spot.HasValue ? nearest : MaxRange) : null;
            if (soldier != null)
            {
                markers.RemoveAll(m => m.actor == soldier);
                markers.Add(new Marker { actor = soldier, name = "ENEMY", placed = Time.time });
            }
            else if (target != null)
            {
                markers.RemoveAll(m => m.vehicle == target);
                markers.Add(new Marker { vehicle = target, name = VehicleName(target), placed = Time.time });
            }
            else if (spot != null) markers.Add(new Marker { point = spot.Value, placed = Time.time });
            else return;
            while (markers.Count > Mathf.Max(1, max)) markers.RemoveAt(0);
            Plugin.Rumble(0.15f, 0.35f, 60);
        }

        // Small or distant enemy vehicles are hard to hit with a ray, so also accept one close to the aim line.
        static Vehicle EnemyVehicleInCone(Ray ray, float maxDist)
        {
            var am = ActorManager.instance;
            if (am == null || am.vehicles == null) return null;
            Transform own = OwnVehicle();
            int team = MyTeam();
            Vehicle best = null; float bestAngle = VehicleConeAngle;
            foreach (var v in am.vehicles)
            {
                if (v == null || v.dead || (own != null && v.transform == own)) continue;
                if (v.ownerTeam < 0 || v.ownerTeam == team) continue;
                Vector3 to = VehicleCenter(v) - ray.origin;
                if (to.magnitude > maxDist + 30f) continue;
                float a = Vector3.Angle(ray.direction, to);
                if (a < bestAngle) { bestAngle = a; best = v; }
            }
            return best;
        }

        const float SoldierConeAngle = 2.5f;
        static Actor EnemySoldierInCone(Ray ray, float maxDist)
        {
            var am = ActorManager.instance;
            if (am == null || am.actors == null) return null;
            int team = MyTeam();
            Actor best = null; float bestAngle = SoldierConeAngle;
            foreach (var a in am.actors)
            {
                if (a == null || a.dead || a == LocalPlayer.actor || a.team == team || a.team < 0) continue;
                Vector3 to = a.CenterPosition() - ray.origin;
                if (to.magnitude > maxDist + 5f) continue;
                float ang = Vector3.Angle(ray.direction, to);
                if (ang < bestAngle) { bestAngle = ang; best = a; }
            }
            return best;
        }

        public static void Draw(bool showDistance)
        {
            Prune();
            if (markers.Count == 0) return;
            var cam = Cam();
            if (cam == null) return;
            Styles();
            float scale = Screen.height / 1080f;
            float size = 22f * scale, margin = 40f * scale;
            float life = Plugin.Instance.MarkerLifetime;
            int team = MyTeam();

            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                Vector3 pos = m.Position;
                Vector3 sp = cam.WorldToScreenPoint(pos);
                bool behind = sp.z < 0f;
                if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
                var p = new Vector2(sp.x, Screen.height - sp.y);
                bool off = behind || p.x < margin || p.x > Screen.width - margin || p.y < margin || p.y > Screen.height - margin;
                if (off)
                {
                    var c = new Vector2(Screen.width / 2f, Screen.height / 2f);
                    var d = p - c;
                    if (behind && d.sqrMagnitude < 1f) d = Vector2.down;
                    float kx = (Screen.width / 2f - margin) / Mathf.Max(Mathf.Abs(d.x), 0.001f);
                    float ky = (Screen.height / 2f - margin) / Mathf.Max(Mathf.Abs(d.y), 0.001f);
                    p = c + d * Mathf.Min(kx, ky);
                }

                bool enemy = (m.vehicle != null && m.vehicle.ownerTeam >= 0 && m.vehicle.ownerTeam != team) || m.actor != null;
                Color col = enemy ? new Color(1f, 0.25f, 0.2f) : m.vehicle != null ? new Color(0.4f, 0.8f, 1f) : new Color(1f, 0.85f, 0.2f);
                float alpha = off ? 0.75f : 1f;
                if (life > 0f) alpha *= Mathf.Clamp01((life - (Time.time - m.placed)) / 3f); // fade out in the last 3 s

                var oldM = GUI.matrix; var oldC = GUI.color;
                GUI.color = new Color(col.r, col.g, col.b, alpha);
                float s = m.vehicle != null ? size * 1.25f : size;
                GUIUtility.RotateAroundPivot(45f, p);
                GUI.DrawTexture(new Rect(p.x - s / 2, p.y - s / 2, s, s), diamond);
                GUI.matrix = oldM;
                GUI.color = new Color(1, 1, 1, alpha);

                label.fontSize = Mathf.RoundToInt(18 * scale);
                string text = m.name ?? (i + 1).ToString();
                if (showDistance)
                {
                    float dist = Vector3.Distance(cam.transform.position, pos);
                    text += dist >= 1000f ? "  " + (dist / 1000f).ToString("0.0") + " km" : "  " + dist.ToString("0") + " m";
                }
                var r = new Rect(p.x - 140 * scale, p.y + s * 0.8f, 280 * scale, 24 * scale);
                var shadow = r; shadow.x += 1; shadow.y += 1;
                label.normal.textColor = Color.black; GUI.Label(shadow, text, label);
                label.normal.textColor = Color.Lerp(col, Color.white, 0.35f); GUI.Label(r, text, label);
                GUI.color = oldC;
            }
        }

        static void Styles()
        {
            if (diamond != null) return;
            const int n = 32, border = 5;
            diamond = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    bool edge = x < border || y < border || x >= n - border || y >= n - border;
                    diamond.SetPixel(x, y, edge ? Color.white : new Color(1, 1, 1, 0.15f));
                }
            diamond.Apply();
            label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
        }
    }
}
