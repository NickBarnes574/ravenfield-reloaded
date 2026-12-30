# Writes the generated model block into src/RavenfieldController/DroneMeshes.cs (between BEGIN/END GENERATED).
# Usage: python3 tools/drone_models/emit.py   (preview: python3 tools/drone_models/render.py out.png)
from spec import ALL
def f(x):
    s = ('%.4f' % x).rstrip('0').rstrip('.')
    if s in ('-0', ''): s = '0'
    return s + 'f'
def v(t): return 'new Vector3(%s, %s, %s)' % tuple(f(a) for a in t)
def e(t): return 'Quaternion.identity' if all(abs(a) < 1e-9 for a in t) else 'E(%s, %s, %s)' % tuple(f(a) for a in t)
def col(c): return 'team' if c == 'Team' else c
def line(k, p):
    if p[0] == 'box': return '%s.Box(%s, %s, %s, %s);' % (k, v(p[1]), v(p[2]), e(p[3]), col(p[4]))
    if p[0] == 'cyl': return '%s.Cyl(%s, %s, %s, %d, %s, %s);' % (k, v(p[1]), f(p[2]), f(p[3]), p[4], e(p[5]), col(p[6]))
    return '%s.Cone(%s, %s, %s, %d, %s, %s);' % (k, v(p[1]), f(p[2]), f(p[3]), p[4], e(p[5]), col(p[6]))
out = []
for name in ('Fpv', 'Bomb', 'Recon'):
    s = ALL[name]()
    out.append('        static void %s(Parts p, Color team)\n        {\n            var k = new Kit();' % name)
    out += ['            ' + line('k', q) for q in s['parts']]
    out.append('            k.Make(p.Body, "frame");')
    if s['payloads']:
        out.append('            var rack = new GameObject("bombs").transform; rack.SetParent(p.Body, false);')
        out.append('            var bombs = new List<Transform>();')
        for i, pl in enumerate(s['payloads']):
            out.append('            var b%d = new Kit();' % i)
            out += ['            ' + line('b%d' % i, q) for q in pl]
            out.append('            bombs.Add(b%d.Make(rack, "bomb %d"));' % (i, i + 1))
        out.append('            p.Payload = rack.gameObject; p.Bombs = bombs.ToArray();')
    rt = s['rotors']
    out.append('            p.Rotors = Rotors(p.Body, new[] { %s }, %s, %d, %s, %s);' % (', '.join(v(a) for a in rt['at']), f(rt['height']), rt['blades'], f(rt['length']), f(rt['width'])))
    out.append('            p.CamMount = Mount(p.Body, %s);' % v(s['cam']))
    out.append('        }\n')
import os, sys
target = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'src', 'RavenfieldController', 'DroneMeshes.cs')
src = open(target).read()
a = src.index('// BEGIN GENERATED\n') + len('// BEGIN GENERATED\n'); b = src.index('        // END GENERATED')
open(target, 'w').write(src[:a] + '\n'.join(out) + src[b:])
print('wrote', len(out), 'lines into', target)
