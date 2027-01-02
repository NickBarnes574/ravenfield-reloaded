// Polls one SDL gamecontroller per frame and exposes normalized sticks, triggers and buttons.
using System;
using UnityEngine;

namespace RavenfieldController
{
    public enum Btn { A, B, X, Y, Back, Guide, Start, LStick, RStick, LB, RB, DUp, DDown, DLeft, DRight, Count }

    public class Gamepad
    {
        public bool Available { get; private set; }
        public bool Connected => pad != IntPtr.Zero;
        public string Name { get; private set; } = "";
        public string TypeName { get; private set; } = "";
        public string Status { get; private set; } = "";

        public Vector2 LeftStick, RightStick;
        public float LeftTrigger, RightTrigger;
        public bool ShareHeld { get; private set; }   // only the picture button (ShareButton.cs), so not a Btn: it never counts as a game press

        readonly bool[] cur = new bool[(int)Btn.Count];
        readonly bool[] prev = new bool[(int)Btn.Count];
        // UX-05b: consumed-until-release. A press that something used (a hold that opened a screen, a View press that
        // closed a map) reads as up everywhere until the button is physically released, so its release and the rest of
        // the press never reach the screen that opened on top. Focus loss and a disconnect consume what was held.
        readonly bool[] consumed = new bool[(int)Btn.Count];
        public bool Interrupted { get; private set; }
        readonly bool[] raw = new bool[(int)Btn.Count], rawPrev = new bool[(int)Btn.Count];   // physical state (input trace)
        public bool RawPressed(Btn b) => raw[(int)b] && !rawPrev[(int)b];
        public bool RawReleased(Btn b) => !raw[(int)b] && rawPrev[(int)b];   // this Poll cleared held buttons (focus loss, disconnect)

        IntPtr pad = IntPtr.Zero;
        float nextScan;
        readonly BepInEx.Logging.ManualLogSource log;

        public float StickDeadzone = 0.12f, StickOuter = 0.95f, TriggerThreshold = 0.25f;

        public Gamepad(BepInEx.Logging.ManualLogSource log)
        {
            this.log = log;
            string dir = System.IO.Path.GetDirectoryName(typeof(SDL).Assembly.Location);
            if (!SDL.Load(dir)) { Status = SDL.LoadError; log.LogError(Status); return; }
            log.LogInfo("SDL2 loaded from " + SDL.LoadedFrom);
            try
            {
                SDL.SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS", "1");
                if (SDL.SDL_InitSubSystem(SDL.INIT_JOYSTICK | SDL.INIT_GAMECONTROLLER) != 0)
                    Status = "SDL init failed: " + SDL.Str(SDL.SDL_GetError());
                else
                {
                    SDL.SDL_GetVersion(out var v);
                    Available = true;
                    Status = $"SDL {v.major}.{v.minor}.{v.patch}";
                }
            }
            catch (Exception e)
            {
                Status = "Could not load SDL2: " + e.Message;
            }
            log.LogInfo(Status);
        }

        public void Poll()
        {
            Array.Copy(cur, prev, cur.Length);
            ltWas = ltOn; rtWas = rtOn;
            Interrupted = false; ShareHeld = false;
            Array.Copy(raw, rawPrev, raw.Length); Array.Clear(raw, 0, raw.Length);
            if (!Available) { Array.Clear(cur, 0, cur.Length); return; }

            SDL.SDL_PumpEvents();
            SDL.SDL_GameControllerUpdate();

            if (pad != IntPtr.Zero && SDL.SDL_GameControllerGetAttached(pad) == 0)
            {
                log.LogInfo("Controller disconnected: " + Name);
                SDL.SDL_GameControllerClose(pad);
                pad = IntPtr.Zero;
                Toast.Controller(false, Name);
            }
            if (pad == IntPtr.Zero)
            {
                Interrupt();
                if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + 1f; TryOpen(); }
                if (pad == IntPtr.Zero) return;
            }

            for (int b = 0; b < (int)Btn.Count; b++)
            {
                cur[b] = raw[b] = SDL.SDL_GameControllerGetButton(pad, b) != 0;
                if (consumed[b]) { if (!cur[b]) consumed[b] = false; cur[b] = false; }
            }

            ShareHeld = SDL.SDL_GameControllerGetButton(pad, 15) != 0;   // SDL's MISC1

            LeftStick = Stick(Axis(0), Axis(1));
            RightStick = Stick(Axis(2), Axis(3));
            if (leftLatch.Step(LeftStick.x, LeftStick.y)) LeftStick = Vector2.zero;
            if (rightLatch.Step(RightStick.x, RightStick.y)) RightStick = Vector2.zero;
            LeftTrigger = Mathf.Clamp01(Axis(4));
            RightTrigger = Mathf.Clamp01(Axis(5));
            // Trigger press edges (UX-01, Match regions): on past 0.6, off below 0.3, so a resting finger never repeats.
            ltOn = ltOn ? LeftTrigger > 0.3f : LeftTrigger > 0.6f;
            rtOn = rtOn ? RightTrigger > 0.3f : RightTrigger > 0.6f;
            // SDL reads the pad whatever window has focus: with two game copies open both acted on it.
            if (IgnoreUnfocused && !Application.isFocused) Interrupt();
        }

        // A wheel closed: the stick that was picking does nothing until it has been back in the middle. Every wheel, and
        // whatever it opened (mortar, strikes, PDA, drones), because they all read the sticks here.
        readonly StickLatch leftLatch = new StickLatch(), rightLatch = new StickLatch();
        public void HoldStick(bool left)
        {
            if (left) { leftLatch.Hold(LeftStick.x, LeftStick.y); if (leftLatch.Held) LeftStick = Vector2.zero; }
            else { rightLatch.Hold(RightStick.x, RightStick.y); if (rightLatch.Held) RightStick = Vector2.zero; }
        }

        // Held buttons are dropped without a release edge and stay consumed until they come up again.
        void Interrupt()
        {
            for (int b = 0; b < cur.Length; b++)
            {
                if (prev[b] || cur[b]) { consumed[b] = true; Interrupted = true; }
                prev[b] = false;
            }
            Clear();
        }

        // The press of b was used: it reads as up (no Held, no Pressed, no Released) until the button is released.
        public void Consume(Btn b)
        {
            int i = (int)b;
            if (!cur[i] && !prev[i]) return;
            consumed[i] = true; cur[i] = false; prev[i] = false;
        }
        public bool IsConsumed(Btn b) => consumed[(int)b];

        public bool IgnoreUnfocused = true;

        void TryOpen()
        {
            int n = SDL.SDL_NumJoysticks();
            for (int i = 0; i < n; i++)
            {
                if (SDL.SDL_IsGameController(i) == 0) continue;
                pad = SDL.SDL_GameControllerOpen(i);
                if (pad == IntPtr.Zero) continue;
                Name = SDL.Str(SDL.SDL_GameControllerName(pad));
                int t = SDL.SDL_GameControllerGetType(pad);
                TypeName = t >= 0 && t < SDL.Types.Length ? SDL.Types[t] : "Type " + t;
                log.LogInfo($"Controller connected: {Name} [{TypeName}]");
                Rumble(0.4f, 0.4f, 200);
                Toast.Controller(true, Name);
                return;
            }
        }

        void Clear()
        {
            Array.Clear(cur, 0, cur.Length);
            LeftStick = RightStick = Vector2.zero;
            LeftTrigger = RightTrigger = 0f;
            ltOn = rtOn = false;
        }

        float Axis(int a) => SDL.SDL_GameControllerGetAxis(pad, a) / 32767f;

        // Radial deadzone with rescaling so movement starts smoothly at the deadzone edge.
        // Y is flipped so up is positive.
        Vector2 Stick(float x, float y)
        {
            var v = new Vector2(x, -y);
            float m = v.magnitude;
            if (m < StickDeadzone) return Vector2.zero;
            float scaled = Mathf.Clamp01((m - StickDeadzone) / (StickOuter - StickDeadzone));
            return v / m * scaled;
        }

        public bool Held(Btn b) => cur[(int)b];
        // A keyboard key standing in for a button on Reloaded screens (UiInput); lasts until the next Poll.
        public void Inject(Btn b) => cur[(int)b] = true;
        public bool Pressed(Btn b) => cur[(int)b] && !prev[(int)b];
        public bool Released(Btn b) => !cur[(int)b] && prev[(int)b];
        bool ltOn, rtOn, ltWas, rtWas;
        public bool LTPressed => ltOn && !ltWas;
        public bool RTPressed => rtOn && !rtWas;
        public bool LTHeld => LeftTrigger > TriggerThreshold;
        public bool RTHeld => RightTrigger > TriggerThreshold;
        // A deliberate press this frame: a new button or trigger edge, or a stick pushed well past the deadzone. Buttons still
        // held from the press that opened a screen don't count (they have no new edge).
        public bool AnyPressed => AnyButtonPressed || LeftStick.sqrMagnitude > 0.25f;
        // The same without the stick.
        public bool AnyButtonPressed
        {
            get
            {
                for (int i = 0; i < cur.Length; i++) if (cur[i] && !prev[i]) return true;
                return LTPressed || RTPressed;
            }
        }
        public bool AnyInput => LeftStick != Vector2.zero || RightStick != Vector2.zero || LTHeld || RTHeld || Array.IndexOf(cur, true) >= 0;

        public void Rumble(float lo, float hi, uint ms)
        {
            if (pad != IntPtr.Zero)
                SDL.SDL_GameControllerRumble(pad, (ushort)(Mathf.Clamp01(lo) * 65535), (ushort)(Mathf.Clamp01(hi) * 65535), ms);
        }

        public void Close()
        {
            if (pad != IntPtr.Zero) SDL.SDL_GameControllerClose(pad);
            pad = IntPtr.Zero;
        }
    }
}
