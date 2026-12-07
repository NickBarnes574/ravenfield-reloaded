// Ravenfield's own options as registry Settings. Each wraps one of the game's OptionToggle /
// OptionDropdown / OptionSlider components: a change sets its value + valueChanged and updates the
// game's widget, so the game applies and saves it as usual (Options.Save when the screen closes).
// They join the shared registry (ids "game.<kind>.<id>") while a settings screen shows them.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace RavenfieldController
{
    internal static class GameSettings
    {
        // The game's options on one of its Options tabs (0 game, 1 video, 2 input), top to bottom.
        public static List<Setting> Collect(int tab, Func<Component, bool> want, string category, Action dirty)
        {
            var list = new List<Setting>();
            var opt = Options.instance;
            if (opt == null) return list;
            var canvas = tab == 0 ? opt.gameOptions : tab == 1 ? opt.videoOptions : opt.inputOptions;
            if (canvas == null) return list;
            var items = canvas.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(m => m is OptionToggle || m is OptionDropdown || m is OptionSlider)
                .Where(m => want(m))
                .OrderByDescending(m => ((RectTransform)m.transform).position.y)
                .ToList();
            if (tab == 2) items = items.Where(m => m is OptionSlider s && s.id != OptionSlider.Id.JoystickDeadzone).ToList();
            var reg = Plugin.Registry;
            foreach (var m in items)
            {
                Setting st = null;
                if (m is OptionToggle t) st = Toggle(t, dirty);
                else if (m is OptionDropdown dd) st = Dropdown(dd, dirty);
                else if (m is OptionSlider sl) st = Slider(sl, dirty);
                if (st == null) continue;
                st.Category = category;
                // The game itself greys these out in a match (and only applies some of them in the menu).
                var sel = m.GetComponentInChildren<Selectable>(true);
                if ((sel != null && opt.disableIngameSelectables != null && Array.IndexOf(opt.disableIngameSelectables, sel) >= 0)
                    || (m is OptionToggle ft && ft.id == OptionToggle.Id.FullScreen) || (m is OptionDropdown qd && qd.id == OptionDropdown.Id.Quality))
                    st.Where = SettingWhere.MenuOnly;
                st.Group = tab == 2 ? "Mouse" : "Ravenfield";
                st.Help = "Ravenfield's own option.";
                reg.RemoveWhere(x => x.Id == st.Id);
                reg.Add(st);
                list.Add(st);
            }
            return list;
        }

        public static string Label(Component o)
        {
            var t = o.GetComponent<Text>();
            return t != null ? t.text.Replace("\n", " ").Trim() : o.name;
        }

        static Setting Toggle(OptionToggle o, Action dirty)
        {
            var ui = o.GetComponentInChildren<Toggle>(true);
            return new Setting
            {
                Id = "game.toggle." + o.id, Label = Label(o), Kind = SettingKind.Toggle,
                Options = new object[] { false, true }, OptionNames = new[] { "Off", "On" },
                Default = o.defaultValue,
                Get = () => o.value,
                Set = v => { bool b = (bool)v; o.value = b; o.valueChanged = true; if (ui != null) ui.SetIsOnWithoutNotify(b); dirty(); },
            };
        }

        static Setting Dropdown(OptionDropdown o, Action dirty)
        {
            var ui = o.GetComponentInChildren<Dropdown>(true);
            if (ui == null || ui.options.Count == 0) return null;
            int n = ui.options.Count;
            return new Setting
            {
                Id = "game.dropdown." + o.id, Label = Label(o), Kind = SettingKind.Choice,
                Options = Enumerable.Range(0, n).Cast<object>().ToArray(),
                OptionNames = ui.options.Select(x => x.text).ToArray(),
                Default = o.defaultValue,
                Get = () => o.value,
                Set = v => { int i = (int)v; o.value = i; o.valueChanged = true; ui.SetValueWithoutNotify(i); dirty(); },
            };
        }

        static Setting Slider(OptionSlider o, Action dirty)
        {
            var ui = o.GetComponentInChildren<Slider>(true);
            if (ui == null) return null;
            float min = ui.minValue, max = ui.maxValue;
            bool whole = ui.wholeNumbers;
            return new Setting
            {
                Id = "game.slider." + o.id, Label = Label(o), Kind = SettingKind.Number,
                Min = min, Max = max, HasRange = true, Whole = whole,
                Step = whole ? Mathf.Max(1f, Mathf.Round((max - min) / 20f)) : (max - min) / 20f,
                Default = o.defaultValue,
                Get = () => o.value,
                Set = v => { float f = Convert.ToSingle(v); o.value = f; o.valueChanged = true; ui.SetValueWithoutNotify(f); dirty(); },
                FormatValue = v => { float f = Convert.ToSingle(v); return whole || max > 2f ? Mathf.RoundToInt(f).ToString() : Mathf.RoundToInt((f - min) / (max - min) * 100f) + "%"; },
            };
        }
    }
}
