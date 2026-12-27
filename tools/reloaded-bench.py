#!/usr/bin/env python3
"""PERF-01a: measure how long Ravenfield takes to load Workshop content, by starting the game over and over.

    python3 reloaded-bench.py            every mod set, 1 cold and 3 warm launches each, then the bundle test
    python3 reloaded-bench.py --quick    your own mods only, 1 cold and 2 warm launches, then the bundle test
    python3 reloaded-bench.py --compare  your own mods, the game's own loading against faster mod loading, 4 launches
    python3 reloaded-bench.py --freeze   find the splash freeze: 30 short launches without mods, in three kinds
    python3 reloaded-bench.py --freeze-check  12 short launches of the kinds that froze or stalled
    python3 reloaded-bench.py --list     show the planned launches and exit

Lives in <game>/BepInEx/Reloaded/perf/. Needs Ravenfield: Reloaded 0.85.20.27 or newer, Linux and Steam.
Ctrl+C stops it at any time; if the game is open then, it finishes its run and closes by itself.
If the game freezes (nothing written for 90 seconds; it normally writes every second), the script closes that game
and tries the launch once more.

For each launch it writes next-run.txt, which the game reads once and deletes. The game picks the mods in memory, so
your switches on the Mods page are never touched. Files under BepInEx/config and BepInEx/Reloaded are copied first,
and any the launches changed are put back. Workshop and game files are only read.
--freeze also switches UnityExplorer off for a third of its launches, by renaming its DLL, and back on afterwards.
"Cold" asks Linux to forget its cached copies of the Workshop and game files, so they really come from the disk.
Results: runs.csv, open-tests.csv, conditions.csv and one set of perf-* files per launch, all in this folder.
"""
import argparse, csv, os, shutil, signal, subprocess, sys, time
from pathlib import Path

APP = "636480"
START_LIMIT, RUN_LIMIT, OPEN_LIMIT = 300, 17 * 60, 45 * 60    # seconds; the game stops itself a little earlier
FREEZE = 90
WAYS = {"0": "own", "1": "faster"}    # how mods are loaded: the game's own way, or several files unpacked at once
SETS = ["current", "0", "25", "75", "all"]


def find_game(start):
    for d in [start, *start.parents]:
        if (d / "ravenfield_Data").is_dir():
            return d
    sys.exit("Put this script in <game>/BepInEx/Reloaded/perf, or pass --game <game folder>.")


def make_plan(sets, cold, warm, open_test):
    """Cold launches first (they also fill the cache for the warm ones), then rounds with a rotated order, so that a
    laptop slowly getting hotter does not always hit the same set."""
    plan = []
    for r in range(cold + warm):
        temp = "cold" if r < cold else "warm"
        k = r % len(sets)
        plan += [dict(set=s, temp=temp, mode="load") for s in sets[k:] + sets[:k]]
    if open_test:
        plan.append(dict(set="0", temp="warm", mode="open"))
    for i, p in enumerate(plan, 1):
        p["run"] = f"{i:02d}-{'open' if p['mode'] == 'open' else p['set']}-{p['temp']}"
    return plan


def make_comparison(sets):
    """The game's own loading (ahead=0) and faster mod loading (ahead=1) in turn, each once cold and once warm. The
    order is mirrored, so that a laptop getting hotter does not favor one of them."""
    plan = []
    for s in sets:
        plan += [dict(set=s, temp=t, mode="load", ahead=a) for t, a in (("cold", 0), ("cold", 1), ("warm", 1), ("warm", 0))]
    for i, p in enumerate(plan, 1):
        p["run"] = f"{i:02d}-{p['set']}-{p['temp']}-{WAYS[str(p['ahead'])]}"
    return plan


FREEZE_KINDS = ["normal", "no-explorer", "no-probes"]


def make_freeze_test(rounds, check=False):
    """The same short launch in three kinds, in turn: as in the earlier benchmarks, without UnityExplorer, and without
    the timing patches (close to a normal launch)."""
    kinds = []
    for r in range(rounds):
        k = r % len(FREEZE_KINDS)
        kinds += FREEZE_KINDS[k:] + FREEZE_KINDS[:k]
    if check:
        kinds = ["no-probes"] + ["normal"] * 10 + ["no-probes"]
    plan = [dict(set="0", temp="warm", mode="load", probes=int(kind != "no-probes"), kind=kind) for kind in kinds]
    for i, p in enumerate(plan, 1):
        p["run"] = f"{i:02d}-{p['kind']}"
    return plan


def switch_explorer(game, on):
    """Renames UnityExplorer's DLL, which BepInEx then does not find. Returns True if it is there."""
    found = False
    for f in list((game / "BepInEx/plugins/sinai-dev-UnityExplorer").glob("UnityExplorer*.dll*")):
        live = f.name.endswith(".dll")
        if live or f.name.endswith(".dll.off-for-test"):
            found = True
        if on and f.name.endswith(".dll.off-for-test"):
            f.rename(f.with_name(f.name[:-len(".off-for-test")]))
        elif not on and live:
            f.rename(f.with_name(f.name + ".off-for-test"))
    return found


def frozen_details(game, perf, tag):
    """What a frozen game is doing: processor time used by each of its threads over 3 seconds, and its logs."""
    out = perf / f"freeze-{tag}"
    out.mkdir(exist_ok=True)

    def threads():
        got = {}
        for c in Path("/proc").glob("[0-9]*/cmdline"):
            try:
                if not c.read_bytes().lower().split(b"\0")[0].endswith((b"ravenfield.exe", b"ravenfield.x86_64")):
                    continue
                for t in (c.parent / "task").iterdir():
                    name, rest = (t / "stat").read_text().split("(", 1)[1].rsplit(") ", 1)
                    v = rest.split()
                    got[t.name] = (name, v[0], int(v[11]) + int(v[12]), first_line(t / "wchan"))
            except OSError:
                continue
        return got

    before = threads()
    time.sleep(3)
    after = threads()
    lines = ["thread,name,state,cpu_total_ticks,cpu_in_3_s_ticks,waiting_in"]
    lines += [f"{i},{n},{st},{cpu},{cpu - before.get(i, (0, 0, cpu))[2]},{w}" for i, (n, st, cpu, w) in after.items()]
    (out / "threads.csv").write_text("\n".join(lines) + "\n")
    unity = game.parents[1] / f"compatdata/{APP}/pfx/drive_c/users/steamuser/AppData/LocalLow/SteelRaven7/RavenfieldSteam/Player.log"
    for f in (unity, game / "BepInEx/LogOutput.log"):
        try:
            shutil.copy2(f, out / f.name)
        except OSError:
            pass


def game_running():
    for p in Path("/proc").glob("[0-9]*/cmdline"):
        try:
            words = p.read_bytes().lower().split(b"\0")
        except OSError:
            continue
        if any(w.endswith((b"ravenfield.exe", b"ravenfield.x86_64")) for w in words):
            return True
    return False


def close_frozen_game():
    """Ends the game process itself (its own name comes first in its command line), not Steam or Proton around it.
    Only called for a game this script launched: it refuses to start while another one is open."""
    for p in Path("/proc").glob("[0-9]*/cmdline"):
        try:
            if p.read_bytes().lower().split(b"\0")[0].endswith((b"ravenfield.exe", b"ravenfield.x86_64")):
                os.kill(int(p.parent.name), signal.SIGKILL)
        except OSError:
            continue


def last_written(perf, tag):
    times = []
    for f in perf.glob(f"perf-*{tag}*"):
        try:
            times.append(f.stat().st_mtime)
        except OSError:
            pass
    return max(times, default=0)


def wait_for(test, limit, step=1.0):
    end = time.monotonic() + limit
    while time.monotonic() < end:
        if test():
            return True
        time.sleep(step)
    return False


def forget_cache(folders):
    """Drops clean cached pages of these files. Opens them read-only and needs no root."""
    n = 0
    for folder in folders:
        for root, _, names in os.walk(folder):
            for name in names:
                try:
                    fd = os.open(os.path.join(root, name), os.O_RDONLY | os.O_NONBLOCK)
                except OSError:
                    continue
                try:
                    os.posix_fadvise(fd, 0, 0, os.POSIX_FADV_DONTNEED)
                    n += 1
                except OSError:
                    pass
                finally:
                    os.close(fd)
    return n


def first_line(path):
    try:
        return Path(path).read_text().strip().splitlines()[0]
    except (OSError, IndexError):
        return ""


def conditions():
    try:
        profile = subprocess.run(["powerprofilesctl", "get"], capture_output=True, text=True, timeout=5).stdout.strip()
    except (OSError, subprocess.SubprocessError):
        profile = ""
    mains = [first_line(p / "online") for p in Path("/sys/class/power_supply").glob("*") if first_line(p / "type") == "Mains"]
    temps = [int(t) for t in (first_line(p) for p in Path("/sys/class/thermal").glob("thermal_zone*/temp")) if t.isdigit()]
    memory = dict(line.split(":", 1) for line in Path("/proc/meminfo").read_text().splitlines())
    return dict(power_profile=profile, plugged_in="1" if "1" in mains else "0" if mains else "",
                governor=first_line("/sys/devices/system/cpu/cpu0/cpufreq/scaling_governor"),
                hottest_c=max(temps) // 1000 if temps else "", load_1min=os.getloadavg()[0],
                free_memory_mb=int(memory["MemAvailable"].split()[0]) // 1024)


def append_csv(path, row):
    new = not path.exists()
    with path.open("a", newline="") as f:
        w = csv.DictWriter(f, row.keys())
        if new:
            w.writeheader()
        w.writerow(row)


def rows(path, session):
    if not path.exists():
        return []
    with path.open(newline="") as f:
        return [r for r in csv.DictReader(f) if r["session"] == session]


class Settings:
    """A copy of the mod's settings and saved lists, to put back whatever the launches change."""

    def __init__(self, game, perf, session):
        self.game, self.perf = game, perf
        self.copy = perf / f"settings-before-{session}"
        for f in self.files():
            to = self.copy / f.relative_to(game)
            to.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(f, to)

    def files(self):
        for top in ("BepInEx/config", "BepInEx/Reloaded"):
            for f in (self.game / top).rglob("*"):
                if f.is_file() and self.perf not in f.parents and f.stat().st_size < 5_000_000:
                    yield f

    def put_back(self):
        changed = []
        for saved in self.copy.rglob("*"):
            if not saved.is_file():
                continue
            name = saved.relative_to(self.copy)
            live = self.game / name
            if not live.exists() or live.read_bytes() != saved.read_bytes():
                live.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(saved, live)
                changed.append(str(name))
        return changed


def keep_awake():
    """Runs this script again under GNOME's or systemd's inhibitor: a blanked screen can slow the game to 1 fps."""
    if os.environ.get("RELOADED_BENCH_AWAKE"):
        return
    env = dict(os.environ, RELOADED_BENCH_AWAKE="1")
    again = [sys.executable, os.path.abspath(__file__), *sys.argv[1:]]
    for hold in (["gnome-session-inhibit", "--inhibit", "idle:suspend", "--reason", "Loading benchmark"],
                 ["systemd-inhibit", "--what=idle:sleep", "--why=Loading benchmark"]):
        if shutil.which(hold[0]) and subprocess.run([*hold, "true"], capture_output=True).returncode == 0:
            os.execvpe(hold[0], [*hold, *again], env)
    print("Could not keep the screen on: turn off the screen timeout yourself while this runs.")


def launch(perf, session, number, total, p):
    order = perf / "next-run.txt"
    temporary = perf / "next-run.tmp"
    temporary.write_text("".join(f"{k}={v}\n" for k, v in dict(created=int(time.time()), session=session, number=number, of=total, **p).items()))
    temporary.replace(order)
    try:
        subprocess.Popen(["steam", "-applaunch", APP], stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, start_new_session=True)
        if not wait_for(lambda: not order.exists(), START_LIMIT):
            return "the game did not pick up the run (is Reloaded 0.85.20.27 installed, and is Steam showing a question?)"
        claimed, tag = time.time(), f"{session}-{p['run']}"
        frozen = lambda: (time.time() - max(claimed, last_written(perf, tag)) > FREEZE
                          or ("kind" in p and any(perf.glob(f"perf-*{tag}-freeze.txt"))))
        if not wait_for(lambda: not game_running() or frozen(), OPEN_LIMIT if p["mode"] == "open" else RUN_LIMIT):
            return "the game is still open; please close it"
        if game_running():
            if "kind" in p:
                frozen_details(perf.parents[2], perf, tag)
            close_frozen_game()
            if not wait_for(lambda: not game_running(), 60):
                return "the game froze and did not close; please close it"
            if not any(r["run"] == p["run"] for r in rows(perf / "runs.csv", session)):
                return "froze"
    finally:
        order.unlink(missing_ok=True)
    done = [r for r in rows(perf / "runs.csv", session) if r["run"] == p["run"]]
    return done[0]["result"] if done else "the game closed without a result"


def report(perf, session):
    got = [r for r in rows(perf / "runs.csv", session) if r["mode"] == "load" and r["result"] == "ok"]
    if got:
        print(f"\n{'mods':>5} {'files':>6} {'MB':>6}  {'launch':6} {'loading':7} {'runs':>4}  {'content load':>22}  {'start to Home':>14}")
    for s in dict.fromkeys(r["set"] for r in got):
        for temp in ("cold", "warm"):
            for way in WAYS:
                g = [r for r in got if r["set"] == s and r["temp"] == temp and r["ahead"] == way]
                if not g:
                    continue
                load = sorted(float(r["content_wall_ms"]) / 1000 for r in g)
                home = sorted(float(r["process_to_home_ms"]) / 1000 for r in g)
                print(f"{g[0]['mods']:>5} {g[0]['files']:>6} {float(g[0]['mb']):6.0f}  {temp:6} {WAYS[way]:7} {len(g):>4}  "
                      f"{load[len(load) // 2]:6.1f} s ({load[0]:.1f}-{load[-1]:.1f})".ljust(64) + f"  {home[len(home) // 2]:8.1f} s")
        if {r["ahead"] for r in got if r["set"] == s} == set(WAYS):
            prints = {r["content"] for r in got if r["set"] == s}
            print("      loaded content: " + ("identical in every launch" if len(prints) == 1 and "" not in prints else "DIFFERENT between launches"))
    passes = rows(perf / "open-tests.csv", session)
    if passes:
        print("\nbundle test")
    for r in passes:
        what = "make LZ4 copies" if r["pass"] == "copy" else f"{r['source']}, {r['lanes']} at a time" + (", fast settings" if r["fast"] == "1" else "")
        print(f"  {what:34} {float(r['wall_ms']) / 1000:7.1f} s" + (f"  ({r['failed']} failed)" if r["failed"] != "0" else ""))


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--quick", action="store_true", help="your own mods only, 1 cold and 2 warm launches, then the bundle test")
    a.add_argument("--compare", action="store_true", help="your own mods: the game's own loading against faster mod loading")
    a.add_argument("--freeze", action="store_true", help="find the splash freeze: short launches without mods, in three kinds")
    a.add_argument("--freeze-check", action="store_true", help="after a fix: 12 short launches of the kinds that froze or stalled")
    a.add_argument("--rounds", type=int, default=10, help="launches of each kind for --freeze (10)")
    a.add_argument("--sets", help="comma-separated: current, all, or a number of mods")
    a.add_argument("--cold", type=int)
    a.add_argument("--warm", type=int)
    a.add_argument("--no-open", action="store_true", help="skip the bundle test")
    a.add_argument("--only-open", action="store_true", help="only the bundle test")
    a.add_argument("--list", action="store_true", help="show the planned launches and exit")
    a.add_argument("--game", type=Path)
    o = a.parse_args()
    sets = o.sets.split(",") if o.sets else ["current"] if o.quick or o.compare else SETS
    if bad := [s for s in sets if s not in ("current", "all") and not s.isdigit()]:
        a.error(f"unknown set: {', '.join(bad)}")
    cold = 1 if o.cold is None else o.cold
    warm = (2 if o.quick else 3) if o.warm is None else o.warm
    plan = make_plan(sets, 0 if o.only_open else cold, 0 if o.only_open else warm, not o.no_open)
    if o.freeze_check:
        o.freeze = True
    if o.freeze:
        plan = make_freeze_test(o.rounds, o.freeze_check)
    if o.compare:
        plan = make_comparison(sets)
    if o.list:
        print("\n".join(p["run"] for p in plan))
        return
    game = find_game((o.game or Path(__file__).parent).resolve())
    if not shutil.which("steam"):
        sys.exit("The steam command was not found.")
    if game_running():
        sys.exit("Ravenfield is open. Close it first, then run this again.")
    keep_awake()
    has_explorer = switch_explorer(game, True)    # also repairs a test that was cut off
    if o.freeze and not has_explorer:
        plan = [p for p in plan if p["kind"] != "no-explorer"]

    perf = game / "BepInEx/Reloaded/perf"
    perf.mkdir(parents=True, exist_ok=True)
    session = time.strftime("%Y%m%d-%H%M%S")
    settings = Settings(game, perf, session)
    c = conditions()
    print(f"{len(plan)} launches. Leave the laptop alone and plugged in; the game opens and closes by itself. Ctrl+C stops.")
    if c["plugged_in"] == "0":
        print("Note: running on battery, which can slow loading. Plug it in for a fair result.")
    misses = 0
    try:
        for i, p in enumerate(plan, 1):
            if p["temp"] == "cold":
                forget_cache([game.parents[1] / "workshop/content" / APP, game])
            append_csv(perf / "conditions.csv", dict(session=session, run=p["run"], time=time.strftime("%Y-%m-%d %H:%M:%S"), **conditions()))
            print(f"[{i}/{len(plan)}] {p['run']} ...", end=" ", flush=True)
            t = time.monotonic()
            if o.freeze:
                switch_explorer(game, p["kind"] != "no-explorer")
            result = launch(perf, session, i, len(plan), p)
            print(f"{result} ({time.monotonic() - t:.0f} s)", flush=True)
            if o.freeze:
                append_csv(perf / "freeze-tests.csv", dict(session=session, run=p["run"], kind=p["kind"], result=result))
            if result == "froze" and not o.freeze:
                time.sleep(8)
                p["run"] += "-again"
                print("      closed it, trying once more ...", end=" ", flush=True)
                t = time.monotonic()
                result = launch(perf, session, i, len(plan), p)
                print(f"{result} ({time.monotonic() - t:.0f} s)", flush=True)
            misses = 0 if result == "ok" or (o.freeze and result == "froze") else misses + 1
            if misses == 2 or game_running():
                print("Stopping here.")
                break
            time.sleep(8)    # Steam syncs the game's cloud files after it closes
    except KeyboardInterrupt:
        print("\nStopped.")
        wait_for(lambda: not game_running(), 180)
    finally:
        switch_explorer(game, True)
        if game_running():
            print(f"The game is still open, so your settings were not checked. The copy is in {settings.copy}")
        else:
            changed = settings.put_back()
            print("Settings put back: " + ", ".join(changed) if changed else "Your settings are unchanged.")
    if o.freeze:
        done = rows(perf / "freeze-tests.csv", session)
        for kind in FREEZE_KINDS:
            of = [r["result"] for r in done if r["kind"] == kind]
            if of:
                longest = [float(r["longest_frame_ms"]) / 1000 for r in rows(perf / "runs.csv", session) if kind in r["run"]]
                print(f"  {kind:12} froze {of.count('froze')} of {len(of)}" + (f", longest pause {max(longest):.1f} s" if longest else ""))
    else:
        report(perf, session)


if __name__ == "__main__":
    main()
