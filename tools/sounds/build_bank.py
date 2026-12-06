#!/usr/bin/env python3
"""Build the Ravenfield Sounds bank from the CC0 source recordings.

Sources (GitHub prerelease sound-sources-1 on this repo):
  - "Prepared SFX Library" (The Free Firearm Sound Library, CC0, opengameart.org)
  - vehicles/ (freesound.org, CC0, see vehicles/LICENSES.txt)

Output (sounds/ in the repo, shipped inside the plugin folder):
  bank/<gun id>/<n>.ogg   single real gunshots; the plugin builds auto-fire loops from these at
                          each weapon's real fire rate in game
  <clip name>.ogg         global replacements for vehicle engines, explosions, tank guns
  LICENSES.txt

Usage: build_bank.py <Prepared SFX Library dir> <vehicles dir> <out sounds dir>
"""
import os, sys, csv, subprocess, tempfile, shutil
import numpy as np
import soundfile as sf
from scipy.signal import resample_poly, butter, sosfilt

SR = 48000

# library folder -> (bank id, near-distance file)
GUNS = {
    "1911": ("pistol_45", "A_42P"),
    "Walther PPQ": ("pistol_9mm", "X_39P"),
    "Bersa": ("pistol_380", "F_47P"),
    "Ruger Mark III": ("pistol_22", "R_35P"),
    "Smith & Wesson 642": ("revolver_38", "V_27P"),
    "Carl Gustav M45": ("smg_9mm", "G_31P"),
    "PPSh": ("smg_762t", "P_30P"),
    "AK-47": ("rifle_762x39", "C_28P"),
    "AR-15": ("rifle_556", "D_32P"),
    "SKS": ("carbine_762x39", "U_14P"),
    "1917": ("rifle_3006", "B_24P"),
    "Tikka": ("rifle_3006b", "W_29P"),
    "Mosin Nagant": ("rifle_762x54", "M_21P"),
    "Arisaka": ("rifle_arisaka", "E_25P"),
    "Savage 10 .300 Blackout": ("rifle_300blk", "T_27P"),
    "Marlin 336": ("lever_3030", "I_22P"),
    "Model 1894": ("lever_32", "L_23P"),
    "CD": ("shotgun_cd", "H_21P"),
    "Model 12": ("shotgun_m12", "K_22P"),
    "Nova": ("shotgun_nova", "O_21P"),
    "Mossberg": ("shotgun_mossberg", "N_30P"),
}


def load(path):
    a, sr = sf.read(path, always_2d=True, dtype="float32")
    if a.shape[1] == 1:
        a = np.repeat(a, 2, axis=1)
    a = a[:, :2]
    if sr != SR:
        g = np.gcd(sr, SR)
        a = resample_poly(a, SR // g, sr // g, axis=0).astype("float32")
    return a


def envelope(a, hop):
    m = np.abs(a).max(axis=1)
    n = len(m) // hop
    return m[: n * hop].reshape(n, hop).max(axis=1)


def onsets(a, rel=0.25, min_gap=0.05):
    hop = int(SR * 0.002)
    env = envelope(a, hop)
    thr = env.max() * rel
    out, last = [], -1e9
    for i, v in enumerate(env):
        t = i * hop / SR
        if v > thr and t - last > min_gap and (i < 10 or env[max(0, i - 15) : i].max() < v * 0.35):
            out.append(int(i * hop))
            last = t
    return out


def fade_out(x, secs):
    n = min(len(x), int(secs * SR))
    x[-n:] *= (np.linspace(1, 0, n) ** 2)[:, None]
    return x


def write_ogg(a, path, q=5):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as t:
        tmp = t.name
    try:
        sf.write(tmp, np.clip(a, -1, 1), SR, subtype="PCM_16")
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", tmp, "-c:a", "libvorbis", "-q:a", str(q), path], check=True)
    finally:
        os.unlink(tmp)


def norm(a, peak_db=-1.0):
    p = np.abs(a).max()
    return a if p == 0 else a * (10 ** (peak_db / 20) / p)


def punch(s, target_db=-10.0):
    """Recordings are very peaky (true dynamics); game mixes expect louder, denser shots.
    Soft-saturate (tanh) until the first 60 ms hits target RMS, like a mastering limiter."""
    head = int(0.06 * SR)
    r = lambda x: 20 * np.log10(np.sqrt((x[:head] ** 2).mean()) + 1e-9)
    lo, hi = 1.0, 40.0
    for _ in range(25):
        g = (lo + hi) / 2
        y = np.tanh(g * s) / np.tanh(g)
        if r(y) < target_db: lo = g
        else: hi = g
    return norm(np.tanh(lo * s) / np.tanh(lo), -0.5)


def extract_shots(a, max_len=1.6, max_n=4):
    """Isolated shots: onsets with >= 1 s of quiet before the next shot (echoes don't count)."""
    ons = onsets(a)
    shots = []
    for i, o in enumerate(ons):
        nxt = ons[i + 1] if i + 1 < len(ons) else len(a)
        if i > 0 and o - ons[i - 1] < int(0.6 * SR):
            continue  # this onset is an echo or a follow-up shot
        end = min(nxt - int(0.01 * SR), o + int(max_len * SR))
        if end - o < int(0.35 * SR):
            continue
        s = a[max(0, o - int(0.002 * SR)) : end].copy()
        s = fade_out(s, min(0.5, (end - o) / SR * 0.4))
        shots.append(punch(norm(s)))
        if len(shots) >= max_n:
            break
    return shots


def stationary_loop(a, length, xfade=0.5, win=0.25):
    """Pick the steadiest `length`-second stretch and make it loop seamlessly with a crossfade."""
    L, X, W = int(length * SR), int(xfade * SR), int(win * SR)
    mono = a.mean(axis=1)
    rms = np.sqrt(np.convolve(mono ** 2, np.ones(W) / W, mode="valid"))[::W // 4 or 1]
    step = W // 4 or 1
    need = (L + X) // step
    best, best_i = 1e9, 0
    for i in range(0, max(1, len(rms) - need)):
        seg = rms[i : i + need]
        if len(seg) < need or seg.mean() < 1e-4:
            continue
        score = seg.std() / seg.mean()
        if score < best:
            best, best_i = score, i
    s = best_i * step
    seg = a[s : s + L + X].copy()
    if len(seg) < L + X:  # short recording

        seg = np.pad(seg, ((0, L + X - len(seg)), (0, 0)))
    body, tail = seg[:L].copy(), seg[L : L + X]
    f = np.linspace(0, 1, X)[:, None]
    # equal-power crossfade of the extra tail into the loop start
    body[:X] = body[:X] * np.sqrt(f) + tail * np.sqrt(1 - f)
    return norm(body, -3.0), best


def one_shot(a, start=None, max_len=4.0, rel=0.3):
    ons = onsets(a, rel=rel)
    o = ons[0] if start is None else int(start * SR)
    s = a[max(0, o - int(0.003 * SR)) : o + int(max_len * SR)].copy()
    return norm(fade_out(s, min(1.0, len(s) / SR * 0.3)))


def main(lib, veh, out):
    os.makedirs(out, exist_ok=True)
    report = []
    # ---- guns ----
    for folder, (gid, near) in GUNS.items():
        a = load(os.path.join(lib, folder, near + ".wav"))
        shots = extract_shots(a)
        if not shots:
            print("!! no shots in", folder)
            continue
        for i, s in enumerate(shots):
            write_ogg(s, os.path.join(out, "bank", gid, f"{i + 1}.ogg"))
        report.append(f"bank/{gid}: {len(shots)} shots from {folder}/{near}.wav ({', '.join(f'{len(s)/SR:.2f}s' for s in shots)})")

    # autocannon: single shots cut from a burst (mono field recording)
    ac = load(os.path.join(veh, "autocannon_burst.mp3"))
    ons = onsets(ac, rel=0.3, min_gap=0.08)
    for i, o in enumerate(ons[:4]):
        s = ac[max(0, o - 100) : o + int(0.9 * SR)].copy()
        write_ogg(punch(norm(fade_out(s, 0.4)), -8.0), os.path.join(out, "bank", "autocannon", f"{i + 1}.ogg"))
    report.append(f"bank/autocannon: {min(4, len(ons))} shots from autocannon_burst.mp3 (onsets {[round(o/SR,2) for o in ons[:6]]})")

    # tank cannon (one-shots used as bank too, for any Tank-reflection weapon)
    tc = load(os.path.join(veh, "tank_cannon_fire.mp3"))
    write_ogg(one_shot(tc, max_len=4.0), os.path.join(out, "bank", "tank_cannon", "1.ogg"))
    tcs = load(os.path.join(veh, "tank_cannon_shots.mp3"))
    for i, o in enumerate([x for j, x in enumerate(onsets(tcs, rel=0.4, min_gap=1.0))][:2]):
        s = tcs[max(0, o - 150) : o + int(3.5 * SR)].copy()
        write_ogg(norm(fade_out(s, 1.0)), os.path.join(out, "bank", "tank_cannon", f"{i + 2}.ogg"))
    report.append("bank/tank_cannon: tank_cannon_fire.mp3 + tank_cannon_shots.mp3")

    # ---- vehicle engines: global replacements by clip name ----
    engines = {
        "tank_engine_idle_rev.mp3": ["tank_engine_idle_2", "mbt_blue_engine", "mbt_red_engine"],
        "military_vehicle_engine_hum.mp3": ["apc_engine_idle"],
        "jeep_engine_rumbling_idle.mp3": ["jeep_loop", "Jeep_blue_engine", "Jeep_red_engine"],
        "diesel_truck_idle.mp3": ["Tractor_Engine_Idle_Loop_01"],
        "helicopter_exterior_bell407.mp3": ["helicopter_loop", "transportheli_blue_engine", "transportheli_red_engine",
                                            "gunship_blue_engine", "gunship_red_engine"],
        "prop_plane.mp3": ["plane_engine", "bomber_blue_engine", "bomber_red_engine"],
        "prop_plane_small.mp3": ["lightattackplane_blue_engine", "lightattackplane_red_engine"],
        "boat_outboard_constant.mp3": ["boat_engine_3", "rhib_engine_new"],
        "boat_motor.mp3": ["large_boat"],
    }
    for src, names in engines.items():
        a = load(os.path.join(veh, src))
        loop, score = stationary_loop(a, 6.0)
        for n in names:
            write_ogg(loop, os.path.join(out, "vehicles", n + ".ogg"))
        report.append(f"{', '.join(names)} <- {src} (6 s seamless loop, steadiness {score:.3f})")

    # ---- explosions and tank guns: global replacements ----
    ex_big = one_shot(load(os.path.join(veh, "explosion_massive.mp3")), max_len=6.0)
    ex_large = one_shot(load(os.path.join(veh, "explosion_large.mp3")), max_len=3.9)
    for n in ["explode_big", "explode_big_vehicle", "explode_big_boat"]:
        write_ogg(ex_big, os.path.join(out, "explosions", n + ".ogg"))
    for n in ["explode_medium", "grenade_explosion"]:
        write_ogg(ex_large, os.path.join(out, "explosions", n + ".ogg"))
    report.append("explode_big, explode_big_vehicle, explode_big_boat <- explosion_massive.mp3; explode_medium, grenade_explosion <- explosion_large.mp3")

    shutil.copy(os.path.join(veh, "LICENSES.txt"), os.path.join(out, "LICENSES-vehicles.txt"))
    with open(os.path.join(out, "LICENSES.txt"), "w") as f:
        f.write("All recordings in this folder are CC0 1.0 (public domain): https://creativecommons.org/publicdomain/zero/1.0/\n\n")
        f.write("Gunshots (bank/*): The Free Firearm Sound Library, https://opengameart.org/content/the-free-firearm-sound-library (CC0)\n")
        f.write("Vehicles, explosions, tank cannon, autocannon: freesound.org, see LICENSES-vehicles.txt (each file CC0)\n")
    with open(os.path.join(out, "BUILD-REPORT.txt"), "w") as f:
        f.write("\n".join(report) + "\n")
    print("\n".join(report))


if __name__ == "__main__":
    main(*sys.argv[1:4])
