import bpy,sys,math,numpy as np
from mathutils import Matrix
A=np.loadtxt('/tmp/gun/m.txt'); bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
lin=lambda c:np.where(c<=.04045,c/12.92,((c+.055)/1.055)**2.4)
def mat(col=None):
    m=bpy.data.materials.new('m'); m.use_nodes=True; t=m.node_tree; b=next(x for x in t.nodes if x.type=='BSDF_PRINCIPLED'); b.inputs['Roughness'].default_value=1; b.inputs['Specular IOR Level'].default_value=0
    if col: b.inputs['Base Color'].default_value=(*col,1)
    else:
        a=t.nodes.new('ShaderNodeVertexColor'); a.layer_name='c'; t.links.new(a.outputs[0],b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value=1.2; b.inputs['Base Color'].default_value=(0,0,0,1)
    return m
fx=mat(); dark=mat((.03,.03,.032))
def put(id,at,rot=0,s=(1,1,1)):
    F=A[A[:,0]==id]; V=F[:,1:10].reshape(-1,3)*s; V=np.c_[V[:,2],V[:,0],V[:,1]]   # barrel -> +x
    R=np.array(Matrix.Rotation(rot,3,'X')); V=V@R.T+np.array(at); c=np.repeat(lin(F[:,10:13]),3,0)
    me=bpy.data.meshes.new('f'); me.from_pydata(V.tolist(),[],np.arange(len(V)).reshape(-1,3).tolist()); k=me.color_attributes.new('c','FLOAT_COLOR','POINT'); k.data.foreach_set('color',np.c_[c,np.ones(len(c))].ravel()); me.materials.append(fx); sc.collection.objects.link(bpy.data.objects.new('f',me))
def box(c,s):
    bpy.ops.mesh.primitive_cube_add(size=1,location=c); o=bpy.context.object; o.scale=s; o.data.materials.append(dark)
def barrel(x,y,z,l,d): bpy.ops.mesh.primitive_cylinder_add(vertices=8,radius=d/2,depth=l,location=(x-l/2,y,z),rotation=(0,math.pi/2,0)); bpy.context.object.data.materials.append(dark)
which=sys.argv[1]
if which=='guns':
    for i,k in enumerate(range(6)):   # rows: kinds, columns: variants
        for v in range(4):
            big=1 if k<5 else .5; x=v*1.05-1.9+.1; z=1.5-i*.6
            barrel(x,0,z,.25,.025 if k<5 else .04); box((x-.3,0,z-.01),(.2,.04,.07)); put(k*4+v,(x,0,z),0,(big,)*3)
    span=4.4
elif which=='cannon':
    for v in range(2): barrel(-3+v*7.5,0,0,2.6,.22); put(24+v,(-3+v*7.5,0,0))
    span=15
else:
    for i,id in enumerate((100,101,102)):
        for j in range(3): put(id,(-3+j*3.4+i*.6,0,.8-i*.8),0,(.09,.09,2.4))
    span=11
cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; cam.ortho_scale=span; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co; co.location=(0 if which!='guns' else .05,-20,0); co.rotation_euler=(math.pi/2,0,0)
s=bpy.data.lights.new('s','SUN'); s.energy=3; so=bpy.data.objects.new('s',s); so.rotation_euler=(.8,0,-1); sc.collection.objects.link(so)
W=bpy.data.worlds.new('w'); sc.world=W; W.use_nodes=True; W.node_tree.nodes['Background'].inputs[0].default_value=(.10,.12,.10,1)
sc.render.engine='CYCLES'; sc.cycles.samples=16; sc.cycles.use_denoising=False; sc.cycles.max_bounces=2; sc.view_settings.view_transform='Standard'
sc.render.resolution_x,sc.render.resolution_y=(1400,1200) if which=='guns' else (1400,560); sc.render.filepath='/tmp/gun/o/'+which+'.png'; bpy.ops.render.render(write_still=True)
