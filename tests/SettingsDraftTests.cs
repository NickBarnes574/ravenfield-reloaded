using System;
using System.Linq;
using RavenfieldController;

// UX-02 0.76.1: the Apply/Discard draft. Live = previewed in memory and put back on Discard; Deferred = only in the
// draft until Apply; reset is a draft edit; UI state is not a change; failed saves can take Deferred writes back.
static class SettingsDraftTests
{
    class Store { public object V; }

    static Setting Num(string id, Store st, double def) => new Setting { Id = id, Kind = SettingKind.Number, Min = 0, Max = 10, Step = 1, HasRange = true, Default = def, Get = () => st.V, Set = v => st.V = v };
    static Setting Tog(string id, Store st) => new Setting { Id = id, Kind = SettingKind.Toggle, Default = false, Options = new object[] { false, true }, Get = () => st.V, Set = v => st.V = v };

    public static int Run()
    {
        int run = 0, failed = 0;
        Action<object, object, string> eq = (w, g, what) => { run++; if (!Equals(w, g)) { failed++; Console.WriteLine("FAIL SettingsDraft " + what + ": want " + w + " got " + g); } };
        var ctx = SettingsContext.Frontend;

        var a = new Store { V = 5.0 }; var b = new Store { V = false }; var c = new Store { V = 2.0 }; var ui = new Store { V = 0.0 };
        var live = Num("Look.YawSpeed", a, 3);
        var deferred = Tog("Interface.ReloadedFrontend", b);
        var nat = Num("game.slider.Fov", c, 2);
        var uiState = Num("Camera.Editing", ui, 0);
        var d = new SettingsDraft
        {
            Policy = s => SettingsMeta.PreviewOf(s.Id),
            Bypass = s => SettingsMeta.ScopeOf(s.Id) == SettingScope.UiState,
        };
        Setting.Draft = d;
        try
        {
            eq(false, d.Dirty, "clean at start");
            live.TryChange(+1, ctx);
            eq(6.0, a.V, "live change previews in memory");
            eq(1, d.Count, "one change");
            eq(true, d.Changed("Look.YawSpeed"), "row marked changed");
            live.TryChange(-1, ctx);
            eq(0, d.Count, "back to the committed value = not a change");
            live.TryChange(+1, ctx); live.TryChange(+1, ctx);
            eq(7.0, a.V, "two steps");

            deferred.TryChange(+1, ctx);
            eq(false, b.V, "deferred change not written");
            eq(true, deferred.Value, "row shows the draft value");
            nat.TryChange(+1, ctx);
            eq(2.0, c.V, "native option waits for Apply");
            eq(3.0, nat.Value, "native row shows the draft");
            uiState.TryChange(+1, ctx);
            eq(1.0, ui.V, "UI state applies at once");
            eq(3, d.Count, "UI state is not a change");

            // Discard: live back, deferred never written.
            d.Discard();
            eq(5.0, a.V, "discard restores live preview");
            eq(false, b.V, "discard leaves deferred store untouched");
            eq(2.0, c.V, "discard leaves native untouched");
            eq(false, deferred.Value, "row shows committed after discard");
            eq(0, d.Count, "clean after discard");

            // Apply: deferred written, then committed; the next Discard keeps them.
            live.TryChange(+1, ctx); deferred.TryChange(+1, ctx); nat.TryChange(-1, ctx);
            eq(3, d.WriteDeferred() + 1, "two deferred writes (frontend, native)");
            eq(true, b.V, "apply writes deferred");
            eq(1.0, c.V, "apply writes native");
            d.Commit();
            eq(0, d.Count, "clean after apply");
            d.Discard();
            eq(6.0, a.V, "applied live value stays after a later discard");
            eq(true, b.V, "applied deferred value stays");
            d.Commit(); eq(0, d.Count, "repeated apply with nothing pending is harmless");

            // Failed save: deferred writes are taken back, the draft stays.
            deferred.TryChange(+1, ctx);
            d.WriteDeferred();
            eq(false, b.V, "written for the save attempt");
            d.RevertDeferred();
            eq(true, b.V, "save failed: store back to committed");
            eq(1, d.Count, "draft kept after a failed save");
            eq(false, deferred.Value, "row still shows the draft");
            d.Discard();

            // Reset is a draft edit too.
            live.TryReset(ctx);
            eq(3.0, a.V, "reset previews (live)");
            eq(1, d.Count, "reset counts as a change");
            d.Discard();
            eq(6.0, a.V, "discarded reset");

            // Validation: out-of-range values are clamped before they reach the draft.
            live.TrySet(99.0, ctx);
            eq(10.0, a.V, "clamped to range");
            d.Discard();

            // Without a session, changes go straight to the store (other screens).
            Setting.Draft = null;
            live.TryChange(+1, ctx);
            eq(7.0, a.V, "no session: direct");
        }
        finally { Setting.Draft = null; }

        Console.WriteLine("SettingsDraft: " + run + " checks, " + failed + " failed");
        return failed;
    }
}
