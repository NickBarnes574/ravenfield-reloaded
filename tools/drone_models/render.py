import math, sys, numpy as np
import matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection
from spec import ALL
COL = dict(Carbon='#171A1F', Metal='#2E333D', PropBlack='#21242C', Olive='#5C5F3B', Tan='#9C7B4E', Pack='#2E5C9A', Motor='#3E6B4A', Lens='#10161C', Team='#E45454')
def R(e):
    x, y, z = [math.radians(a) for a in e]
    Rx = np.array([[1,0,0],[0,math.cos(x),-math.sin(x)],[0,math.sin(x),math.cos(x)]])
    Ry = np.array([[math.cos(y),0,math.sin(y)],[0,1,0],[-math.sin(y),0,math.cos(y)]])
    Rz = np.array([[math.cos(z),-math.sin(z),0],[math.sin(z),math.cos(z),0],[0,0,1]])
    return Ry @ Rx @ Rz
def polys(p):
    k = p[0]; out = []
    if k == 'box':
        _, c, s, e, col = p; r = R(e); h = np.array(s) / 2; c = np.array(c)
        pts = [c + r @ np.array([(-h[0] if (i & 1) == 0 else h[0]), (-h[1] if (i & 2) == 0 else h[1]), (-h[2] if (i & 4) == 0 else h[2])]) for i in range(8)]
        for q in [(0,2,3,1),(4,5,7,6),(0,4,6,2),(1,3,7,5),(2,6,7,3),(0,1,5,4)]: out.append(([pts[i] for i in q], col))
    elif k == 'cyl':
        _, c, rad, l, n, e, col = p; r = R(e); c = np.array(c)
        top = c + r @ np.array([0, l/2, 0]); bot = c - r @ np.array([0, l/2, 0])
        for i in range(n):
            a0 = i*2*math.pi/n; a1 = (i+1)*2*math.pi/n
            o0 = r @ np.array([math.cos(a0)*rad, 0, math.sin(a0)*rad]); o1 = r @ np.array([math.cos(a1)*rad, 0, math.sin(a1)*rad])
            out.append(([bot+o0, top+o0, top+o1, bot+o1], col)); out.append(([top, top+o1, top+o0], col)); out.append(([bot, bot+o0, bot+o1], col))
    else:
        _, c, rad, l, n, e, col = p; r = R(e); c = np.array(c); tip = c + r @ np.array([0, l, 0])
        for i in range(n):
            a0 = i*2*math.pi/n; a1 = (i+1)*2*math.pi/n
            o0 = r @ np.array([math.cos(a0)*rad, 0, math.sin(a0)*rad]); o1 = r @ np.array([math.cos(a1)*rad, 0, math.sin(a1)*rad])
            out.append(([c+o0, tip, c+o1], col)); out.append(([c, c+o0, c+o1], col))
    return out
def rotor_parts(rt):
    P = []
    for a in rt['at']:
        base = (a[0], a[1] + rt['height'], a[2])
        P.append(('cyl', base, rt['width']*0.45, 0.012, 8, (0,0,0), 'Metal'))
        for i in range(rt['blades']):
            yaw = i*360/rt['blades'] + 20
            for f0, f1, wd in ((0.0, 0.45, 1.0), (0.45, 1.0, 0.62)):
                L = rt['length']*(f1-f0); mid = rt['length']*(f0+f1)/2
                c = np.array(base) + R((0, yaw, 0)) @ np.array([0, 0, mid])
                P.append(('box', tuple(c), (rt['width']*wd, 0.002, L), (0, yaw, 12), 'PropBlack'))
    return P
def draw(ax, spec, view):
    parts = spec['parts'] + sum(spec['payloads'], []) + rotor_parts(spec['rotors'])
    yaw, pitch = view
    V = R((pitch, yaw, 0)).T    # world -> camera
    light = np.array([0.4, 0.8, -0.45]); light /= np.linalg.norm(light)
    items = []
    for p in parts:
        for pts, col in polys(p):
            P3 = np.array(pts); n = np.cross(P3[1]-P3[0], P3[2]-P3[0]); nl = np.linalg.norm(n)
            if nl < 1e-12: continue
            n /= nl
            C = (V @ P3.T).T
            # Unity front faces are clockwise seen from outside; our winding gives normals = cross(b-a,c-a) pointing outward in a left-handed frame -> use abs shading
            shade = 0.45 + 0.55 * abs(np.dot(n, light))
            rgb = np.array(matplotlib.colors.to_rgb(COL[col])) * shade + 0.04
            items.append((C[:, 2].mean(), C[:, :2], np.clip(rgb, 0, 1)))
    items.sort(key=lambda t: -t[0])
    ax.add_collection(PolyCollection([i[1] for i in items], facecolors=[i[2] for i in items], edgecolors=[i[2]*0.7 for i in items], linewidths=0.2))
    ax.autoscale(); ax.set_aspect('equal'); ax.axis('off')
if __name__ == '__main__':
    views = [((-35, 25), '3/4 front'), ((180+30, 20), '3/4 rear'), ((90, 0), 'side'), ((0, 89), 'top')]
    fig, axs = plt.subplots(3, 4, figsize=(16, 11), facecolor='#8c9196')
    for row, name in enumerate(['Fpv', 'Bomb', 'Recon']):
        s = ALL[name]()
        for col, (v, label) in enumerate(views):
            ax = axs[row][col]; ax.set_facecolor('#8c9196'); draw(ax, s, v); ax.set_title(name + ' ' + label, fontsize=9)
    plt.tight_layout(); plt.savefig(sys.argv[1] if len(sys.argv) > 1 else 'models.png', dpi=110, facecolor='#8c9196')
