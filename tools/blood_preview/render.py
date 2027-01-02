# Renders what Dump.cs wrote. python3 render.py <dir> <out dir> <first> <last> <step> [grass|snow] [close|wide] [fps of the dump]   (pip install bpy)
import bpy, sys, math, numpy as np
from mathutils import Matrix, Vector
D, O = sys.argv[1:3]; F0, F1, FS = map(int, sys.argv[3:6]); ground = sys.argv[6] if len(sys.argv) > 6 else 'grass'; view = sys.argv[7] if len(sys.argv) > 7 else 'wide'; FPS = int(sys.argv[8]) if len(sys.argv) > 8 else 24
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
meshes = {}
for l in open(D + '/meshes.txt'):
    if l.startswith('mesh'): cur = meshes.setdefault(int(l.split()[1]), []); continue
    cur.append([float(x) for x in l.split()])
meshes = {k: np.array(v)[:, :3] for k, v in meshes.items()}
def material(n, c=None):
    m = bpy.data.materials.new(n); m.use_nodes = True; t = m.node_tree; b = next(x for x in t.nodes if x.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = 1; b.inputs['Specular IOR Level'].default_value = 0
    if c: b.inputs['Base Color'].default_value = (*c, 1)
    else: a = t.nodes.new('ShaderNodeVertexColor'); a.layer_name = 'col'; t.links.new(a.outputs[0], b.inputs['Base Color'])
    return m
paint = material('paint')
def mesh(name, V, col):
    me = bpy.data.meshes.new(name); me.from_pydata(V.tolist(), [], np.arange(len(V)).reshape(-1, 3).tolist())
    k = me.color_attributes.new('col', 'FLOAT_COLOR', 'POINT'); k.data.foreach_set('color', np.c_[lin(col), np.ones(len(col))].ravel()); me.materials.append(paint); return me
def add(name, me): o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); return o
def man(f, y):
    a = np.loadtxt(D + '/soldier-%s.txt' % f); o = add(f, mesh(f, a[:, :3], a[:, 3:] / 255)); o.location = (0, y, 0); o.rotation_euler = (0, 0, -math.pi / 2); return o
left = man('eagle', 1.2); right = man('raven', -1.2)
bpy.ops.mesh.primitive_plane_add(size=300); bpy.context.object.data.materials.append(material('g', (.80, .84, .90) if ground == 'snow' else (.13, .15, .07)))
bpy.ops.mesh.primitive_cube_add(size=1); w = bpy.context.object; w.scale = (.25, 4, 2.6); w.location = (2.3 + .125, 2.3, 1.3); w.data.materials.append(material('w', (.42, .40, .36)))
sun = bpy.data.lights.new('sun', 'SUN'); sun.energy = 2.6 if ground == 'snow' else 3.6; sun.angle = .01; sun.color = (1, .95, .85); so = add('sun', sun); so.rotation_euler = (math.radians(42), 0, math.radians(-40))
W = bpy.data.worlds.new('w'); sc.world = W; W.use_nodes = True; bg = W.node_tree.nodes['Background']; bg.inputs[0].default_value = (.42, .56, .74, 1); bg.inputs[1].default_value = .6
cam = bpy.data.cameras.new('c'); co = add('c', cam); sc.camera = co
eye, to, cam.angle = (Vector((-2.6, -6.2, 2.3)), Vector((.75, 0, .75)), math.radians(46)) if view == 'wide' else (Vector((-.6, -4.4, 2.0)), Vector((.9, -.6, .5)), math.radians(44))
co.location = eye; co.rotation_euler = (to - eye).to_track_quat('-Z', 'Y').to_euler()
sc.render.engine = 'CYCLES'; sc.cycles.samples = 10; sc.render.threads_mode = 'FIXED'; sc.render.threads = 1; sc.cycles.use_denoising = False; sc.cycles.max_bounces = 2; sc.render.resolution_x, sc.render.resolution_y = 800, 450; sc.view_settings.view_transform = 'Standard'; sc.render.use_persistent_data = True
fx = None
for f in range(F0, F1, FS):
    V = []; col = []
    for l in open(D + '/f%03d.txt' % f):
        p = l.split(); v = list(map(float, p[1:]))
        if p[0] == 's': V.append([v[:3]]); col.append([v[3:6]]); continue
        R = np.array(Matrix.Rotation(math.radians(v[4]), 3, 'Y') @ Matrix.Rotation(math.radians(v[5]), 3, 'X')); a = meshes[int(v[6])] @ R.T * v[3] + v[:3]; V.append(a); col.append([v[7:10]] * len(a))
    if fx: me = fx.data; bpy.data.objects.remove(fx); bpy.data.meshes.remove(me); fx = None
    if V: V = np.concatenate(V); fx = add('fx', mesh('fx', np.c_[V[:, 0], -V[:, 2], V[:, 1]], np.concatenate(col))); fx.visible_shadow = False      # marks cast none in the game
    t = f / FPS - 2.15; k = max(0, min(1, t / .75)); k = k * k      # the one who is hit hardest falls over
    right.rotation_euler = (Matrix.Rotation(k * math.radians(86), 3, 'Y') @ Matrix.Rotation(-math.pi / 2, 3, 'Z')).to_euler(); right.location = (0, -1.2, .16 * k)
    sc.render.filepath = O + '/%s_%s_%03d.png' % (ground, view, f); bpy.ops.render.render(write_still=True)
