// Writes a recording as an AVI file: JPEG pictures and 16-bit stereo sound, which every common player and ffmpeg read.
// Without Unity (tests/ShareTests.cs). The sizes and the index are filled in by Finish; ffmpeg still reads a file that was
// cut off before that. One thread at a time.
using System;
using System.Collections.Generic;
using System.IO;

namespace RavenfieldController
{
    internal sealed class AviWriter
    {
        const int KeyFrame = 0x10, HeaderSize = 2048;
        public const long MaxBytes = 1900L << 20;   // the format counts in 32 bits
        readonly BinaryWriter w;
        readonly int width, height, fps, rate;
        readonly List<uint> index = new List<uint>();   // stream, offset, size per chunk
        int biggest;
        public int Frames { get; private set; }
        public long Samples { get; private set; }       // per channel
        public long Bytes => w.BaseStream.Position;

        public AviWriter(Stream file, int width, int height, int fps, int rate)
        {
            w = new BinaryWriter(file); this.width = width; this.height = height; this.fps = fps; this.rate = rate;
            Header(0, 0);
        }

        // No data: the picture before stays up (a frame that came too late).
        public void Video(byte[] jpeg) { Chunk(0, jpeg, jpeg != null ? jpeg.Length : 0); Frames++; }

        // length = bytes of 16-bit stereo.
        public void Audio(byte[] pcm, int length) { if (length <= 0) return; Chunk(1, pcm, length); Samples += length / 4; }

        // How much silence (samples) to add so the sound keeps up with the pictures; a paused game makes no sound at all.
        public static long Gap(int frames, int fps, int rate, long samples)
        {
            long behind = (long)frames * rate / fps - samples;
            return behind > rate / 4 ? behind : 0;
        }

        void Chunk(uint stream, byte[] data, int size)
        {
            index.Add(stream); index.Add((uint)(w.BaseStream.Position - HeaderSize + 4)); index.Add((uint)size);
            Tag(stream == 0 ? "00dc" : "01wb"); w.Write(size);
            if (size > 0) w.Write(data, 0, size);
            if ((size & 1) != 0) w.Write((byte)0);
            if (size > biggest) biggest = size;
        }

        public void Finish()
        {
            long end = w.BaseStream.Position;
            Tag("idx1"); w.Write(index.Count / 3 * 16);
            for (int i = 0; i < index.Count; i += 3) { Tag(index[i] == 0 ? "00dc" : "01wb"); w.Write(index[i] == 1 || index[i + 2] > 0 ? KeyFrame : 0); w.Write(index[i + 1]); w.Write(index[i + 2]); }
            long all = w.BaseStream.Position;
            w.BaseStream.Position = 0;
            Header(all - 8, end - HeaderSize + 4);
            w.Flush();
        }

        void Tag(string t) { foreach (char c in t) w.Write((byte)c); }

        // Always HeaderSize bytes, so it can be written again with the real numbers. "movi" is the last word of it.
        void Header(long riff, long movi)
        {
            Tag("RIFF"); w.Write((uint)riff); Tag("AVI ");
            Tag("LIST"); w.Write(4 + 64 + (12 + 64 + 48) + (12 + 64 + 24)); Tag("hdrl");
            Tag("avih"); w.Write(56); w.Write(1000000 / fps); w.Write(0); w.Write(0); w.Write(0x110 /* index, interleaved */); w.Write(Frames); w.Write(0); w.Write(2); w.Write(biggest); w.Write(width); w.Write(height); Zero(16);
            Tag("LIST"); w.Write(4 + 64 + 48); Tag("strl");
            Tag("strh"); w.Write(56); Tag("vids"); Tag("MJPG"); w.Write(0); w.Write(0); w.Write(0); w.Write(1); w.Write(fps); w.Write(0); w.Write(Frames); w.Write(biggest); w.Write(-1); w.Write(0); w.Write(0); w.Write((short)width); w.Write((short)height);
            Tag("strf"); w.Write(40); w.Write(40); w.Write(width); w.Write(height); w.Write((short)1); w.Write((short)24); Tag("MJPG"); w.Write(width * height * 3); Zero(16);
            Tag("LIST"); w.Write(4 + 64 + 24); Tag("strl");
            Tag("strh"); w.Write(56); Tag("auds"); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(4); w.Write(rate * 4); w.Write(0); w.Write((uint)Samples); w.Write(biggest); w.Write(-1); w.Write(4); Zero(8);
            Tag("strf"); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(rate); w.Write(rate * 4); w.Write((short)4); w.Write((short)16);
            int junk = HeaderSize - 12 - 8 - (int)w.BaseStream.Position;
            Tag("JUNK"); w.Write(junk); Zero(junk);
            Tag("LIST"); w.Write((uint)movi); Tag("movi");
        }

        void Zero(int n) { for (int i = 0; i < n; i++) w.Write((byte)0); }
    }
}
