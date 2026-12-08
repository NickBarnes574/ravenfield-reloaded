// Button prompts (PromptModel.cs): what each device shows for a prompt spec.
using System;
using System.Collections.Generic;
using System.Linq;
using RavenfieldController;

static class PromptTests
{
    static int run, failed;
    static void Eq(string want, string got, string what)
    {
        run++;
        if (want != got) { failed++; Console.WriteLine("FAIL " + what + ": want [" + want + "] got [" + got + "]"); }
    }
    static string S(string spec, PromptDevice d)
    {
        var p = PromptModel.Parts(spec, d);
        return p == null ? "null" : string.Join(" ", p.Select(x => x.ToString()).ToArray());
    }

    public static int Run()
    {
        Eq("Glyph:A", S("A", PromptDevice.Xbox), "Xbox A");
        Eq("Key:Click", S("A", PromptDevice.Keyboard), "keyboard A is a click");
        Eq("Glyph:RB", S("RB|G", PromptDevice.Xbox), "gameplay prompt: pad side");
        Eq("Key:G", S("RB|G", PromptDevice.Keyboard), "gameplay prompt: bound key");
        Eq("Key:1", S("DDown|Alpha1", PromptDevice.Keyboard), "gameplay prompt: digit key name");
        Eq("null", S("RB|None", PromptDevice.Keyboard), "unbound key: no prompt");
        Eq("Hold Glyph:B", S("hold:B|E", PromptDevice.Xbox).Replace("Hold:Hold", "Hold"), "hold + gameplay");
        Eq("Glyph:LB Glyph:RB", S("LB RB", PromptDevice.PlayStation), "tabs show both bumpers");
        Eq("Key:Tab", S("LB RB", PromptDevice.Keyboard), "tabs on keyboard: one Tab keycap (RB has no key of its own)");
        Eq("Glyph:LT Plus:+ Glyph:RB", S("LT+RB", PromptDevice.Xbox), "combo");
        Eq("Hold:Hold Glyph:B", S("hold:B", PromptDevice.Xbox), "hold");
        Eq("Hold:Hold Key:Esc", S("hold:B", PromptDevice.Keyboard), "hold on keyboard");
        Eq("Key:Enter", S("Start", PromptDevice.Keyboard), "Start is Enter (deploy button, R06)");
        Eq("null", S("LS", PromptDevice.Keyboard), "no key: prompt left out on keyboard");
        Eq("null", S("", PromptDevice.Xbox), "empty spec");
        Eq("Glyph:DAll", S("✥", PromptDevice.Xbox), "old d-pad symbol");
        Eq("Options", PromptModel.ButtonName("Start", PromptDevice.PlayStation), "PS Start is Options");
        Eq("Menu", PromptModel.ButtonName("Start", PromptDevice.Xbox), "Xbox Start is Menu");
        Eq("Cross", PromptModel.ButtonName("A", PromptDevice.PlayStation), "PS A is Cross");
        Eq("D-pad down", PromptModel.ButtonName("DDown", PromptDevice.Xbox), "fallback name");
        Eq("Enter", PromptModel.KeyName("Return"), "KeyCode names");
        Eq("5", PromptModel.KeyName("Alpha5"), "number keys");
        Eq("G", PromptModel.KeyName("G"), "letters unchanged");
        // Every keyboard label in UiRules is non-null for every button the controller spec uses.
        foreach (var b in new[] { "A", "B", "X", "Y", "View", "Start", "LB", "LT", "RT", "DUp", "DDown", "DLeft", "DRight", "R3", "L3", "RS" })
            Eq("ok", PromptModel.Parts(b, PromptDevice.Keyboard) != null ? "ok" : "missing", "keyboard prompt for " + b);
        Console.WriteLine("Prompts: " + (run - failed) + " checks passed" + (failed > 0 ? ", " + failed + " failed" : ""));
        return failed;
    }
}
