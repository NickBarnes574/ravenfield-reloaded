// How a motorcycle of ours rides (Nick, 2 Jan 2027: "modern controls where you steer with the left stick and lean with the right stick ... adds a bit of skill, but would be really fun"). Pure, tests/RidingTests.cs.
// The game's car underneath stays upright on its four springs; what leans is the bike one sees and whoever sits on it. This says how far it leans, how hard it turns, how well it holds, how hard it brakes, and when it goes down.
// Steering alone gives a little over half of a turn. The lean gives the rest: as far over as the turn needs, and it turns as tight as the ground allows; too little and it runs wide; too much and, without help, it lies down.
// One with a sidecar on a fixed frame does none of this: it is a car with three wheels (BikeSpec.Leans). All numbers are our choices. docs/VEHICLES.md, "Motorcycles".
using System;

namespace RavenfieldController
{
    public enum RidingHelp { Off, On, Full }

    internal struct RideAsk { public float Steer, Lean, Weight, Gas, Brake; public bool Rear, Alone; }      // all -1 to 1 or 0 to 1. Steer, Lean: + right. Weight: + ahead, - back. Rear: the rear brake. Alone: nobody leans by hand (keyboard), so it finds the right lean itself
    internal struct RideFelt { public float Speed, Side, Roll, Pitch, Lost; public bool Ground; }      // m/s ahead and to the right; the body against the ground under it, degrees, + right side down and + nose up; the speed a knock took at once

    internal sealed class RidingModel
    {
        public const float Most = 50f, TurnMost = 1.9f, Holds = 10.5f, G = 9.81f, Steers = .55f;      // the furthest over, degrees; the quickest turn, rad/s; what the ground holds sideways, m/s2; the share of a turn that steering alone gives
        const float FewDegrees = 12f, WheelieMost = 36f, LoopAfter = 2.4f, NoseAfter = 1.1f, OverFor = .6f, AirFor = .35f;

        public float Lean, Tip;                      // degrees: + right; + front wheel up, - rear wheel up
        public float Turn, Hold = 1f, Stop, Push = 1f;      // rad/s to the right; how well it holds sideways, as a share; braking on top of the game's, m/s2; share of the engine's push
        public float Air { get; private set; } public bool Landed { get; private set; }
        float steer, over, loop, nose;

        // What it does by itself when it turns like that: degrees over.
        public static float Needs(float speed, float turn) { return (float)(Math.Atan(Math.Abs(speed) * turn / G) * 180 / Math.PI); }
        public static float Cap(float speed) { float v = Math.Abs(speed); return Math.Min(TurnMost, Holds / Math.Max(v, .1f)) * Math.Min(1f, v / 2.5f); }

        public void Reset() { Lean = Tip = Turn = Stop = 0f; Hold = Push = 1f; steer = over = loop = nose = Air = 0f; Landed = false; }

        // One step; what made it fall in a few words, null = it stands.
        public string Step(RideAsk a, RideFelt f, RidingHelp help, float dt)
        {
            float v = Math.Abs(f.Speed), slow = Math.Min(1f, v / 4f); string fell = null; steer = Toward(steer, Clamp(a.Steer, -1f, 1f), 6f * dt); float w = Clamp(a.Weight, -1f, 1f), by = Clamp(a.Lean, -1f, 1f);
            Landed = false; if (!f.Ground) { Air += dt; Lean += (0f - Lean) * Ease(3f, dt); Tip += (0f - Tip) * Ease(4f, dt); Turn = Stop = 0f; Hold = Push = 1f; over = loop = nose = 0f; return null; }
            if (Air > AirFor) { Landed = true; fell = Lands(f, help); } Air = 0f;

            // ---- over to the side
            float cap = Cap(f.Speed), ask = steer * cap, right = Needs(f.Speed, ask); bool full = a.Alone || help == RidingHelp.Full;
            float want = full ? right + by * (a.Alone ? 2f : 1f) * FewDegrees : (help == RidingHelp.On ? .5f * right : 0f) + by * Most; want = Clamp(want, -Most, Most) * (full ? 1f : .2f + .8f * slow);
            Lean += (want - Lean) * Ease(6f, dt);

            // ---- how it turns
            float leans = G * (float)Math.Tan(Lean * Math.PI / 180) / Math.Max(v, 5f) * Math.Min(1f, v / 2.5f); Turn = Steers * ask + (1f - Steers) * leans;
            Turn *= 1f + (w > 0f ? .1f * w : .2f * w); if (Tip > 2f) Turn *= 1f - .6f * Math.Min(1f, Tip / WheelieMost); bool rear = a.Rear && v > 2f; if (rear) Turn *= 1.35f;
            // ---- how it holds: best leaned as far as the turn needs
            float right_ = Needs(f.Speed, Turn), off = Math.Abs(Lean - right_); Hold = Clamp(1.1f - off / Most * .5f, .5f, 1f); if (rear) Hold *= .25f; else if (a.Brake > .6f && Math.Abs(Lean) > 15f) Hold *= .7f;
            float stop = Clamp(f.Speed < 0f ? a.Gas : a.Brake, 0f, 1f);      // rolling backward it's the gas that brakes
            Stop = v > .5f ? 8.5f * stop * (1f - .25f * Math.Max(0f, -w)) + (rear ? 3.5f : 0f) : 0f; Push = 1f - .2f * Math.Max(0f, w); if (f.Speed < 0f) Turn = -Turn;

            // ---- one wheel up
            bool up = w < -.35f && a.Gas > .6f && v > .5f && v < 24f && !rear; bool down = a.Brake > .8f && w > .5f && v > 5f; float tip = up ? -w * Clamp(a.Gas, 0f, 1f) * WheelieMost : down ? -16f * w : 0f; Tip += (tip - Tip) * Ease(up ? 2.5f : 6f, dt);
            if (help != RidingHelp.Off) return fell ?? Knock(f, help);

            // ---- without help it can go wrong by itself
            loop = up && w < -.9f && a.Gas > .9f ? loop + dt : 0f; if (loop > LoopAfter) fell = fell ?? "Flipped over backward";
            nose = down && w > .8f ? nose + dt : 0f; if (nose > NoseAfter) fell = fell ?? "Over the handlebar";
            over = v > 3f && Math.Abs(Lean) - Math.Abs(right_) > 18f ? over + dt : 0f; if (over > OverFor) fell = fell ?? "Leaned too far";
            return fell ?? Knock(f, help);
        }

        static string Knock(RideFelt f, RidingHelp help)
        {
            if (help == RidingHelp.Full) return null; if (f.Lost > (help == RidingHelp.On ? 9f : 6f)) return "Hit something";
            return null;
        }
        // How it meets the ground after a jump.
        static string Lands(RideFelt f, RidingHelp help)
        {
            if (help == RidingHelp.Full) return null; bool on = help == RidingHelp.On;
            if (Math.Abs(f.Roll) > (on ? 42f : 26f)) return "Landed on its side"; if (f.Pitch < (on ? -48f : -32f)) return "Landed on the front wheel"; if (f.Pitch > (on ? 68f : 50f)) return "Landed too far back"; return null;
        }

        // In the air the sticks turn the whole bike: wanted rad/s about its own axes, + nose up and + right side down. Left alone it comes level by itself, with help.
        public static void InAir(RideAsk a, float roll, float pitch, RidingHelp help, out float up, out float over)
        {
            up = -Clamp(a.Weight, -1f, 1f) * 2.2f; over = Clamp(a.Lean, -1f, 1f) * 2.4f; if (help == RidingHelp.Off) return; float k = help == RidingHelp.Full || a.Alone ? 2.5f : 1.2f;
            if (Math.Abs(a.Weight) < .15f) up = Clamp(-pitch * (float)Math.PI / 180f * k, -1.5f, 1.5f); if (Math.Abs(a.Lean) < .15f) over = Clamp(-roll * (float)Math.PI / 180f * k, -1.5f, 1.5f);
        }

        // What a fall at that speed costs whoever sat on it; it never kills.
        public static float Hurts(float speed, float health) { return Math.Max(0f, Math.Min(health - 5f, Clamp((Math.Abs(speed) - 5f) * 1.7f, 0f, 40f))); }

        static float Ease(float k, float dt) { return 1f - (float)Math.Exp(-k * dt); }
        static float Clamp(float x, float a, float b) { return x < a ? a : x > b ? b : x; }
        static float Toward(float x, float to, float by) { return Math.Abs(to - x) <= by ? to : x + Math.Sign(to - x) * by; }
    }
}
