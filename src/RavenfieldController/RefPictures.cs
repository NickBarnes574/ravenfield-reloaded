// Reference pictures and recordings: a tap on the controller's Share button (or F6, Debug.ReviewShotKey) saves what is on
// screen, in a match or a menu; holding it starts a recording (Recorder.cs) and the next press stops that. They go to
// BepInEx/reference-pictures/<version>/, where Claude reads them, and belong to one build: the first start
// of another build deletes the older ones. Debug.ReviewShots turns it off.
using System;
using System.IO;
using System.Linq;
using BepInEx;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RavenfieldController
{
    internal static class RefPictures
    {
        const float WriteSeconds = 4f;   // a 4K picture on a slow disk
        static string waiting;           // a picture Unity is writing
        static float giveUp;
        static int taken;

        static string Root => Path.Combine(Paths.BepInExRootPath, "reference-pictures");
        static string Dir => Path.Combine(Root, Plugin.Version);

        // At startup: pictures of other builds go.
        public static void Clean()
        {
            try
            {
                if (!Directory.Exists(Root)) return;
                foreach (var old in ShareModel.OldBuilds(Directory.GetDirectories(Root).Select(d => Path.GetFileName(d)), Plugin.Version))
                {
                    string d = Path.Combine(Root, old);
                    var files = Saved(d);
                    foreach (var f in files) File.Delete(f);
                    if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d);
                    Plugin.Log.LogInfo("[Pictures] deleted " + files.Length + " of build " + old);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[Pictures] old pictures: " + e.Message); }
        }

        static string[] Saved(string dir) => Directory.GetFiles(dir, "*.png").Concat(Directory.GetFiles(dir, "*.avi")).ToArray();

        static readonly TapHoldModel press = new TapHoldModel(0.5f);
        static bool swallow;   // the press that stopped a recording does nothing else

        // Every frame with the button's state. The focus is the press's place: losing it cancels the press.
        public static void Button(bool down, string screen)
        {
            Recorder.Tick();
            if (!down) swallow = false;
            else if (Recorder.On && !press.Consumed) { swallow = true; Recorder.Stop(); }
            bool listening = Application.isFocused || !Plugin.Pad.IgnoreUnfocused;
            switch (press.Update(down && !swallow && listening, Time.realtimeSinceStartup, listening ? "on" : "off"))
            {
                case TapHoldEvent.Tap: Take(screen); break;
                case TapHoldEvent.Hold: if (!Recorder.Busy) Recorder.Start(Next(".avi", screen)); break;
            }
        }

        static string Next(string ending, string screen)
        {
            Directory.CreateDirectory(Dir);
            if (taken == 0) taken = Saved(Dir).Length;
            return Path.Combine(Dir, ShareModel.FileName(DateTime.Now, ++taken, ending, What(screen)));
        }

        static void Take(string screen)
        {
            if (waiting != null) return;
            string path = Next(".png", screen);
            Toast.HideThisFrame();       // "Picture saved" of the one before stays out of this one
            if (!ReviewShots.Save(path)) { Toast.Show("Picture not saved"); return; }
            waiting = path; giveUp = Time.unscaledTime + WriteSeconds;
        }

        // Says so only when the file is really there.
        public static void Tick()
        {
            if (waiting == null) return;
            bool there = File.Exists(waiting);
            if (!there && Time.unscaledTime < giveUp) return;
            if (there) { Toast.Show(new Notice { Title = "Picture saved", Detail = "Number " + taken + " of this build", Key = "picture", Tone = NoticeTone.Good, Icon = IconId.Check }); Plugin.Pad.Rumble(0.2f, 0.4f, 80); Plugin.Log.LogInfo("[Pictures] " + waiting); }
            else { Toast.Show(new Notice { Title = "Picture not saved", Key = "picture", Tone = NoticeTone.Bad, Icon = IconId.Info }); Plugin.Log.LogWarning("[Pictures] not written: " + waiting); }
            waiting = null;
        }

        // For the file name: the map, and the vehicle or gun in use, or the menu that is open.
        static string[] What(string screen)
        {
            string map = "", thing = "";
            try
            {
                if (GameManager.instance != null && GameManager.instance.ingame)
                {
                    map = SceneManager.GetActiveScene().name;
                    var a = ActorManager.instance != null ? ActorManager.instance.player : null;
                    if (a != null && !a.dead) thing = a.IsSeated() ? a.seat.vehicle.name : a.activeWeapon != null ? a.activeWeapon.name : "";
                }
            }
            catch { }   // only a name
            return new[] { map, thing.Replace("(Clone)", ""), screen == "Game" ? "" : screen };
        }
    }
}
