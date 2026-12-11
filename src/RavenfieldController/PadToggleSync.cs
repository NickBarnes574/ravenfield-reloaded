// UX-02 B2 (0.76.2, Nick 11 Dec): controller aim / crouch / sprint preferences are independent of Ravenfield's own
// Toggle Aim / Crouch / Sprint options, which now only shape keyboard and mouse play. When one of those game options
// is on, the game turns the bind into a toggle (PlayerActionInput.useToggle flips on each press), so feeding it a held
// button would toggle. Instead, while the controller is in use, the game's toggle state is set to what the
// controller's own setting wants this frame, and the bind is not pressed. With the game option off nothing changes:
// the bind is held as before.
using System.Reflection;
using HarmonyLib;

namespace RavenfieldController
{
    internal static class PadToggleSync
    {
        public static readonly FieldInfo Aim = AccessTools.Field(typeof(FpsActorController), "aimInput");
        public static readonly FieldInfo Crouch = AccessTools.Field(typeof(FpsActorController), "crouchInput");
        public static readonly FieldInfo Sprint = AccessTools.Field(typeof(FpsActorController), "sprintInput");
        static bool warned;

        // True when it drove the game's toggle state (the caller then must not hold the bind).
        public static bool Drive(FieldInfo field, OptionToggle.Id native, bool want)
        {
            if (field == null || !UiInput.UsingPad || Options.instance == null) return false;
            bool on;
            try { on = Options.GetToggle(native); } catch { return false; }
            if (!on) return false;
            var ctrl = LocalPlayer.controller as FpsActorController;
            if (ctrl == null) return true;   // nothing to drive; never press a toggling bind from the pad
            try
            {
                var v = (PlayerActionInput)field.GetValue(ctrl);
                if (v.useToggle != want) { v.useToggle = want; field.SetValue(ctrl, v); }
            }
            catch (System.Exception e)
            {
                if (!warned) { warned = true; Plugin.Log.LogWarning("PadToggleSync " + field.Name + ": " + e.Message); }
            }
            return true;
        }
    }
}
