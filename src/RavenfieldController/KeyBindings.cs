// Key bindings and screen size inside our own Settings (menu rebuild step 1): reads and writes the game's own binds
// (SteelInput, keybinds.xml) and its own resolution option, so nothing is stored twice. Rows: KeyBindModel.
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

using TS = RavenfieldController.Tokens.TypeScale;

namespace RavenfieldController
{
    internal static class KeyBindings
    {
        static SteelInput.KeyBinds BindOf(KeyRow r) => (SteelInput.KeyBinds)Enum.Parse(typeof(SteelInput.KeyBinds), r.Bind);

        static string NameOf(SteelInput.Axis a, bool alt)
        {
            // Built by the game's short constructor an axis has no name, only its label ("Mouse X +").
            string axis = a.unityAxis;
            if (a.useUnityAxis && string.IsNullOrEmpty(axis)) { axis = a.PositiveLabel(); axis = axis.Substring(0, axis.Length - 2); }
            if (a.useUnityAxis) return KeyBindModel.AxisName(axis, a.invertUnityAxis, alt);
            var k = alt ? a.negKeyCode : a.posKeyCode;
            return k == KeyCode.None ? "" : k.ToString();
        }

        // The key's own name ("LeftShift"), "" when nothing is bound.
        public static string Key(KeyRow r) { try { return NameOf(SteelInput.GetInput(BindOf(r)), r.Alt); } catch { return ""; } }
        public static string Shown(KeyRow r) { string k = Key(r); return k.Length == 0 ? "Not bound" : PromptModel.KeyName(k); }

        static bool Default(KeyRow r, out SteelInput.Axis a)
        {
            a = default(SteelInput.Axis);
            var p = Options.instance != null ? Options.instance.defaultInputPreset : null;
            int i = p != null ? Array.IndexOf(p.dictionaryKeys, BindOf(r)) : -1;
            if (i < 0) return false;
            a = p.dictionaryValues[i];
            return true;
        }

        public static string DefaultShown(KeyRow r)
        {
            SteelInput.Axis a;
            if (!Default(r, out a)) return null;
            string k = NameOf(a, r.Alt);
            return k.Length == 0 ? "Not bound" : PromptModel.KeyName(k);
        }
        public static bool Changed(KeyRow r) { SteelInput.Axis a; return Default(r, out a) && NameOf(a, r.Alt) != Key(r); }

        // Both halves of a two-way bind go back: a mouse axis can't stand for one of them alone.
        public static void Reset(KeyRow r)
        {
            SteelInput.Axis a;
            if (!Default(r, out a)) return;
            var b = BindOf(r);
            if (a.useUnityAxis) SteelInput.BindUnityAxis(b, a.unityAxis, a.invertUnityAxis);
            else { SteelInput.BindPositiveKeyCode(b, a.posKeyCode); SteelInput.BindNegativeKeyCode(b, a.negKeyCode); }
            Save();
        }

        public static void ResetAll() { foreach (var r in KeyBindModel.Rows.Where(Changed).ToList()) Reset(r); }

        public static void Set(KeyRow r, KeyCode k)
        {
            if (r.Alt) SteelInput.BindNegativeKeyCode(BindOf(r), k); else SteelInput.BindPositiveKeyCode(BindOf(r), k);
            Save();
        }
        public static void Set(KeyRow r, string axis, float moved) { SteelInput.BindUnityAxis(BindOf(r), axis, KeyBindModel.Invert(r.Alt, moved)); Save(); }

        static void Save()
        {
            SteelInput.SaveConfiguration();
            // The game's own options page shows its labels from when it was built.
            var binders = Options.instance != null ? AccessTools.Field(typeof(Options), "inputBinders").GetValue(Options.instance) as SteelInputBinder[] : null;
            if (binders != null) foreach (var b in binders) try { b.UpdateLabels(); } catch { }
        }
    }

    // "Press a key": the next key, mouse button or wheel step becomes the action's key. Esc or B keeps the old one.
    internal class KeyCapture : KitScreen
    {
        public static readonly KeyCapture Instance = new KeyCapture();
        protected override bool Modal => true;
        protected override bool CoversFooter => true;
        public static bool Active => Instance.IsOpen;
        // Mouse movement (the game's axis units) that counts as meant: a small move on the way to a key doesn't.
        const float MouseFar = 20f;

        Text title, body;
        KeyRow row;
        Action done;
        int opened;
        bool taken, navEvents;
        Vector2 moved;
        static readonly KeyCode[] Keys = ((KeyCode[])Enum.GetValues(typeof(KeyCode))).Distinct().Where(k => KeyBindModel.Bindable(k.ToString())).ToArray();

        protected override void Build()
        {
            var p = Kit.Child("Panel", Body);
            var rt = (RectTransform)p.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(820, 240);   // as wide as ActionMenu's dialogs
            KitHousing.Round(p);
            title = Kit.Label(p.transform, "", TS.Heading, FontStyle.Bold, Theme.TextPrimary, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -92), new Vector2(-40, -36));
            body = Kit.Label(p.transform, "", TS.Body, FontStyle.Normal, Theme.TextSecondary, TextAnchor.UpperLeft, Vector2.zero, Vector2.one, new Vector2(40, 30), new Vector2(-40, -104));
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        public static void Show(KeyRow r, Action onDone)
        {
            var s = Instance;
            s.row = r; s.done = onDone; s.taken = false; s.moved = Vector2.zero; s.opened = Time.frameCount;
            s.Open();
            s.title.text = r.Label.ToUpperInvariant();
            s.body.text = (r.Mouse ? "Press a key or a mouse button, or move the mouse far in the direction you want." : "Press a key or a mouse button, or turn the mouse wheel.")
                + "\nNow: " + KeyBindings.Shown(r);
        }

        public override void OnShown()
        {
            if (EventSystem.current != null) { navEvents = EventSystem.current.sendNavigationEvents; EventSystem.current.sendNavigationEvents = false; }
        }
        public override void OnHidden()
        {
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = navEvents;
        }

        public override void Tick()
        {
            if (Kit.Top != this) return;
            if (taken)   // wait for the key to come up, so it doesn't also work the menu
            {
                if (Input.anyKey) return;
                Close();
                done?.Invoke();
                return;
            }
            if (Time.frameCount - opened < 3) return;
            foreach (var k in Keys) if (Input.GetKeyDown(k)) { KeyBindings.Set(row, k); Taken(); return; }
            float wheel = Input.GetAxisRaw("Mouse ScrollWheel");
            if (wheel != 0f) { KeyBindings.Set(row, "Mouse ScrollWheel", wheel); Taken(); return; }
            if (!row.Mouse) return;
            moved += new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
            bool x = Mathf.Abs(moved.x) >= Mathf.Abs(moved.y);
            float far = x ? moved.x : moved.y;
            if (Mathf.Abs(far) >= MouseFar) { KeyBindings.Set(row, x ? "Mouse X" : "Mouse Y", far); Taken(); }
        }

        void Taken()
        {
            taken = true;
            body.text = "Now: " + KeyBindings.Shown(row);
            var c = KeyBindModel.Clashes(row, KeyBindings.Key);
            Toast.Show(row.Label + ": " + KeyBindings.Shown(row) + (c.Count > 0 ? ", also used for " + string.Join(", ", c.Select(r => r.Label.ToLowerInvariant()).ToArray()) : ""));
        }

        // Every key belongs to the capture while it's open.
        public override bool OnBack() { if (!taken) Close(); return true; }
        public override bool OnPrimary() => true;
        public override bool OnTab(int dir) => true;
        public override bool OnDirection(Vector2 d) => true;
        public override void Prompts(List<KeyValuePair<string, string>> p, GameObject focus) { p.Add(new KeyValuePair<string, string>("B", "Cancel")); }
    }

    // The game's resolution option without its screen.
    internal static class ScreenSizes
    {
        const int KeepSeconds = 15;
        public static ScreenSize Now => new ScreenSize(Screen.width, Screen.height);
        public static List<ScreenSize> All() => ScreenSizeModel.List(Screen.resolutions.Select(r => new ScreenSize(r.width, r.height)), Now);
        // The game applies a new size only in the main menu.
        public static string Locked() => Plugin.SettingsContext == SettingsContext.InMatch ? "Can only change in the main menu" : null;

        public static void Try(ScreenSize s, Action refresh)
        {
            string why = Locked();
            if (why != null) { Toast.Show(why); return; }
            var old = Now;
            if (s.Is(old.W, old.H)) return;
            Put(s);
            ActionMenu.ShowTimed("Keep this resolution?", left => s + ". It goes back to " + old + " by itself in " + left + (left == 1 ? " second." : " seconds."),
                new List<KeyValuePair<string, Action>>
                {
                    new KeyValuePair<string, Action>("Keep", () => { Keep(s); refresh(); }),
                    new KeyValuePair<string, Action>("Go back", () => { Put(old); refresh(); }),
                }, KeepSeconds, () => { Put(old); refresh(); });
        }

        static OptionResolution Option() => Options.instance != null ? AccessTools.Field(typeof(Options), "resolutionOption").GetValue(Options.instance) as OptionResolution : null;
        static T Get<T>(OptionResolution o, string field) where T : class => AccessTools.Field(typeof(OptionResolution), field).GetValue(o) as T;

        static void Put(ScreenSize s)
        {
            Screen.SetResolution(s.W, s.H, Options.GetToggle(OptionToggle.Id.FullScreen));
            var o = Option();
            if (o != null && o.resolutionUpdated != null) o.resolutionUpdated.Invoke(s.W, s.H);   // the army preview's picture
        }

        // Stored where the game stores it, and its hidden list moved along: every later save of the options writes that list's entry.
        static void Keep(ScreenSize s)
        {
            PlayerPrefs.SetInt("d_ResolutionX", s.W);
            PlayerPrefs.SetInt("d_ResolutionY", s.H);
            PlayerPrefs.Save();
            var o = Option();
            if (o == null) return;
            var sizes = Get<List<int[]>>(o, "resolutions");
            var names = Get<List<string>>(o, "options");
            var list = Get<Dropdown>(o, "uiElement");
            if (sizes == null || list == null) return;
            int i = sizes.FindIndex(r => r[0] == s.W && r[1] == s.H);
            if (i < 0)
            {
                string label = s.W + " x " + s.H;
                i = sizes.Count;
                sizes.Add(new[] { s.W, s.H }); names?.Add(label); list.AddOptions(new List<string> { label });
            }
            list.SetValueWithoutNotify(i);
            o.valueChanged = false;
        }
    }
}
