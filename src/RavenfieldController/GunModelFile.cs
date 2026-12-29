// Reads the weapon model files (assets/weapons/*.bin, written by docs/weapons/source/export.py from our own Blender models).
// Gun space: metres, x right, y up, z to the muzzle, bore on y = 0, front of the receiver at z = 0. No Unity in here.
using System.Collections.Generic;
using System.IO;

namespace RavenfieldController
{
    internal class GunPiece { public int Count; public float[] Pos; public sbyte[] Normal; public byte[] Color; public int[] Tris; }

    internal class GunModelFile
    {
        public readonly Dictionary<string, GunPiece> Pieces = new Dictionary<string, GunPiece>();
        public readonly Dictionary<string, int> Colors = new Dictionary<string, int>();      // paint name -> number; a vertex holds number * 2, + 1 on worn edges
        public readonly List<byte[]> Rgb = new List<byte[]>();

        public static GunModelFile Read(byte[] data)
        {
            var g = new GunModelFile();
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                if (new string(r.ReadChars(4)) != "RFGK" || r.ReadUInt16() != 1) throw new InvalidDataException("not a weapon model");
                int colors = r.ReadUInt16();
                for (int i = 0; i < colors; i++) { g.Colors[new string(r.ReadChars(r.ReadByte()))] = i; g.Rgb.Add(r.ReadBytes(3)); }
                int pieces = r.ReadUInt16();
                for (int k = 0; k < pieces; k++)
                {
                    string name = new string(r.ReadChars(r.ReadByte()));
                    int n = r.ReadUInt16(), t = r.ReadInt32();
                    var p = new GunPiece { Count = n, Pos = new float[n * 3], Normal = new sbyte[n * 3], Color = new byte[n], Tris = new int[t] };
                    for (int i = 0; i < n; i++)
                    {
                        for (int c = 0; c < 3; c++) p.Pos[i * 3 + c] = r.ReadSingle();
                        for (int c = 0; c < 3; c++) p.Normal[i * 3 + c] = r.ReadSByte();
                        p.Color[i] = r.ReadByte();
                    }
                    for (int i = 0; i < t; i++) p.Tris[i] = r.ReadUInt16();
                    g.Pieces[name] = p;
                }
            }
            return g;
        }
    }
}
