// HUD waypoint markers for aircraft. Tap X to mark what you aim at: an enemy vehicle (tracked until
// it's destroyed) or a spot on the ground. Tap again on a marker to remove it, hold X to clear.
// Drawn with IMGUI. v0.57 (wireframe Markers 1): one marker family on the design tokens (Lucide Tactical 2.0 since
// 0.85.20.12: waypoint, enemy unit, friendly unit). Size = what it is
// (spot, vehicle larger, soldier smaller), color = whose it is (your spots TextPrimary, enemies Danger, friendly
// vehicles your team color). Off screen: a chevron at the edge pointing the way, with the label.
using System.Linq;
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
            public bool mine;           // SO-04 road mine tagged through binoculars
            public Transform follow;    // SO-05 enemy drone (follows the drone; gone with it)
            public bool isFollow, hostile;
            public float until;         // SO-05 recon drone auto-tags expire on their own (0 = never)
            public Vector3 Position => actor != null ? actor.CenterPosition() : vehicle != null ? VehicleCenter(vehicle) : isFollow && follow != null ? follow.position : point;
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

        internal static Vector3 VehicleCenter(Vehicle v)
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
                (m.mine && !So04Encounters.MineAt(m.point)) ||
                (m.isFollow && m.follow == null) ||
                (m.until > 0f && Time.time > m.until) ||
                (m.name != null && !m.mine && !m.isFollow && m.actor == null && (m.vehicle == null || m.vehicle.dead)) ||
                (m.name != null && m.actor != null && m.actor.dead) ||
                (life > 0f && Time.time - m.placed > life));
        }

        public static void Clear() { markers.Clear(); }

        // SO-05 recon drone (plan 3.3): an enemy soldier or vehicle seen by the drone is tagged for `life` seconds
        // (refreshed while it stays in view). Timed tags never push out more than `cap` of their own kind.
        public static void TagTimed(Actor a, Vehicle v, float life, int cap)
        {
            Prune();
            var old = markers.FirstOrDefault(m => (a != null && m.actor == a) || (v != null && m.vehicle == v));
            if (old != null) { if (old.until > 0f) old.until = Time.time + life; return; }
            int timed = markers.Count(m => m.until > 0f);
            if (timed >= cap) { var first = markers.FirstOrDefault(m => m.until > 0f); if (first != null) markers.Remove(first); }
            markers.Add(new Marker { actor = a, vehicle = a == null ? v : null, name = a != null ? "ENEMY" : VehicleName(v), placed = Time.time, until = Time.time + life });
        }

        // PDA: a spot to find again on foot, and whether an enemy is tagged.
        internal static void PlaceAt(Vector3 at, int max)
        {
            Prune();
            markers.Add(new Marker { point = at, placed = Time.time });
            while (markers.Count > Mathf.Max(1, max)) markers.RemoveAt(0);
        }
        internal static bool Tagged(Actor a, Vehicle v) { foreach (var m in markers) if ((a != null && m.actor == a) || (v != null && m.vehicle == v)) return true; return false; }
        internal static IEnumerable<Vector3> Spots { get { foreach (var m in markers) if (m.actor == null && m.vehicle == null && !m.isFollow && !m.mine) yield return m.point; } }

        // SO-05: an enemy drone you can hear and see is marked like an enemy vehicle, following it until it is gone.
        public static void TagFollow(Transform t, string name, float life)
        {
            if (t == null) return;
            Prune();
            var old = markers.FirstOrDefault(m => m.isFollow && m.follow == t);
            if (old != null) { old.until = life > 0f ? Time.time + life : 0f; old.name = name; return; }
            markers.Add(new Marker { follow = t, isFollow = true, hostile = true, name = name, placed = Time.time, until = life > 0f ? Time.time + life : 0f });
        }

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

            // SO-04: a road mine near the aim line (on foot) is tagged like an enemy.
            Vector3 minePos;
            if (OwnVehicle() == null && So04Encounters.MineInCone(ray, out minePos))
            {
                markers.RemoveAll(m => m.mine && (m.point - minePos).sqrMagnitude < 0.25f);
                markers.Add(new Marker { point = minePos, name = "MINE", mine = true, placed = Time.time });
                while (markers.Count > Mathf.Max(1, max)) markers.RemoveAt(0);
                return;
            }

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

            // SO-05: an enemy drone close to the aim line (in view, nearer than what the ray hit) is tracked until it dies.
            Transform droneT; string droneName;
            if (target == null && So05Drones.EnemyDroneInCone(ray, spot.HasValue ? nearest : MaxRange, VehicleConeAngle, out droneT, out droneName))
            {
                TagFollow(droneT, droneName, 0f);
                Plugin.Rumble(0.15f, 0.35f, 60);
                return;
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

        // Squad wheel target (v0.58.3, board Wheel R1/R2): the point locked when the wheel opens, drawn as a ground
        // ring + "<order> · distance" inside the wheel's open centre. Invalid (no ground under the aim): a dashed
        // Danger ring with a cross at the reticle and "No valid ground". After an order it fades out briefly.
        static bool previewOn, previewValid;
        static Vector3 previewAt;
        static string previewName;
        static float previewFade = -1f;
        public static void Preview(Vector3 at, string order, bool valid) { previewOn = true; previewAt = at; previewName = order; previewValid = valid; previewFade = -1f; }
        public static void PreviewOrdered() { previewFade = Time.unscaledTime + 0.8f; }
        public static void ClearPreview() { if (previewFade < 0f) previewOn = false; }
        static Texture2D ringTex, dashTex, crossTex;

        static void DrawPreview(Camera cam, float scale)
        {
            float alpha = 1f;
            if (previewFade >= 0f)
            {
                alpha = Mathf.Clamp01((previewFade - Time.unscaledTime) / 0.8f);
                if (alpha <= 0f) { previewOn = false; previewFade = -1f; return; }
            }
            if (ringTex == null) { ringTex = Tex.Ring(128, 5f, false); dashTex = Tex.Ring(128, 5f, true); crossTex = Tex.Plus(32); }
            Vector2 p; float w, h;
            if (previewValid)
            {
                var sp = cam.WorldToScreenPoint(previewAt);
                if (sp.z <= 0f) return;
                p = new Vector2(sp.x, Screen.height - sp.y);
                // Projected ground ring: its on-screen width and tilt from two world offsets, kept readable at range.
                float r = 3f;
                var right = cam.transform.right; right.y = 0f; right.Normalize();
                var fwd = Vector3.Cross(right, Vector3.up);
                float pw = (cam.WorldToScreenPoint(previewAt + right * r) - cam.WorldToScreenPoint(previewAt - right * r)).magnitude;
                float ph = (cam.WorldToScreenPoint(previewAt + fwd * r) - cam.WorldToScreenPoint(previewAt - fwd * r)).magnitude;
                w = Mathf.Clamp(pw, 70f * scale, 170f * scale);
                h = w * Mathf.Clamp(pw > 0f ? ph / pw : 0.3f, 0.22f, 1f);
            }
            else { p = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f); w = 110f * scale; h = w * 0.32f; }
            var rect = new Rect(p.x - w / 2f, p.y - h / 2f, w, h);
            var tex = previewValid ? ringTex : dashTex;
            GUI.color = Theme.Shadow(0.5f * alpha); GUI.DrawTexture(new Rect(rect.x - 2, rect.y - 2, rect.width + 4, rect.height + 4), tex);
            GUI.color = Theme.Alpha(previewValid ? Theme.TextPrimary : Theme.Danger, alpha); GUI.DrawTexture(rect, tex);
            if (!previewValid)
            {
                var oldM = GUI.matrix; float cs = 22f * scale; var cp = new Vector2(p.x, p.y - h / 2f - cs * 0.8f);
                GUIUtility.RotateAroundPivot(45f, cp);
                GUI.DrawTexture(new Rect(cp.x - cs / 2f, cp.y - cs / 2f, cs, cs), crossTex);
                GUI.matrix = oldM;
            }
            string text = previewValid ? WheelModel.MarkerLabel(previewName, Vector3.Distance(cam.transform.position, previewAt), true) : "No valid ground";
            label.fontSize = Mathf.RoundToInt(Tokens.TypeScale.SmallStatus * scale);
            var lr = new Rect(p.x - 160 * scale, p.y + h / 2f + 4 * scale, 320 * scale, 24 * scale);
            label.normal.textColor = Theme.Shadow(0.8f * alpha); GUI.Label(new Rect(lr.x + 1, lr.y + 1, lr.width, lr.height), text, label);
            label.normal.textColor = Theme.Alpha(previewValid ? Theme.TextPrimary : Theme.Danger, alpha); GUI.Label(lr, text, label);
        }

        public static void Draw(bool showDistance)
        {
            Prune();
            if (markers.Count == 0 && !previewOn && !SquadTactics.Showing) return;
            var cam = Cam();
            if (cam == null) return;
            Styles();
            float scale = Screen.height / 1080f;
            float life = Plugin.Instance.MarkerLifetime;
            int team = MyTeam();
            var oldC = GUI.color;

            for (int i = 0; i < markers.Count; i++)
            {
                var m = markers[i];
                bool enemy = (m.vehicle != null && m.vehicle.ownerTeam >= 0 && m.vehicle.ownerTeam != team) || m.actor != null || m.hostile;
                var kind = WheelModel.KindOf(m.vehicle != null || m.isFollow, m.actor != null, enemy);
                Color col = m.mine || m.hostile ? Theme.Danger : TintColor(WheelModel.TintOf(kind), m.vehicle != null ? m.vehicle.ownerTeam : team);
                float alpha = WheelModel.LifeAlpha(life, Time.time - m.placed);
                Vector3 pos = m.Position;
                string text = WheelModel.MarkerLabel(m.name ?? (i + 1).ToString(), Vector3.Distance(cam.transform.position, pos), showDistance);
                DrawOne(cam, pos, WheelModel.MarkerSize(kind) * scale, col, alpha, text, scale, true, TacticalArt.MarkerArt(kind));
            }
            if (SquadTactics.Showing)      // soldier orders wheel open: who is posted where
                foreach (var post in SquadTactics.Posts)
                    DrawOne(cam, post.At + Vector3.up, WheelModel.MarkerSize(MarkerKind.FriendlyVehicle) * scale, TintColor(MarkerTint.Team, team), post.InPlace ? 1f : 0.6f,
                        WheelModel.MarkerLabel(post.Actor.name, Vector3.Distance(cam.transform.position, post.At), showDistance), scale, true, TacticalArt.Friendly);
            if (previewOn) DrawPreview(cam, scale);
            GUI.color = oldC;
        }

        static Color TintColor(MarkerTint t, int team)
        {
            switch (t)
            {
                case MarkerTint.Danger: return Theme.Danger;
                case MarkerTint.Team: return team == 1 ? Theme.TeamRaven : team == 0 ? Theme.TeamEagle : Theme.TeamNeutral;
                default: return Theme.TextPrimary;
            }
        }

        static void DrawOne(Camera cam, Vector3 pos, float s, Color col, float alpha, string text, float scale, bool edge, string art = null)
        {
            float margin = 40f * scale + s;
            Vector3 sp = VehicleMotion.WorldToScreen(cam, pos);
            bool behind = sp.z < 0f;
            float x = sp.x - Screen.width * 0.5f, y = sp.y - Screen.height * 0.5f;   // y up, from the centre
            float hw = Screen.width * 0.5f - margin, hh = Screen.height * 0.5f - margin;
            bool on = ObjectiveModel.OnScreen(x, y, behind, hw, hh);
            if (!on && !edge) return;
            var oldM = GUI.matrix;
            Vector2 p, labelAt;
            if (on)
            {
                p = new Vector2(Screen.width * 0.5f + x, Screen.height * 0.5f - y);
                // Lucide Tactical 2.0 (15 Dec): waypoint pin / enemy unit / friendly unit over the library backing; the
                // icons sit inside a 24-unit grid with a 2-unit margin, so they draw 1.2x the old diamond box.
                var tex = art != null ? Icons.Tex(TacticalArt.Art(art)) : null;
                if (tex != null)
                {
                    float ts = s * 1.2f;
                    var ir = new Rect(p.x - ts / 2, p.y - ts / 2, ts, ts);
                    var back = Icons.Tex(TacticalArt.Backing(TacticalArt.Art(art)));
                    if (back != null) { GUI.color = Theme.Shadow(0.55f * alpha); GUI.DrawTexture(ir, back); }
                    GUI.color = Theme.Alpha(col, alpha);
                    GUI.DrawTexture(ir, tex);
                }
                else
                {
                    GUI.color = Theme.Alpha(col, alpha);
                    GUI.DrawTexture(new Rect(p.x - s / 2, p.y - s / 2, s, s), diamond);   // the texture is already a diamond
                }
                labelAt = new Vector2(p.x, p.y + s * 0.8f);
            }
            else
            {
                float ex, ey;
                ObjectiveModel.EdgePoint(x, y, behind, hw, hh, out ex, out ey);
                p = new Vector2(Screen.width * 0.5f + ex, Screen.height * 0.5f - ey);
                float a = 90f - Mathf.Atan2(ey, ex) * Mathf.Rad2Deg;        // chevron art points up; GUI rotation is clockwise
                float cs = 30f * scale;
                GUIUtility.RotateAroundPivot(a, p);
                GUI.color = Theme.Alpha(col, alpha);
                GUI.DrawTexture(new Rect(p.x - cs / 2, p.y - cs / 2, cs, cs), chevron);
                GUI.matrix = oldM;
                float len = Mathf.Sqrt(ex * ex + ey * ey);
                float back = cs * 0.5f + 18f * scale;
                labelAt = len > 0f ? new Vector2(p.x - ex / len * back, p.y + ey / len * back - 10f * scale) : p;
            }
            if (string.IsNullOrEmpty(text)) return;
            label.fontSize = Mathf.RoundToInt(Tokens.TypeScale.SmallStatus * scale);
            var r = new Rect(labelAt.x - 160 * scale, labelAt.y, 320 * scale, 24 * scale);
            var shadow = r; shadow.x += 1; shadow.y += 1;
            label.normal.textColor = Theme.Shadow(0.8f * alpha); GUI.Label(shadow, text, label);
            label.normal.textColor = Theme.Alpha(Theme.TextPrimary, alpha); GUI.Label(r, text, label);
        }

        static Texture2D chevron;

        static void Styles()
        {
            if (diamond != null) return;
            diamond = Objectives.DiamondTex(false);
            chevron = Objectives.ChevronTex();
            label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold };
        }
    }
}
