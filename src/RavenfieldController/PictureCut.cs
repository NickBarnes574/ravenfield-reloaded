// Takes the black sheet off the game's weapon pictures (WeaponPicker.SpriteOf). No Unity in here (tests/VehicleLooksTests.cs).
namespace RavenfieldController
{
    internal static class PictureCut
    {
        const int Black = 10;      // of 255: compression leaves the sheet a little off black
        public static bool OnBlack(byte r, byte g, byte b, byte a) { return a > 245 && r <= Black && g <= Black && b <= Black; }
        // White on black becomes white on nothing: the same picture again when it lies on black, and no dark rim on anything else.
        public static void Solid(ref byte r, ref byte g, ref byte b, ref byte a)
        {
            int m = r > g ? r : g; if (b > m) m = b; if (m <= Black) { r = g = b = 255; a = 0; return; }
            r = (byte)(r * 255 / m); g = (byte)(g * 255 / m); b = (byte)(b * 255 / m); a = (byte)(a * m / 255);
        }
    }
}
