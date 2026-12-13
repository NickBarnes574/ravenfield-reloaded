// UX-04 deployment refinement (proposal 6): live preview of the selected spawn point in the spawn panel's fixed 16:9
// box. The game has no spawn camera, so this is one extra Unity camera, created on first use and reused: never
// enabled (it would render every frame), rendered by hand into one 480 x 270 render texture at most 15 times a
// second, only while the deploy screen is open and showing a destination. A new destination waits 150 ms (rapid
// switching renders nothing) and the old frame is hidden at once, so a stale picture is never labelled LIVE.
// Visual only: no AudioListener, no scripts, no HUD; it never moves the player's camera or touches the world.
// Teardown: DeployReset destroys the camera and releases the texture (new map / layout off); Interface.
// DeploySpawnPreview off, Spec Ops or no destination = the placeholder. Debug: a "[SpawnPreview]" line every 10 s
// while the screen is open (frame time, render time, renders, live or not) for the performance comparison.
using System.Diagnostics;
using BepInEx.Configuration;
using UnityEngine;
using Tac = RavenfieldController.Theme.Tactical;

namespace RavenfieldController
{
    internal static partial class Screens
    {
        static ConfigEntry<bool> spawnPreview;
        const int PreviewW = 480, PreviewH = 270;
        const float PreviewInterval = 1f / 15f, PreviewDebounce = 0.15f;

        static Camera previewCam;
        static RenderTexture previewRT;
        static SpawnPoint previewFor, previewWant;
        static float previewWantAt, previewNextAt;
        static bool previewFailed, previewLive;
        static readonly Stopwatch previewWatch = new Stopwatch();
        static float perfAt; static int perfFrames, perfRenders; static double perfFrameMs, perfRenderMs; static int perfLiveFrames;

        static void SpawnPreviewTick(SpawnPoint sp)
        {
            if (previewBox == null) return;
            bool open = LoadoutUi.IsOpen() && previewBox.gameObject.activeInHierarchy && !pickerOpen;
            bool on = spawnPreview == null || spawnPreview.Value;
            PreviewPerf(open);
            if (!open || !on || sp == null || previewFailed || SpecOpsDeploy)
            {
                PreviewShow(false, !on ? "PREVIEW OFF" : "PREVIEW UNAVAILABLE");
                previewFor = previewWant = null;
                return;
            }
            float now = Time.unscaledTime;
            if (sp != previewWant) { previewWant = sp; previewWantAt = now + PreviewDebounce; PreviewShow(false, ""); return; }
            if (now < previewWantAt) return;
            if (previewFor != sp)
            {
                if (!PreviewPlace(sp)) { PreviewShow(false, "PREVIEW UNAVAILABLE"); return; }
                previewFor = sp; previewNextAt = 0f;
            }
            if (now < previewNextAt) return;
            previewNextAt = now + PreviewInterval;
            try
            {
                previewWatch.Reset(); previewWatch.Start();
                previewCam.Render();
                previewWatch.Stop();
                perfRenders++; perfRenderMs += previewWatch.Elapsed.TotalMilliseconds;
                PreviewShow(true, "");
            }
            catch (System.Exception e)
            {
                previewFailed = true;   // until the next map: placeholder, deploy unaffected
                Plugin.Log.LogWarning("[SpawnPreview] render failed, placeholder for this map: " + e.Message);
                PreviewShow(false, "PREVIEW UNAVAILABLE");
            }
        }

        static void PreviewShow(bool live, string note)
        {
            previewLive = live;
            if (previewImage != null)
            {
                if (live && previewImage.texture != previewRT) previewImage.texture = previewRT;
                if (previewImage.enabled != live) previewImage.enabled = live;
            }
            if (previewNote != null && previewNote.text != note) previewNote.text = note;
            if (previewTag != null) SetActive(previewTag.transform.parent.gameObject, live);
        }

        // Camera above and behind the point, looking across it toward the middle of the battlefield (the mean of all
        // spawn points), lifted clear of the ground and pulled in front of anything between it and the point.
        static bool PreviewPlace(SpawnPoint sp)
        {
            try
            {
                if (sp == null || sp.transform == null) return false;
                if (!PreviewEnsure()) return false;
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
                Vector3 cam = p - dir * 26f + Vector3.up * 16f;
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
            if (previewCam != null && previewRT != null && previewRT.IsCreated()) return true;
            var main = Camera.main;
            if (main == null) foreach (var c in Camera.allCameras) if (c != null && c.enabled && c.targetTexture == null) { main = c; break; }
            if (previewRT == null)
            {
                previewRT = new RenderTexture(PreviewW, PreviewH, 24, RenderTextureFormat.Default) { name = "RF Spawn Preview", antiAliasing = 1 };
                previewRT.Create();
            }
            else if (!previewRT.IsCreated()) previewRT.Create();
            if (previewCam == null)
            {
                var go = new GameObject("RF Spawn Preview Camera");
                previewCam = go.AddComponent<Camera>();
                if (main != null) previewCam.CopyFrom(main);
                previewCam.enabled = false;
                previewCam.targetTexture = previewRT;
                previewCam.fieldOfView = 55f; previewCam.nearClipPlane = 0.3f; previewCam.farClipPlane = Mathf.Max(800f, main != null ? Mathf.Min(main.farClipPlane, 2500f) : 1500f);
                previewCam.depth = -50f; previewCam.allowHDR = false; previewCam.allowMSAA = false; previewCam.useOcclusionCulling = true;
                // Not the player's first-person arms / weapon or any interface layer.
                foreach (var layer in new[] { "FirstPerson", "First Person", "UI", "Weapon" })
                {
                    int l = LayerMask.NameToLayer(layer);
                    if (l >= 0) previewCam.cullingMask &= ~(1 << l);
                }
                Plugin.Log.LogInfo("[SpawnPreview] camera created (" + PreviewW + "x" + PreviewH + ", " + Mathf.RoundToInt(1f / PreviewInterval) + " fps max, copied from " + (main != null ? main.name : "none") + ")");
            }
            return true;
        }

        static void PreviewPerf(bool open)
        {
            if (!open) { perfAt = 0f; return; }
            float now = Time.unscaledTime;
            if (perfAt == 0f) { perfAt = now + 10f; perfFrames = perfRenders = perfLiveFrames = 0; perfFrameMs = perfRenderMs = 0; return; }
            perfFrames++; perfFrameMs += Time.unscaledDeltaTime * 1000.0;
            if (previewLive) perfLiveFrames++;
            if (now < perfAt) return;
            Plugin.Log.LogInfo("[SpawnPreview] 10s: setting=" + (spawnPreview == null || spawnPreview.Value ? "on" : "off") + " live frames " + perfLiveFrames + "/" + perfFrames
                + ", frame " + (perfFrames > 0 ? perfFrameMs / perfFrames : 0).ToString("0.00") + " ms (" + (perfFrameMs > 0 ? 1000.0 * perfFrames / perfFrameMs : 0).ToString("0") + " fps)"
                + ", renders " + perfRenders + " avg " + (perfRenders > 0 ? perfRenderMs / perfRenders : 0).ToString("0.00") + " ms CPU"
                + ", rt " + (previewRT != null ? PreviewW + "x" + PreviewH : "none"));
            perfAt = now + 10f; perfFrames = perfRenders = perfLiveFrames = 0; perfFrameMs = perfRenderMs = 0;
        }

        static void PreviewTeardown()
        {
            if (previewCam != null) { previewCam.targetTexture = null; Object.Destroy(previewCam.gameObject); }
            previewCam = null;
            if (previewRT != null) { previewRT.Release(); Object.Destroy(previewRT); }
            previewRT = null;
            previewFor = previewWant = null; previewFailed = false; previewLive = false; perfAt = 0f;
        }
    }
}
