"""Loads Reloaded's own models (assets/weapons/*.bin, soldiers.bin) into Blender. Unity x right,y up,z front -> Blender X right, Y front, Z up."""
import bpy,struct,math,numpy as np
from mathutils import Vector,Matrix
import os; A=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../../assets/weapons/')
lin=lambda c:np.where(np.asarray(c)<=.04045,np.asarray(c)/12.92,((np.asarray(c)+.055)/1.055)**2.4)
_f={};_mat={}
def read(name):
    if name in _f: return _f[name]
    d=open(A+name+'.bin','rb').read(); o=6
    def u(f):
        nonlocal o; v=struct.unpack_from('<'+f,d,o); o+=struct.calcsize('<'+f); return v
    pal=[];cn=[]
    for i in range(u('H')[0]): n,=u('B'); cn.append(d[o:o+n].decode()); o+=n; pal.append(tuple(d[o:o+3])); o+=3
    P={}
    for k in range(u('H')[0]):
        n,=u('B'); nm=d[o:o+n].decode(); o+=n; c,t=u('Hi'); a=np.frombuffer(d,np.uint8,c*16,o).reshape(c,16); o+=c*16
        P[nm]=(a[:,:12].copy().view('<f4').astype(float),a[:,15].astype(int),np.frombuffer(d,'<u2',t,o).reshape(-1,3).astype(int)); o+=2*t
    _f[name]=(P,np.array(pal,float)/255,cn); return _f[name]
def vmat(key='v',rough=.62,spec=.28):
    if key in _mat: return _mat[key]
    m=bpy.data.materials.new(key); m.use_nodes=True; nt=m.node_tree; b=nt.nodes['Principled BSDF']; a=nt.nodes.new('ShaderNodeVertexColor'); a.layer_name='Col'; nt.links.new(a.outputs[0],b.inputs['Base Color'])
    b.inputs['Roughness'].default_value=rough; b.inputs['Specular IOR Level'].default_value=spec; _mat[key]=m; return m
def mesh(V,F,C,name,M=None,mat=None):
    """V unity coordinates, F triangles (unity winding), C linear rgb per triangle"""
    V=np.asarray(V)[:,[0,2,1]]; me=bpy.data.meshes.new(name); me.from_pydata(V.tolist(),[],np.asarray(F).tolist()); 
    ca=me.color_attributes.new('Col','FLOAT_COLOR','CORNER'); ca.data.foreach_set('color',np.repeat(np.c_[C,np.ones(len(C))],3,0).astype(np.float32).ravel())
    o=bpy.data.objects.new(name,me); me.materials.append(mat or vmat()); bpy.context.collection.objects.link(o)
    if M is not None: o.matrix_world=M
    return o
def piece(file,name,at=(0,0,0),turn=0,pal=None,M=None,opt=True,sp=0,rot=None):
    P,pl,_=read(file)
    if name not in P:
        if opt: return None
        raise KeyError(name)
    V,c,T=P[name]; pl=pl if pal is None else pal; col=pl[np.minimum(c//2,len(pl)-1)]; col=np.where((c%2==1)[:,None],np.minimum(1,col*1.22+.03),col)
    if turn: t=math.radians(turn); V=np.c_[V[:,0]*math.cos(t)-V[:,1]*math.sin(t),V[:,0]*math.sin(t)+V[:,1]*math.cos(t),V[:,2]]
    if rot is not None: V=V@np.asarray(rot).T
    return mesh(V+np.array(at),T,lin(col[T[:,0]]),name,M)
def reset(w,h,s=24,film=True):
    bpy.ops.wm.read_factory_settings(use_empty=True); _mat.clear(); sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=s; sc.cycles.use_denoising=True; sc.cycles.max_bounces=4; sc.render.resolution_x,sc.render.resolution_y=w,h; sc.view_settings.view_transform='Standard'; sc.render.film_transparent=film; return sc
def sun(d,col,e,ang=6):
    l=bpy.data.lights.new('s','SUN'); l.energy=e; l.color=col; l.angle=math.radians(ang); o=bpy.data.objects.new('s',l); o.rotation_euler=Vector(d).to_track_quat('-Z','Y').to_euler(); bpy.context.collection.objects.link(o)
def world(c,s):
    W=bpy.data.worlds.new('w'); bpy.context.scene.world=W; W.use_nodes=True; b=W.node_tree.nodes['Background']; b.inputs[0].default_value=(*lin(c),1); b.inputs[1].default_value=s
def cam(at,to,ortho=None,fov=30):
    c=bpy.data.cameras.new('c'); c.clip_start=.01; c.clip_end=9000
    if ortho: c.type='ORTHO'; c.ortho_scale=ortho
    else: c.angle=math.radians(fov)
    o=bpy.data.objects.new('c',c); o.location=at; o.rotation_euler=(Vector(to)-Vector(at)).to_track_quat('-Z','Y').to_euler(); bpy.context.collection.objects.link(o); bpy.context.scene.camera=o; return o
def shoot(p): bpy.context.scene.render.filepath=p; bpy.ops.render.render(write_still=True)
def box():
    P=np.concatenate([np.array([o.matrix_world@v.co for v in o.data.vertices]) for o in bpy.data.objects if o.type=='MESH' and len(o.data.vertices)]); return P
