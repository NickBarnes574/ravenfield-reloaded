# Writes latest/manifest.json from the files in latest/. Usage: python3 make_manifest.py <reloaded ver> <reloaded commit> <coop commit> "<notes>"
import hashlib, json, os, sys, datetime
d = os.path.join(os.path.dirname(os.path.abspath(__file__)), "latest")
files = []
for n in sorted(os.listdir(d)):
    if n == "manifest.json": continue
    b = open(os.path.join(d, n), "rb").read()
    files.append({"name": n, "size": len(b), "sha256": hashlib.sha256(b).hexdigest()})
m = {"published": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%d %H:%M UTC"),
     "reloaded": {"version": sys.argv[1], "commit": sys.argv[2]},
     "coop": {"commit": sys.argv[3]}, "notes": sys.argv[4], "files": files}
json.dump(m, open(os.path.join(d, "manifest.json"), "w"), indent=2)
print(json.dumps(m, indent=2))
