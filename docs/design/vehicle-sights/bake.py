# BakeRig.cs.txt without Unity: python3 bake.py <id> ... renders /tmp/cab/<id>-sight.bin to /tmp/bake/<id>.png (needs bpy), then finish.py /tmp/bake <assets/art> <id>. Round sights only.
import bpy,struct,math,sys,os
UM,K,S=.2124,1.64,497; HW,HH=2.6,1.18; os.makedirs('/tmp/bake',exist_ok=True)
def lin(c): return tuple((q/12.92 if q<=.04045 else ((q+.055)/1.055)**2.4) for q in c)
def read(path):
    d=open(path,'rb').read(); _,n=struct.unpack_from('<HH',d,4); o=8; C=[]; P=[]
    for i in range(n): l=d[o]; C.append((d[o+1:o+1+l].decode(),tuple(d[o+1+l:o+4+l]))); o+=l+4
    k,=struct.unpack_from('<H',d,o); o+=2
    for i in range(k):
        o+=1+d[o]; nv,nt=struct.unpack_from('<Hi',d,o); o+=6; V=[struct.unpack_from('<3f3bB',d,o+16*j) for j in range(nv)]; o+=16*nv; P.append((V,struct.unpack_from('<%dH'%nt,d,o))); o+=2*nt
    return C,P
for id in sys.argv[1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene; C,P=read(f'/tmp/cab/{id}-sight.bin'); M=[]
    for n,c in C:
        for e in(0,1):
            q=[x/255 for x in c]; q=[x*.62 for x in q] if e==0 else [(x+(1-x)*.22)*.72 for x in q]; m=bpy.data.materials.new(n); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*lin(q),1); b.inputs['Roughness'].default_value=.7
            if n in('amber','green','white'): b.inputs['Emission Color'].default_value=(*lin([x/255*.75 for x in c]),1); b.inputs['Emission Strength'].default_value=1
            t=m.node_tree; x=t.nodes.new('ShaderNodeMixShader'); t.links.new(t.nodes.new('ShaderNodeNewGeometry').outputs['Backfacing'],x.inputs[0]); t.links.new(b.outputs[0],x.inputs[1]); t.links.new(t.nodes.new('ShaderNodeBsdfTransparent').outputs[0],x.inputs[2]); t.links.new(x.outputs[0],t.nodes['Material Output'].inputs[0])      # a face seen from behind is not there, as in the game
            M.append(m)
    for V,T in P:
        me=bpy.data.meshes.new('x'); me.from_pydata([(v[0],v[2],v[1]) for v in V],[],[T[i:i+3][::-1] for i in range(0,len(T),3)]); [me.materials.append(m) for m in M]
        for p in me.polygons: p.material_index=V[p.vertices[0]][6]
        sc.collection.objects.link(bpy.data.objects.new('x',me))
    for at,c,w in(((.05,-.42,.42),(1,.9,.74),14),((0,-.10,0),(.8,.9,1),.5)):
        l=bpy.data.lights.new('l','POINT'); l.energy=w; l.color=c; l.shadow_soft_size=.02; o=bpy.data.objects.new('l',l); o.location=at; sc.collection.objects.link(o)
    w=bpy.data.worlds.new('w'); w.use_nodes=True; w.node_tree.nodes['Background'].inputs[0].default_value=(.10,.11,.12,1); sc.world=w
    cam=bpy.data.cameras.new('c'); cam.sensor_fit='VERTICAL'; cam.angle_y=2*math.atan(math.tan(math.radians(30))*.92*HH); cam.clip_start=.01; o=bpy.data.objects.new('c',cam); o.location=(0,-1.883*UM/K,0); o.rotation_euler=(math.pi/2,0,0); sc.collection.objects.link(o); sc.camera=o
    r=sc.render; r.engine='CYCLES'; sc.cycles.samples=10; sc.cycles.use_denoising=True; r.film_transparent=True; r.resolution_x=round(HW*2*S); r.resolution_y=round(HH*2*S); sc.view_settings.view_transform='Standard'; r.image_settings.color_mode='RGBA'; r.filepath=f'/tmp/bake/{id}.png'; bpy.ops.render.render(write_still=True)
