# A burning wreck at night, lit in the game's units and gamma colors. python3 night.py <Dump dir> <out dir> <light 0|1> <wreck@time>...   (pip install bpy)
import bpy, sys, math, numpy as np
from mathutils import Matrix, Euler
D, O, lit = sys.argv[1], sys.argv[2], sys.argv[3] == '1'
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; meshes = {}
for l in open(D + '/meshes.txt'):
    if l.startswith('mesh'): cur = meshes.setdefault(int(l.split()[1]), []); continue
    cur.append([float(x) for x in l.split()])
meshes = {k: np.array(v) for k, v in meshes.items()}; paint = np.loadtxt(D + '/paint.txt').reshape(17 * 32, 8, 8, 4)
def material(n, c=None):
    m = bpy.data.materials.new(n); m.use_nodes = True; t = m.node_tree; b = next(x for x in t.nodes if x.type == 'BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value = 1; b.inputs['Specular IOR Level'].default_value = 0
    if c: b.inputs['Base Color'].default_value = (*c, 1)
    else:
        for name, to in (('col', 'Base Color'), ('em', 'Emission Color')): a = t.nodes.new('ShaderNodeVertexColor'); a.layer_name = name; t.links.new(a.outputs[0], b.inputs[to])
        b.inputs['Emission Strength'].default_value = 1.
    return m
def box(c, s, col, r=0):
    bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object; o.scale = s; o.location = c; o.rotation_euler = (0, 0, r); o.data.materials.append(material('b', col))
bpy.ops.mesh.primitive_plane_add(size=900); bpy.context.object.data.materials.append(material('g', (.36, .42, .24)))
box((0, 0, .8), (4.4, 2.1, 1), (.16, .16, .15), .2); box((-.3, 0, 1.5), (2, 1.8, .6), (.14, .14, .13), .2)
box((12, 9, 3), (9, 8, 6), (.62, .56, .46)); box((12, 9, 6.3), (10, 9, .7), (.42, .22, .17)); box((9, 4.95, 1.1), (1.1, .15, 2.2), (.30, .22, .15)); box((13, 4.95, 3), (1.4, .15, 1.2), (.2, .25, .3))
box((-10, 5, .9), (4.6, 2.2, 1.1), (.34, .38, .25), .7); box((-10.3, 4.8, 1.8), (2.2, 2, .8), (.30, .34, .22), .7)
def man(x, y, c): box((x, y, .45), (.35, .25, .9), c); box((x, y, 1.2), (.5, .3, .6), c); box((x, y, 1.66), (.27, .27, .3), tuple(.8 * k for k in c))
man(-5, -4, (.38, .42, .26)); man(6.5, -2, (.62, .22, .18)); man(-16, -6, (.38, .42, .26)); man(20, -4, (.62, .22, .18))
rng = np.random.default_rng(2)
for i in range(60):
    a, d = rng.uniform(.1, 3.04), rng.uniform(14, 90); bpy.ops.mesh.primitive_cone_add(vertices=7, radius1=2.4, depth=9, location=(math.cos(a) * d * 1.3, 8 + math.sin(a) * d, 5)); bpy.context.object.data.materials.append(material('t', (.17, .28, .18)))
moon = bpy.data.lights.new('m', 'SUN'); moon.energy = math.pi * .58; moon.angle = .01; moon.color = (.66, .77, 1); mo = bpy.data.objects.new('m', moon); mo.rotation_euler = Euler((math.radians(54), 0, math.radians(-50))); sc.collection.objects.link(mo)
W = bpy.data.worlds.new('w'); sc.world = W; W.use_nodes = True; n = W.node_tree; bg = n.nodes['Background']; path = n.nodes.new('ShaderNodeLightPath'); mix = n.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'
mix.inputs[6].default_value = (.155, .215, .35, 1); mix.inputs[7].default_value = (.08, .14, .25, 1); n.links.new(path.outputs['Is Camera Ray'], mix.inputs[0]); n.links.new(mix.outputs[2], bg.inputs[0])      # light from the sky; what the camera sees
# Unity: intensity / (1 + 25 d^2 / range^2). Blender's point light of P watts gives .02533 P / (d^2 + smooth) in the sun's units (measured).
s = 2.6; reach = min(40, 7 * s + 8); S = reach * reach / 25; lamp = bpy.data.lights.new('f', 'POINT'); lamp.color = (1, .5, .17); lamp.shadow_soft_size = 0; lamp.use_shadow = False; lamp.use_nodes = True
f = lamp.node_tree.nodes.new('ShaderNodeLightFalloff'); f.inputs[0].default_value = 1; f.inputs[1].default_value = S; lamp.node_tree.links.new(f.outputs[0], next(x for x in lamp.node_tree.nodes if x.type == 'EMISSION').inputs[1])
lo = bpy.data.objects.new('f', lamp); sc.collection.objects.link(lo); power = 3.5 * min(1.25, .45 + .22 * s)
cam = bpy.data.cameras.new('c'); cam.angle = math.radians(60); co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co; co.location = (-3, -25, 3.2); co.rotation_euler = (math.radians(93), 0, math.radians(-5))
sc.render.engine = 'CYCLES'; sc.cycles.samples = 12; sc.cycles.use_denoising = False; sc.cycles.max_bounces = 0; sc.cycles.diffuse_bounces = 0
sc.render.resolution_x, sc.render.resolution_y = 960, 540; sc.render.threads_mode = 'FIXED'; sc.render.threads = 1; sc.view_settings.view_transform = 'Raw'; fx = material('fx')
for name in sys.argv[4:]:
    t = float(name.split('@')[1]); k = 1 + .11 * math.sin(t * 2.3 + 3) + .10 * math.sin(t * 9.1 + 5.1) + .07 * math.sin(t * 14.7 + 8.7); lamp.energy = power * k * S / .02533 if lit else 0
    lo.location = (math.sin(t * 7.3) * s * .08, math.cos(t * 5.9) * s * .08, 1 + s * .7 + .8); V = []; col = []; em = []
    for x, y, z, size, turn, tilt, m, tile in np.loadtxt(D + '/' + name + '.txt', ndmin=2):
        a = meshes[int(m)]; R = np.array(Matrix.Rotation(math.radians(turn), 3, 'Y') @ Matrix.Rotation(math.radians(tilt), 3, 'X')); v = a[:, :3] @ R.T * size + [x, y, z]; V.append(np.c_[v[:, 0], v[:, 2], v[:, 1]])
        c = paint[int(tile), np.minimum(7, (a[:, 4] * 8).astype(int)), np.minimum(7, (a[:, 3] * 8).astype(int))]; col.append(c[:, :3] * (1 - c[:, 3:])); em.append(c[:, :3] * c[:, 3:])
    V = np.concatenate(V); me = bpy.data.meshes.new('fx'); me.from_pydata(V.tolist(), [], np.arange(len(V)).reshape(-1, 3)[:, ::-1].tolist())
    for n, a in (('col', col), ('em', em)): q = np.concatenate(a).reshape(-1, 3, 3)[:, ::-1].reshape(-1, 3); me.color_attributes.new(n, 'FLOAT_COLOR', 'POINT').data.foreach_set('color', np.c_[q, np.ones(len(q))][np.arange(len(q)).reshape(-1, 3)[:, ::-1].ravel()].ravel())
    ob = bpy.data.objects.new('fx', me); sc.collection.objects.link(ob); me.materials.append(fx); sc.render.filepath = O + '/' + name.replace('@', '_') + '.png'; bpy.ops.render.render(write_still=True); bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
