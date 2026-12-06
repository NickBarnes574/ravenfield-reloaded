#!/usr/bin/env python3
"""Build Ravenfield weapon clips from real single-shot recordings.

Ravenfield plays automatic fire as a looping clip (audioMode=Looped) and stops it with a short
fade when the trigger is released. So for each automatic gun we need a loop that:
  - fires at exactly the gun's rate (cooldown from sound-dump.txt),
  - is seamless: shot tails that run past the loop end are wrapped to the start,
  - doesn't sound like a machine: small per-shot gain, timing and pitch variation, and
    several different recorded shots in rotation when available.
Semi-auto / bolt guns just get a cleaned-up single shot.

Usage:
  gunloop.py loop  --rpm 650 --out ak.ogg shot1.wav [shot2.wav ...]
  gunloop.py single --out sniper.ogg shot.wav
Options: --gain-db, --len (loop length in seconds, rounded to whole shots), --seed.
"""
import argparse, subprocess, sys, tempfile, os
import numpy as np
import soundfile as sf
from scipy.signal import resample_poly

SR = 48000


def load(path):
    a, sr = sf.read(path, always_2d=True, dtype="float32")
    if a.shape[1] == 1:
        a = np.repeat(a, 2, axis=1)
    a = a[:, :2]
    if sr != SR:
        g = np.gcd(sr, SR)
        a = resample_poly(a, SR // g, sr // g, axis=0).astype("float32")
    # trim leading silence (onset at -40 dB of peak), keep 2 ms pre-roll
    env = np.abs(a).max(axis=1)
    thr = env.max() * 0.01
    start = max(0, int(np.argmax(env > thr)) - int(0.002 * SR))
    a = a[start:]
    # trim trailing silence below -60 dB, then a short fade so nothing clicks
    above = np.nonzero(np.abs(a).max(axis=1) > env.max() * 0.001)[0]
    a = a[: above[-1] + 1] if len(above) else a
    fade = min(len(a), int(0.02 * SR))
    a[-fade:] *= np.linspace(1, 0, fade)[:, None]
    return a


def pitch(a, semis):
    """Tiny pitch shift by resampling (also changes length a little, which is fine for gunshots)."""
    if abs(semis) < 1e-3:
        return a
    r = 2 ** (semis / 12)
    up, down = 1000, int(round(1000 * r))
    return resample_poly(a, up, down, axis=0).astype("float32")


def normalize(a, peak_db=-1.0):
    p = np.abs(a).max()
    return a if p == 0 else a * (10 ** (peak_db / 20) / p)


def make_loop(shots, rpm, length, rng, jitter_ms=1.5, gain_var_db=1.2, pitch_var=0.25):
    interval = 60.0 / rpm
    n = max(2, int(round(length / interval)))
    total = int(round(n * interval * SR))
    out = np.zeros((total, 2), "float32")
    for i in range(n):
        s = shots[i % len(shots)] if len(shots) > 1 else shots[0]
        s = pitch(s, rng.uniform(-pitch_var, pitch_var))
        s = s * 10 ** (rng.uniform(-gain_var_db, gain_var_db) / 20)
        pos = int(round(i * interval * SR + (rng.uniform(-jitter_ms, jitter_ms) / 1000 * SR if i else 0)))
        pos %= total
        # wrap everything past the end back to the start (seamless loop)
        k = 0
        while k < len(s):
            p = (pos + k) % total
            m = min(len(s) - k, total - p)
            out[p : p + m] += s[k : k + m]
            k += m
    return out, n, total / SR


def write_ogg(a, path, q=6):
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as t:
        tmp = t.name
    try:
        sf.write(tmp, a, SR, subtype="PCM_16")
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", tmp, "-c:a", "libvorbis", "-q:a", str(q), path], check=True)
    finally:
        os.unlink(tmp)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("mode", choices=["loop", "single"])
    ap.add_argument("shots", nargs="+")
    ap.add_argument("--out", required=True)
    ap.add_argument("--rpm", type=float)
    ap.add_argument("--len", type=float, default=1.2)
    ap.add_argument("--gain-db", type=float, default=0.0)
    ap.add_argument("--seed", type=int, default=1)
    a = ap.parse_args()
    rng = np.random.default_rng(a.seed)
    shots = [load(p) for p in a.shots]
    if a.mode == "single":
        out = shots[0]
        info = f"single {len(out)/SR:.2f}s"
    else:
        if not a.rpm:
            sys.exit("--rpm needed for loop")
        out, n, secs = make_loop(shots, a.rpm, a.len, rng)
        info = f"loop {n} shots @ {a.rpm:.0f} rpm = {secs:.3f}s"
    out = normalize(out) * 10 ** (a.gain_db / 20)
    if a.out.endswith(".wav"):
        sf.write(a.out, out, SR, subtype="PCM_16")
    else:
        write_ogg(out, a.out)
    print(f"{a.out}: {info}")


if __name__ == "__main__":
    main()
