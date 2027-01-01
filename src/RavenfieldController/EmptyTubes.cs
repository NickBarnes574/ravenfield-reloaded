// Empty launchers on the ground: what you threw away after the shot (GunSpec.Rocket.Thrown). Only to look at. They have no colliders,
// so nothing trips over them, hides behind them or hits them: they fall by themselves, lie down on the ground and go after a while.
// The lever of a thrown grenade does the same (Grenades.cs).
using System.Collections.Generic;
using UnityEngine;

namespace RavenfieldController
{
    internal static class EmptyTubes
    {
        const int Most = 6, MostSmall = 12, Ground = 1; const float Lasts = 90f, Fall = 9.81f, Half = 0.055f, LayDown = 9f;      // Half: of its thickness, metres; LayDown: how fast it turns flat once it is down
        class Tube { public Transform T; public Vector3 Speed; public Quaternion Flat; public float Born, Half = EmptyTubes.Half, Lasts = EmptyTubes.Lasts, Spin = 120f; public bool Down, Small; }
        static readonly List<Tube> tubes = new List<Tube>();

        // gun: a whole one (GunKit.Show), without: the piece an empty one doesn't have. Its zero is the muzzle, its rear end lies rear metres behind that.
        public static void Drop(GameObject gun, string without, float rear, Transform eye)
        {
            var full = gun.transform.Find(without); if (full != null) full.gameObject.SetActive(false);
            var middle = new GameObject("Reloaded empty tube").transform; gun.transform.SetParent(middle, false); gun.transform.localPosition = new Vector3(0f, 0f, rear * 0.5f);      // it turns around its middle
            var ahead = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized; var side = Vector3.Cross(Vector3.up, ahead);
            middle.position = eye.position + side * 0.45f - Vector3.up * 0.55f + ahead * 0.1f; middle.rotation = Quaternion.LookRotation(ahead) * Quaternion.Euler(25f, 20f, 60f);
            Add(new Tube { T = middle, Speed = side * 1.6f + ahead * 0.5f, Born = Time.time });
        }
        // Something small: half of its thickness, how long it stays.
        public static void Toss(Transform what, Vector3 speed, float half, float lasts) { Add(new Tube { T = what, Speed = speed, Born = Time.time, Half = half, Lasts = lasts, Spin = 900f, Small = true }); }

        static void Add(Tube t)
        {
            tubes.Add(t); if (tubes.FindAll(x => x.Small == t.Small).Count <= (t.Small ? MostSmall : Most)) return;
            int first = tubes.FindIndex(x => x.Small == t.Small); if (tubes[first].T != null) Object.Destroy(tubes[first].T.gameObject); tubes.RemoveAt(first);
        }

        public static void Tick()
        {
            for (int i = tubes.Count - 1; i >= 0; i--)
            {
                var t = tubes[i]; if (t.T == null) { tubes.RemoveAt(i); continue; }                  // gone with its map
                if (Time.time - t.Born > t.Lasts) { Object.Destroy(t.T.gameObject); tubes.RemoveAt(i); continue; }
                if (t.Down) { if (Time.time - t.Born < 10f) t.T.rotation = Quaternion.Slerp(t.T.rotation, t.Flat, 1f - Mathf.Exp(-LayDown * Time.deltaTime)); continue; }
                t.Speed += Vector3.down * Fall * Time.deltaTime; var from = t.T.position; var step = t.Speed * Time.deltaTime; RaycastHit hit;
                if (!Physics.Raycast(from, step.normalized, out hit, step.magnitude + t.Half, Ground, QueryTriggerInteraction.Ignore)) { t.T.position = from + step; t.T.Rotate(Vector3.up, t.Spin * Time.deltaTime, Space.World); continue; }
                if (hit.normal.y < 0.5f) { t.Speed = new Vector3(0f, Mathf.Min(0f, t.Speed.y), 0f); continue; }      // a wall: straight down from here
                t.T.position = hit.point + hit.normal * t.Half; var along = Vector3.ProjectOnPlane(t.T.forward, hit.normal); if (along.sqrMagnitude < 0.01f) along = Vector3.Cross(hit.normal, Vector3.right);
                t.Flat = Quaternion.LookRotation(along.normalized, hit.normal) * Quaternion.Euler(0f, 0f, 90f); t.Down = true;      // on its side: the sights and the shoulder stop lie beside it
            }
        }
    }
}
