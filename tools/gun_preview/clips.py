# python3 clips.py <in dir> <out dir> <clip> <part> <parts>: renders Clip.cs's frames (pip install bpy)
import bpy,sys,math,glob,os,numpy as np
from mathutils import Vector
D,O,name,part,parts=sys.argv[1:4]+[int(x) for x in sys.argv[4:6]]
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
lin=lambda c:np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
def mat(col=None):
    m=bpy.data.materials.new('m'); m.use_nodes=True; t=m.node_tree; b=next(x for x in t.nodes if x.type=='BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value=1; b.inputs['Specular IOR Level'].default_value=0
    if col: b.inputs['Base Color'].default_value=(*col,1); return m
    a=t.nodes.new('ShaderNodeVertexColor'); a.layer_name='c'; e=t.nodes.new('ShaderNodeVertexColor'); e.layer_name='e'
    t.links.new(a.outputs[0],b.inputs['Base Color']); t.links.new(a.outputs[1],b.inputs['Alpha']); t.links.new(e.outputs[0],b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value=1.25; return m
fx=mat(); dark=mat((.022,.023,.026)); grey=mat((.05,.052,.055)); cloth=mat((.05,.09,.24)); skin=mat((.035,.06,.17)); olive=mat((.06,.075,.035)); wood=mat((.12,.06,.03))
def box(c,s,m,r=(0,0,0)): bpy.ops.mesh.primitive_cube_add(size=1,location=c,rotation=r); o=bpy.context.object; o.scale=s; o.data.materials.append(m)
def tube(x0,x1,y,z,d,m): bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=d/2,depth=x1-x0,location=((x0+x1)/2,y,z),rotation=(0,math.pi/2,0)); bpy.context.object.data.materials.append(m)
Y={'tank':2.,'rpg':1.55}.get(name,1.5)
def soldier(x):
    box((x,.28,.45),(.22,.2,.9),skin); box((x-.05,.05,.45),(.22,.2,.9),skin); box((x,.17,1.2),(.32,.46,.62),cloth); box((x+.04,.12,1.68),(.25,.23,.28),skin)
    box((x+.28,-.08,1.40),(.5,.13,.13),cloth,(0,-.1,.0)); box((x+.24,.22,1.38),(.55,.13,.13),cloth,(0,-.1,-.45))
fp=name in('rifle','silenced')
def rifle(b,mag=.2,m=dark):
    tube(-b,0,0,Y,.02,m); box((-b-.02,0,Y-.005),(.24,.05,.06),grey); box((-b-.26,0,Y-.01),(.30,.055,.10),m); fp or box((-b-.52,0,Y-.04),(.24,.045,.10),m); box((-b-.20,0,Y-.13),(.07,.035,mag),m); box((-b-.35,0,Y-.10),(.05,.035,.12),m); box((-b-.22,0,Y+.065),(.12,.03,.04),m)
if name in('rifle',): rifle(.24)
elif name=='silenced': tube(-.20,0,0,Y,.042,dark); rifle(.34)
elif name=='pistol': box((-.09,0,Y-.005),(.19,.03,.035),dark); box((-.15,0,Y-.075),(.04,.028,.12),grey)
elif name=='mg': rifle(.35,.10); box((-.55,.0,Y-.14),(.16,.12,.16),olive); tube(-.2,-.19,0,Y,.05,dark); box((-.28,.05,Y-.12),(.02,.02,.24),dark,(.25,0,0)); box((-.28,-.05,Y-.12),(.02,.02,.24),dark,(-.25,0,0))
elif name=='shotgun': tube(-.5,0,0,Y,.026,dark); tube(-.45,-.05,0,Y-.032,.024,dark); box((-.33,0,Y-.03),(.17,.05,.055),wood); box((-.6,0,Y-.015),(.22,.05,.085),grey); box((-.86,0,Y-.05),(.32,.045,.10),wood)
elif name=='sniper': rifle(.55); box((-.02,0,Y),(.07,.05,.03),dark); tube(-.95,-.62,0,Y+.09,.045,dark)
elif name=='launcher': tube(-.30,0,0,Y,.055,dark); box((-.42,0,Y-.01),(.18,.06,.09),grey); box((-.62,0,Y-.04),(.25,.045,.10),dark); box((-.38,0,Y-.10),(.05,.035,.12),dark)
elif name=='rpg': tube(-1.1,0,0,Y,.07,olive); box((-.45,0,Y),(.25,.09,.09),wood); box((-.35,0,Y-.1),(.04,.03,.13),dark); tube(-1.2,-1.05,0,Y,.12,olive)
else:
    tube(-4.2,0,0,Y,.17,olive); tube(-2.2,-1.7,0,Y,.24,olive); box((-5.2,0,Y),(2.4,2.1,.75),olive); box((-5.6,0,1.15),(6,2.6,.8),olive); [box((-5.6,s*1.45,.55),(6.2,.5,1.1),dark) for s in(-1,1)]
if not fp and name!='tank': soldier({'pistol':-.62,'rpg':-.62,'launcher':-.78,'shotgun':-.95,'mg':-.85,'sniper':-1.02}[name])
bpy.ops.mesh.primitive_plane_add(size=900); bpy.context.object.data.materials.append(mat((.10,.115,.055)))
rng=np.random.default_rng(4)
for i in range(130):
    a=rng.uniform(-3.14,3.14); d=rng.uniform(35,130); bpy.ops.mesh.primitive_cone_add(vertices=7,radius1=2.4,depth=9,location=(math.cos(a)*d,math.sin(a)*d,4.5)); bpy.context.object.data.materials.append(mat((.035,.06,.04)))
sun=bpy.data.lights.new('sun','SUN'); sun.energy=3.4; sun.color=(1,.95,.85); so=bpy.data.objects.new('sun',sun); so.rotation_euler=(math.radians(48),0,math.radians(20)); sc.collection.objects.link(so)
W=bpy.data.worlds.new('w'); sc.world=W; W.use_nodes=True; b=W.node_tree.nodes['Background']; b.inputs[0].default_value=(.36,.52,.72,1); b.inputs[1].default_value=.75
cam=bpy.data.cameras.new('c'); co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co; cam.clip_start=.02
pos,aim,fov={'pistol':((.35,-1.5,1.62),(.05,0,1.42),48),'mg':((.9,-1.9,1.7),(.05,0,1.42),50),'shotgun':((.9,-2.1,1.7),(.1,0,1.42),52),'sniper':((.8,-2.2,1.7),(.0,0,1.42),52),'launcher':((.7,-1.9,1.7),(.1,0,1.45),52),'rpg':((-.6,-6.6,1.9),(-1.6,0,1.35),52),'tank':((3.5,-14,2.8),(.6,0,2.2),52)}.get(name,((-.80,.075,Y+.125),(12,.35,Y-1.2),58))
co.location=pos; cam.angle=math.radians(fov); co.rotation_euler=(Vector(aim)-Vector(pos)).to_track_quat('-Z','Y').to_euler()
sc.render.engine='CYCLES'; sc.cycles.samples=8; sc.cycles.use_denoising=False; sc.cycles.max_bounces=2; sc.cycles.transparent_max_bounces=24; sc.render.resolution_x,sc.render.resolution_y=640,360; sc.render.threads_mode='FIXED'; sc.render.threads=1; sc.view_settings.view_transform='Standard'
F=sorted(glob.glob(f'{D}/{name}_*.bin'))
for f in F[part::parts]:
    A=np.fromfile(f,'<f4').reshape(-1,14); ob=None
    if len(A):
        V=A[:,:9].reshape(-1,3); V=np.c_[V[:,2],-V[:,0],V[:,1]]; c=np.repeat(lin(A[:,9:12]),3,0); g=np.repeat(A[:,12:13],3,0); al=np.repeat(A[:,13:14],3,0)
        me=bpy.data.meshes.new('f'); me.from_pydata(V.tolist(),[],np.arange(len(V)).reshape(-1,3).tolist())
        for n,x in(('c',np.c_[c*(1-g),al]),('e',np.c_[c*g,np.ones(len(c))])): k=me.color_attributes.new(n,'FLOAT_COLOR','POINT'); k.data.foreach_set('color',x.astype('f4').ravel())
        me.materials.append(fx); ob=bpy.data.objects.new('f',me); sc.collection.objects.link(ob)
    sc.render.filepath=f'{O}/{os.path.basename(f)[:-4]}.png'; bpy.ops.render.render(write_still=True)
    if ob: bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
