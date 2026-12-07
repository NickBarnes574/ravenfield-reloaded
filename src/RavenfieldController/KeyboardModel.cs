// The on-screen keyboard's text model (TextEntry in Pickers.cs draws it). Unity-free so tests/run.sh
// can check it: typing, shift, backspace, length limit, and physical keyboard input.
namespace RavenfieldController
{
    internal class KeyboardModel
    {
        // Character keys, row by row. The bottom row (SHIFT, SPACE, DELETE, CLEAR, DONE) is added by the screen.
        public static readonly string[] Rows =
        {
            "1234567890",
            "qwertyuiop",
            "asdfghjkl'",
            "zxcvbnm-_.",
        };

        public string Text { get; private set; } = "";
        public int Max = 40;
        public bool Shift;          // stays on until pressed again (caps lock), like most console keyboards

        public KeyboardModel(string start = "", int max = 40) { Max = max; Set(start); }

        public void Set(string s)
        {
            s = s ?? "";
            Text = s.Length > Max ? s.Substring(0, Max) : s;
        }

        // The character a key types right now.
        public char Shown(char key) => Shift ? char.ToUpperInvariant(key) : key;

        public bool Type(char c)
        {
            if (Text.Length >= Max || char.IsControl(c)) return false;
            Text += c;
            return true;
        }

        public bool TypeKey(char key) => Type(Shown(key));

        public bool Space() => Text.Length > 0 && !Text.EndsWith(" ") && Type(' ');

        public bool Backspace()
        {
            if (Text.Length == 0) return false;
            Text = Text.Substring(0, Text.Length - 1);
            return true;
        }

        public void Clear() => Text = "";

        // A frame of physical typing (Unity's Input.inputString): characters, and '\b' for backspace.
        // Enter is left to the screen (it means Done). Returns true if the text changed.
        public bool ApplyTyped(string typed)
        {
            if (string.IsNullOrEmpty(typed)) return false;
            bool changed = false;
            foreach (char c in typed)
            {
                if (c == '\b') changed |= Backspace();
                else if (c == '\n' || c == '\r') continue;
                else changed |= Type(c);
            }
            return changed;
        }

        // What DONE hands back: trimmed, empty means nothing was entered.
        public string Result => Text.Trim();

    }
}
