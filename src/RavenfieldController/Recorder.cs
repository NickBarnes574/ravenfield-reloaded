// Screen recordings with game sound, made by the game itself so they work the same on every system: hold Share (or F6) to
// start, press it to stop. They go next to the reference pictures (RefPictures.cs) and are deleted with them.
// The picture is scaled down on the graphics card, fetched without waiting for it, and packed and written on a thread of
// its own, so the game loses little time. What comes too late is left out; the picture before stays up instead.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace RavenfieldController
{
    internal static class Recorder
    {
        const int Height = 720, Fps = 30, Quality = 75, Buffers = 8;
        const float MaxSeconds = 300f, LastFramesSeconds = 1f;

        sealed class Shot { public int Slot; public byte[] Data; }

        static Action<RenderTexture> grab;
        static Func<Array, GraphicsFormat, uint, uint, uint, int, byte[]> jpeg;
        static RenderTexture full, small;
        static Texture2D slow;          // where the card can't be asked without waiting (OpenGL, the Linux build)
        static readonly Queue<Shot> todo = new Queue<Shot>();
        static readonly Stack<byte[]> free = new Stack<byte[]>();
        static Thread writer;
        static volatile bool ending;
        static volatile string error;
        static volatile int packed, late;
        static long bytes;
        static string path;
        static int width, slot, pending, session;
        static float start, stopAt;
        static RecorderEars ears;
        static float nextEars;
        static bool quitHooked;

        public static bool On { get; private set; }        // pictures are being taken
        public static bool Busy => writer != null;         // recording, or still writing the end

        public static void Start(string file)
        {
            if (Busy) return;
            try
            {
                if (grab == null)
                {
                    var g = Type.GetType("UnityEngine.ScreenCapture, UnityEngine.ScreenCaptureModule").GetMethod("CaptureScreenshotIntoRenderTexture", new[] { typeof(RenderTexture) });
                    var j = Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule").GetMethod("EncodeArrayToJPG");
                    jpeg = (Func<Array, GraphicsFormat, uint, uint, uint, int, byte[]>)Delegate.CreateDelegate(typeof(Func<Array, GraphicsFormat, uint, uint, uint, int, byte[]>), j);
                    grab = (Action<RenderTexture>)Delegate.CreateDelegate(typeof(Action<RenderTexture>), g);
                }
                if (!quitHooked) { quitHooked = true; Application.quitting += Quit; }
                path = file; error = null; ending = false; slot = -1; pending = packed = late = 0; bytes = 0; session++;
                width = Mathf.RoundToInt(Height * (float)Screen.width / Screen.height / 16f) * 16;
                small = new RenderTexture(width, Height, 0, RenderTextureFormat.ARGB32);
                free.Clear(); todo.Clear();
                for (int i = 0; i < Buffers; i++) free.Push(new byte[width * Height * 4]);
                int rate = AudioSettings.outputSampleRate, w = width;
                RecorderEars.Begin(rate);
                writer = new Thread(() => Write(file, w, rate)) { IsBackground = true, Name = "Reloaded recorder", Priority = System.Threading.ThreadPriority.BelowNormal };
                writer.Start();
                start = Time.realtimeSinceStartup; nextEars = 0f; On = true;
                Plugin.Instance.StartCoroutine(Frames());
                Plugin.Pad.Rumble(0.3f, 0.6f, 150);
                Plugin.Log.LogInfo("[Recorder] started " + width + "x" + Height + ", sound " + rate + " Hz, " + (SystemInfo.supportsAsyncGPUReadback ? "asynchronous" : "waiting") + " readback: " + file);
            }
            catch (Exception e)
            {
                On = false; ending = true; Plugin.Log.LogWarning("[Recorder] can't record: " + e);
                Say("Recording not possible", "", false);
            }
        }

        public static void Stop()
        {
            if (!On) return;
            On = false; stopAt = Time.realtimeSinceStartup;
            Deaf();
            Plugin.Pad.Rumble(0.2f, 0.4f, 80);
        }

        // Every frame: where the sound is heard, the limits, and the end of a recording.
        public static void Tick()
        {
            if (!Busy) return;
            float now = Time.realtimeSinceStartup;
            if (On)
            {
                if (now >= nextEars) { nextEars = now + 0.5f; Listen(); }
                if (now - start > MaxSeconds || Interlocked.Read(ref bytes) > AviWriter.MaxBytes || error != null) Stop();
                return;
            }
            if (pending <= 0 || now - stopAt > LastFramesSeconds) ending = true;
            if (writer.IsAlive) return;
            writer = null;
            session++;    // a picture still on its way is for nothing
            if (small != null) { small.Release(); UnityEngine.Object.Destroy(small); small = null; }
            if (full != null) { full.Release(); UnityEngine.Object.Destroy(full); full = null; }
            if (slow != null) { UnityEngine.Object.Destroy(slow); slow = null; }
            free.Clear(); todo.Clear();
            if (error != null) { Plugin.Log.LogWarning("[Recorder] " + error); Say("Recording not saved", "", false); return; }
            string length = Clock(stopAt - start);
            Plugin.Log.LogInfo("[Recorder] saved " + length + ", " + packed + " pictures, " + late + " left out, " + (Interlocked.Read(ref bytes) >> 20) + " MB: " + path);
            Say("Recording saved", length, true);
        }

        static void Say(string title, string detail, bool good) =>
            Toast.Show(new Notice { Title = title, Detail = detail, Key = "picture", Tone = good ? NoticeTone.Good : NoticeTone.Bad, Icon = good ? IconId.Check : IconId.Info });

        static string Clock(float s) => (int)s / 60 + ":" + ((int)s % 60).ToString("00");

        static readonly WaitForEndOfFrame endOfFrame = new WaitForEndOfFrame();
        static IEnumerator Frames()
        {
            while (true)
            {
                yield return endOfFrame;
                if (!On) yield break;
                try { Shoot(); }
                catch (Exception e) { error = "picture: " + e; }
            }
        }

        static void Shoot()
        {
            int s = (int)((Time.realtimeSinceStartup - start) * Fps);
            if (s <= slot) return;
            slot = s;
            byte[] to = null;
            lock (todo) if (free.Count > 0) to = free.Pop();
            if (to == null) { late++; return; }
            if (full == null || full.width != Screen.width || full.height != Screen.height)
            {
                if (full != null) { full.Release(); UnityEngine.Object.Destroy(full); }
                full = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            }
            grab(full);
            var active = RenderTexture.active;
            if (SystemInfo.graphicsUVStartsAtTop) Graphics.Blit(full, small, new Vector2(1f, -1f), new Vector2(0f, 1f));   // Direct3D hands it over upside down (KitBackdrop)
            else Graphics.Blit(full, small);
            if (SystemInfo.supportsAsyncGPUReadback)
            {
                int mine = session;
                pending++;
                AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, r =>
                {
                    if (mine != session) return;
                    pending--;
                    if (r.hasError) { late++; lock (todo) free.Push(to); return; }
                    r.GetData<byte>().CopyTo(to);
                    Hand(s, to);
                });
            }
            else
            {
                if (slow == null) slow = new Texture2D(width, Height, TextureFormat.RGBA32, false);
                RenderTexture.active = small;
                slow.ReadPixels(new Rect(0, 0, width, Height), 0, 0, false);
                slow.GetRawTextureData<byte>().CopyTo(to);
                Hand(s, to);
            }
            RenderTexture.active = active;
        }

        static void Hand(int s, byte[] data) { lock (todo) { todo.Enqueue(new Shot { Slot = s, Data = data }); Monitor.Pulse(todo); } }

        // The writer's thread.
        static void Write(string file, int w, int rate)
        {
            try
            {
                using (var f = new FileStream(file, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16))
                {
                    var avi = new AviWriter(f, w, Height, Fps, rate);
                    var silence = new byte[rate];
                    while (true)
                    {
                        Shot s = null;
                        lock (todo)
                        {
                            if (todo.Count == 0 && !ending) Monitor.Wait(todo, 50);
                            if (todo.Count > 0) s = todo.Dequeue();
                        }
                        if (s == null) { if (ending) break; continue; }
                        var j = jpeg(s.Data, GraphicsFormat.R8G8B8A8_UNorm, (uint)w, Height, 0, Quality);
                        lock (todo) free.Push(s.Data);
                        while (avi.Frames < s.Slot) avi.Video(null);
                        avi.Video(j);
                        packed++;
                        int got; var sound = RecorderEars.Take(out got);
                        avi.Audio(sound, got);
                        for (long gap = AviWriter.Gap(avi.Frames, Fps, rate, avi.Samples) * 4; gap > 0; gap -= silence.Length) avi.Audio(silence, (int)Math.Min(gap, silence.Length / 4 * 4));
                        Interlocked.Exchange(ref bytes, avi.Bytes);
                    }
                    avi.Finish();
                }
            }
            catch (Exception e) { error = "writing: " + e; }
        }

        // The sound goes past the scene's AudioListener, and which one that is changes (menu, deploy camera, player).
        static void Listen()
        {
            if (ears != null && ears.Live) return;
            Deaf();
            foreach (var l in UnityEngine.Object.FindObjectsOfType<AudioListener>())
                if (l.isActiveAndEnabled) { ears = l.gameObject.AddComponent<RecorderEars>(); ears.Of = l; break; }
        }
        static void Deaf() { if (ears != null) UnityEngine.Object.Destroy(ears); ears = null; }

        // The game closes: what is there is kept.
        static void Quit()
        {
            if (!Busy) return;
            On = false; ending = true;
            if (!writer.Join(3000)) Plugin.Log.LogWarning("[Recorder] the game closed before the recording was finished");
        }

        static GUIStyle text;
        // Plugin.OnGUI, last. In the recording too, on purpose: the time helps to find a moment again.
        public static void Draw()
        {
            if (!On || Event.current.type != EventType.Repaint) return;
            if (text == null) { text = new GUIStyle(ImguiKit.Label) { fontSize = Tokens.TypeScale.Secondary, alignment = TextAnchor.MiddleLeft, richText = false }; text.normal.textColor = Theme.TextPrimary; }
            float scale = Screen.height / 1080f, t = Time.realtimeSinceStartup - start;
            var old = GUI.matrix; var color = GUI.color;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            var c = new GUIContent("REC " + Clock(t) + (t < 5f ? "  ·  press again to stop" : ""));
            const float dot = Tokens.Space.M;
            float w = text.CalcSize(c).x + dot + 3f * Tokens.Space.M, h = text.lineHeight + 2f * Tokens.Space.S;
            var r = new Rect(Screen.width / scale - w - Tokens.Space.L, Tokens.Space.L, w, h);
            GUI.color = Color.white;
            ImguiKit.Raised(r, Theme.Background, 0.94f, Tokens.Metrics.SmallRadius);
            ImguiKit.Raised(new Rect(r.x + Tokens.Space.M, r.center.y - dot / 2f, dot, dot), Theme.Danger, 1f, dot / 2f, false);
            GUI.Label(new Rect(r.x + 2f * Tokens.Space.M + dot, r.y, w, h), c, text);
            GUI.matrix = old; GUI.color = color;
        }
    }

    // Copies what the listener hears (Unity calls this on its sound thread) until the writer takes it. Changes nothing in it.
    internal class RecorderEars : MonoBehaviour
    {
        public AudioListener Of;
        public bool Live => Of != null && Of.isActiveAndEnabled;

        static readonly object door = new object();
        static byte[] heard = new byte[0], other = new byte[0];
        static int length;

        public static void Begin(int rate) { lock (door) { heard = new byte[rate * 4 * 2]; other = new byte[rate * 4 * 2]; length = 0; } }   // two seconds

        // Everything heard since the last call, 16-bit stereo. Good until the next call.
        public static byte[] Take(out int size)
        {
            lock (door) { var full = heard; size = length; heard = other; other = full; length = 0; return full; }
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            lock (door)
                for (int i = 0; i + channels <= data.Length && length + 4 <= heard.Length; i += channels)
                {
                    Put(data[i]); Put(data[channels > 1 ? i + 1 : i]);   // surround: front left and right
                }
        }

        static void Put(float v)
        {
            int s = (int)((v < -1f ? -1f : v > 1f ? 1f : v) * 32767f);
            heard[length++] = (byte)s; heard[length++] = (byte)(s >> 8);
        }
    }
}
