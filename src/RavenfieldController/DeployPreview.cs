// UX-04 deployment refinement (proposal 6), revised after Nick's 0.82.8 run (13 Dec): a still picture of each spawn
// point, taken once per match, filling the width of the spawn panel's preview box (no LIVE label). 0.82.8's live
// camera measured 13-15 ms of CPU per render on the laptop, so live rendering was dropped; a picture per point is
// rendered once, one point per frame, when the deploy screen first shows the points (during the first-deploy
// curtain), and kept for the match. One reusable camera renders into one shared texture with a depth buffer; each
// point's picture is a copy without depth (PreviewW x PreviewH, about 0.7 MB each). Visual only: no AudioListener,
// no scripts, never the player's camera, nothing in the world changes. Teardown: DeployReset destroys the camera and
// releases every texture (new map / layout off). Interface.DeploySpawnPreview off, Spec Ops, no destination or a
// failed render = the placeholder; deploying never depends on it. Log: one "[SpawnPreview]" line per batch.
using System.Collections.Generic;
using System.Diagnostics;
using BepInEx.Configuration;
using UnityEngine;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        static ConfigEntry<bool> spawnPreview;
        const int PreviewW = 768, PreviewH = 256;   // 3:1 wide shot; the box shows the middle part that fits its shape

        static Camera previewCam;
        static RenderTexture previewWork;
        static readonly Dictionary<SpawnPoint, RenderTexture> previewShots = new Dictionary<SpawnPoint, RenderTexture>();
        static readonly HashSet<SpawnPoint> previewFailedFor = new HashSet<SpawnPoint>();
        static bool previewBroken;
        static readonly Stopwatch previewWatch = new Stopwatch();
        static int batchShots; static double batchMs;

        static void SpawnPreviewTick(SpawnPoint sp)
        {
            if (previewBox == null) return;
            bool open = LoadoutUi.IsOpen() && previewBox.gameObject.activeInHierarchy && !pickerOpen;
            bool on = spawnPreview == null || spawnPreview.Value;
            if (!on || previewBroken || SpecOpsDeploy) { PreviewShow(null, !on ? "PREVIEW OFF" : "PREVIEW UNAVAILABLE"); return; }
            // One missing picture per frame: the destination first, then the other points.
            if (open)
            {
                var next = sp != null && NeedsShot(sp) ? sp : null;
                if (next == null && ActorManager.instance != null && ActorManager.instance.spawnPoints != null)
                    foreach (var o in ActorManager.instance.spawnPoints) if (NeedsShot(o)) { next = o; break; }
                if (next != null) TakeShot(next);
                else if (batchShots > 0)
                {
                    Plugin.Log.LogInfo("[SpawnPreview] " + batchShots + " spawn point pictures in " + batchMs.ToString("0") + " ms CPU (avg " + (batchMs / batchShots).ToString("0.0") + " ms, one per frame), " + PreviewW + "x" + PreviewH + " each");
                    batchShots = 0; batchMs = 0;
                }
            }
            RenderTexture shot;
            if (sp != null && previewShots.TryGetValue(sp, out shot) && shot != null) PreviewShow(shot, "");
            else PreviewShow(null, sp == null ? "PREVIEW UNAVAILABLE" : previewFailedFor.Contains(sp) ? "PREVIEW UNAVAILABLE" : "");
        }

        static bool NeedsShot(SpawnPoint sp) => sp != null && !previewShots.ContainsKey(sp) && !previewFailedFor.Contains(sp);

        static void TakeShot(SpawnPoint sp)
        {
            try
            {
                if (!PreviewEnsure() || !PreviewPlace(sp)) { previewFailedFor.Add(sp); return; }
                previewWatch.Reset(); previewWatch.Start();
                previewCam.Render();
                var rt = new RenderTexture(PreviewW, PreviewH, 0, RenderTextureFormat.Default) { name = "RF Spawn Picture" };
                rt.Create();
                Graphics.Blit(previewWork, rt);
                previewWatch.Stop();
                previewShots[sp] = rt;
                batchShots++; batchMs += previewWatch.Elapsed.TotalMilliseconds;
            }
            catch (System.Exception e)
            {
                previewBroken = true;   // until the next map: placeholder, deploy unaffected
                Plugin.Log.LogWarning("[SpawnPreview] picture failed, placeholder for this map: " + e.Message);
            }
        }

        // The picture fills the box: cropped to the box's shape around the middle (cover), never stretched.
        static void PreviewShow(Texture tex, string note)
        {
            if (previewImage != null)
            {
                bool show = tex != null;
                if (show && previewImage.texture != tex) previewImage.texture = tex;
                if (show)
                {
                    var r = previewImage.rectTransform.rect;
                    float box = r.height > 1f ? r.width / r.height : 3f, pic = (float)PreviewW / PreviewH;
                    var uv = box >= pic ? new Rect(0f, 0.5f - pic / box / 2f, 1f, pic / box) : new Rect(0.5f - box / pic / 2f, 0f, box / pic, 1f);
                    if (previewImage.uvRect != uv) previewImage.uvRect = uv;
                }
                if (previewImage.enabled != show) previewImage.enabled = show;
            }
            if (previewNote != null && previewNote.text != note) previewNote.text = note;
        }

        // Camera above and behind the point, looking across it toward the middle of the battlefield (the mean of all
        // spawn points), lifted clear of the ground and pulled in front of anything between it and the point.
        static bool PreviewPlace(SpawnPoint sp)
        {
            try
            {
                if (sp == null || sp.transform == null) return false;
                Vector3 p = sp.transform.position;
                Vector3 mid = Vector3.zero; int n = 0;
                if (ActorManager.instance != null && ActorManager.instance.spawnPoints != null)
                    foreach (var o in ActorManager.instance.spawnPoints) if (o != null) { mid += o.transform.position; n++; }
                Vector3 dir = n > 1 ? mid / n - p : sp.transform.forward;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1f) dir = sp.transform.forward;
                dir.y = 0f; if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 look = p + dir * 18f + Vector3.up * 2f;
                Vector3 cam = p - dir * 30f + Vector3.up * 14f;
                RaycastHit hit;
                if (Physics.Raycast(cam + Vector3.up * 300f, Vector3.down, out hit, 600f, ~0, QueryTriggerInteraction.Ignore) && hit.point.y + 6f > cam.y)
                    cam.y = hit.point.y + 6f;
                Vector3 to = cam - (p + Vector3.up * 2f);
                if (Physics.Raycast(p + Vector3.up * 2f, to.normalized, out hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore))
                    cam = hit.point - to.normalized * 1.5f;
                if (float.IsNaN(cam.x) || float.IsNaN(cam.y) || float.IsNaN(cam.z)) return false;
                previewCam.transform.position = cam;
                previewCam.transform.rotation = Quaternion.LookRotation(look - cam, Vector3.up);
                return true;
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[SpawnPreview] place: " + e.Message); return false; }
        }

        static bool PreviewEnsure()
        {
            if (previewCam != null && previewWork != null && previewWork.IsCreated()) return true;
            var main = Camera.main;
            if (main == null) foreach (var c in Camera.allCameras) if (c != null && c.enabled && c.targetTexture == null) { main = c; break; }
            if (previewWork == null)
            {
                previewWork = new RenderTexture(PreviewW, PreviewH, 24, RenderTextureFormat.Default) { name = "RF Spawn Picture Work", antiAliasing = 1 };
                previewWork.Create();
            }
            else if (!previewWork.IsCreated()) previewWork.Create();
            if (previewCam == null)
            {
                var go = new GameObject("RF Spawn Picture Camera");
                previewCam = go.AddComponent<Camera>();
                if (main != null) previewCam.CopyFrom(main);
                previewCam.enabled = false;
                previewCam.targetTexture = previewWork;
                previewCam.aspect = (float)PreviewW / PreviewH;
                previewCam.fieldOfView = 34f;   // vertical; about 90 degrees across at 3:1
                previewCam.nearClipPlane = 0.3f; previewCam.farClipPlane = Mathf.Max(800f, main != null ? Mathf.Min(main.farClipPlane, 2500f) : 1500f);
                previewCam.depth = -50f; previewCam.allowHDR = false; previewCam.allowMSAA = false; previewCam.useOcclusionCulling = true;
                // Not the player's first-person arms / weapon or any interface layer.
                foreach (var layer in new[] { "FirstPerson", "First Person", "UI", "Weapon" })
                {
                    int l = LayerMask.NameToLayer(layer);
                    if (l >= 0) previewCam.cullingMask &= ~(1 << l);
                }
                Plugin.Log.LogInfo("[SpawnPreview] picture camera created (" + PreviewW + "x" + PreviewH + ", copied from " + (main != null ? main.name : "none") + ")");
            }
            return true;
        }

        static void PreviewTeardown()
        {
            if (previewCam != null) { previewCam.targetTexture = null; Object.Destroy(previewCam.gameObject); }
            previewCam = null;
            if (previewWork != null) { previewWork.Release(); Object.Destroy(previewWork); }
            previewWork = null;
            foreach (var rt in previewShots.Values) if (rt != null) { rt.Release(); Object.Destroy(rt); }
            previewShots.Clear(); previewFailedFor.Clear(); previewBroken = false; batchShots = 0; batchMs = 0;
        }
    }
}
