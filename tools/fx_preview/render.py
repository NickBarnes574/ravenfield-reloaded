# Renders what Dump.cs wrote. python3 render.py <dir> <out dir> <scene@time> [day|dusk]   (pip install bpy)
import bpy, sys, math, numpy as np
from mathutils import Matrix, Euler
D, O, name = sys.argv[1:4]; dusk = len(sys.argv) > 4 and sys.argv[4] == 'dusk'
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
meshes = {}
for l in open(D + '/meshes.txt'):
    if l.startswith('mesh'): cur = meshes.setdefault(int(l.split()[1]), []); continue
    cur.append([float(x) for x in l.split()])
meshes = {k: np.array(v) for k, v in meshes.items()}
paint = np.loadtxt(D + '/paint.txt').reshape(-1, 8, 8, 4)
P = np.loadtxt(D + '/' + name + '.txt', ndmin=2)
lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
V = []; col = []; em = []
for x, y, z, s, turn, tilt, m, tile in P:
    a = meshes[int(m)]; R = np.array(Matrix.Rotation(math.radians(turn), 3, 'Y') @ Matrix.Rotation(math.radians(tilt), 3, 'X'))
    v = a[:, :3] @ R.T * s + [x, y, z]; V.append(np.c_[v[:, 0], -v[:, 2] * -1, v[:, 1]])      # y up -> z up (mirrored: faces are two-sided here)
    t = paint[int(tile), np.minimum(7, (a[:, 4] * 8).astype(int)), np.minimum(7, (a[:, 3] * 8).astype(int))]
    c = lin(t[:, :3]); col.append(c * (1 - t[:, 3:])); em.append(c * t[:, 3:])
V = np.concatenate(V); col = np.concatenate(col); em = np.concatenate(em)
me = bpy.data.meshes.new('fx'); me.from_pydata(V.tolist(), [], np.arange(len(V)).reshape(-1, 3).tolist())
for n, a in (('col', col), ('em', em)):
    k = me.color_attributes.new(n, 'FLOAT_COLOR', 'POINT'); k.data.foreach_set('color', np.c_[a, np.ones(len(a))].ravel())
ob = bpy.data.objects.new('fx', me); sc.collection.objects.link(ob)
def material(n, c=None, emit=None):
    m = bpy.data.materials.new(n); m.use_nodes = True; t = m.node_tree; b = next(x for x in t.nodes if x.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = 1
    b.inputs['Specular IOR Level'].default_value = 0
    if c: b.inputs['Base Color'].default_value = (*c, 1)
    else:
        a = t.nodes.new('ShaderNodeVertexColor'); a.layer_name = 'col'; t.links.new(a.outputs[0], b.inputs['Base Color'])
        e = t.nodes.new('ShaderNodeVertexColor'); e.layer_name = 'em'; t.links.new(e.outputs[0], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 1.35
    return m
me.materials.append(material('fx'))
bpy.ops.mesh.primitive_plane_add(size=900); bpy.context.object.data.materials.append(material('ground', (.10, .115, .055) if not dusk else (.09, .08, .07)))
def box(c, s, col, r=0):
    bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object; o.scale = s; o.location = c; o.rotation_euler = (0, 0, r); o.data.materials.append(material('b', col))
kind = name.split('@')[0]
if kind in ('wreck', 'damage', 'critical', 'vehicle'): box((0, 0, .75), (4.4, 2.2, 1), (.05, .05, .05), .2); box((-.3, 0, 1.5), (2, 1.8, .7), (.04, .04, .04), .2)
if kind in ('hydra', 'missile'): box((4, 0, 3), (8, 9, 6), (.33, .09, .08)); box((4, 0, 6.4), (9, 10, .8), (.30, .05, .04))      # a house to hit
def heli(x, y, z):      # a stand-in
    a = set(bpy.data.objects); g = (.07, .08, .06)
    box((x + 1.2, y, z), (5, 1.7, 1.7), g); box((x + 3.9, y, z - .25), (1.4, 1.2, 1.0), (.03, .05, .08)); box((x - 4, y, z + .3), (6, .5, .6), g); box((x - 6.8, y, z + .9), (.9, .2, 1.8), g); box((x + .8, y, z + 1.0), (2.6, 1.1, .7), (.05, .055, .045)); box((x + .8, y, z + 1.6), (.3, .3, .6), g); box((x + .8, y, z + 1.95), (11, .35, .06), (.02, .02, .02), .5); box((x + .8, y, z + 1.95), (11, .35, .06), (.02, .02, .02), 2.07); box((x + 1, y, z - .9), (.9, 4, .15), g)
    bpy.context.view_layer.update(); return [o for o in bpy.data.objects if o not in a]
if kind == 'stages':
    for k in range(4): heli(-27 + 18 * k, 0, 1.3)
H = heli(0, 0, 12.7) if kind == 'flying' else []; H0 = [o.location.copy() for o in H]
for o, l in zip(H, H0): o.location.x = l.x - 62 + 12 * float(name.split('@')[1])
def man(x, y):     # 1.8 m, for scale
    c = (.05, .10, .28); box((x, y, .45), (.35, .25, .9), (.04, .05, .10)); box((x, y, 1.2), (.5, .3, .6), c); box((x, y, 1.66), (.25, .25, .28), (.03, .06, .2))
w = {'flash': 9, 'grenade': 11, 'rocket': 13, 'hydra': 27, 'missile': 27, 'shell': 17, 'charge': 20, 'vehicle': 18, 'bomb': 74, 'wreck': 24, 'signal': 118, 'air': 118, 'screen': 18, 'damage': 20, 'stages': 64, 'flying': 84, 'critical': 20, 'trail': 26}[kind]
man(-w * .27, -w * .12); man(w * .3, w * .05)
rng = np.random.default_rng(2)
for i in range(60 if w < 100 else 400):
    a, d = rng.uniform(0, 6.28), rng.uniform(1.6 if w < 100 else .4, 5 if w < 100 else 3.5) * w
    if math.sin(a) < .15 and kind != 'air': continue
    bpy.ops.mesh.primitive_cone_add(vertices=7, radius1=2.4, depth=9, location=(math.cos(a) * d, math.sin(a) * d, 5)); bpy.context.object.data.materials.append(material('t', (.035, .06, .04)))
sun = bpy.data.lights.new('sun', 'SUN'); sun.energy = 1.0 if dusk else 3.6; sun.angle = .01; sun.color = (1, .55, .35) if dusk else (1, .95, .85)
so = bpy.data.objects.new('sun', sun); so.rotation_euler = Euler((math.radians(78 if dusk else 48), 0, math.radians(-62))); sc.collection.objects.link(so)
W = bpy.data.worlds.new('w'); sc.world = W; W.use_nodes = True; bg = W.node_tree.nodes['Background']; bg.inputs[0].default_value = (.10, .11, .22, 1) if dusk else (.36, .52, .72, 1); bg.inputs[1].default_value = .6 if dusk else .75
cam = bpy.data.cameras.new('c'); cam.angle = math.radians(50); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
co.location = (0, -w * 1.25, 1.7 + w * .02); co.rotation_euler = (math.radians(90 + (13 if kind in ('stages', 'flying', 'bomb', 'signal', 'wreck', 'damage', 'critical') else 6)), 0, 0)
if kind == 'air': co.location = (30, -330, 130); co.rotation_euler = (math.radians(76), 0, math.radians(4))      # from a helicopter 330 m away
sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.use_denoising = False; sc.cycles.max_bounces = 3
sc.render.resolution_x, sc.render.resolution_y = 720, 540; sc.view_settings.view_transform = 'Standard'
sc.render.filepath = O + '/' + name.replace('@', '_') + ('_dusk' if dusk else '') + '.png'; bpy.ops.render.render(write_still=True)
