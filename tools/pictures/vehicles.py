import sys; from rf import *
import os; HERE=os.path.dirname(os.path.abspath(__file__)); OUT=os.environ.get('PICTURES','/tmp/pictures')
import os, rf; _mat=rf._mat
def load():
    G={}
    for l in open(OUT+'/vehicles.tsv'):
        f=l.rstrip('\n').split('\t')
        if f[0]=='#': cur=G[f[1]]=dict(name=f[2],ps=[],wide=float(f[3]),long=float(f[4]))
        else: cur['ps'].append(f)
    return G
R=lambda a,d:np.array({'y':[[math.cos(a),0,math.sin(a)],[0,1,0],[-math.sin(a),0,math.cos(a)]],'x':[[1,0,0],[0,math.cos(a),-math.sin(a)],[0,math.sin(a),math.cos(a)]]}[d])
def glassmat(dark=(.10,.13,.15),a=.45):
    if 'glass' in _mat: return _mat['glass']
    m=bpy.data.materials.new('glass'); m.use_nodes=True; nt=m.node_tree; b=nt.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*lin(dark),1); b.inputs['Roughness'].default_value=.12; b.inputs['Alpha'].default_value=a; b.inputs['Specular IOR Level'].default_value=.6; _mat['glass']=m; return m
def put(g,at=(0,0,0),yaw=0,spin=25,skip=(),turret=0):
    """at, yaw: Blender space (Z up), yaw 0 = nose to +Y"""
    W=Matrix.Translation(at)@Matrix.Rotation(math.radians(yaw),4,'Z'); out=[]
    for id_,f,n,x,y,z,r,pane in g['ps']:
        if n in skip: continue
        P,pl,_=read(f)
        if n not in P: continue
        rot=None
        if r=='spin': rot=R(math.radians(spin),'y')
        elif r.startswith('yaw:'): rot=R(math.radians(float(r[4:])),'y')
        elif r.startswith('tip:'): rot=R(-math.radians(float(r[4:])),'x')
        elif r.startswith('tail:'):
            d=np.array(list(map(float,r[5:].split(',')))); d/=np.linalg.norm(d); s=np.cross((0,1,0),d); s/=np.linalg.norm(s); u=np.cross(d,s); L=np.stack([s,u,d],1); rot=L@R(-math.pi/2,'y')@R(math.radians(20),'x')
        o=piece(f,n,(float(x),float(y),float(z)),0,None,W,True,0,rot)
        if o and pane: o.data.materials[0]=glassmat()
        if o: out.append(o)
    return out
if __name__=='__main__':
    os.makedirs(OUT+'/vehicles',exist_ok=True); G=load(); k,n=int(sys.argv[1]),int(sys.argv[2]); only=sys.argv[3:]
    for i,(id_,g) in enumerate(G.items()):
        if (only and id_ not in only) or (not only and i%n!=k): continue
        sc=reset(768,512,40); sc.render.threads_mode='FIXED'; sc.render.threads=1 if not only else 4; sc.cycles.transparent_max_bounces=12
        heli=any(p[2]=='rotorhead' for p in g['ps'])
        # three quarters from the front, nose to the lower right, as the maps' vehicles are seen from a little above
        az,el=math.radians(38 if not heli else 42),math.radians(13 if not heli else 9); d=Vector((math.sin(az)*math.cos(el),math.cos(az)*math.cos(el),math.sin(el)))
        d.x*=1; world((.34,.36,.38),1.6); q=Vector((-d.y,d.x,0)).normalized()  # screen right is -q.. lights below are placed relative to the camera
        r=Vector((0,0,1)).cross(d).normalized()
        sun(tuple(-(d*.55-r*.8+Vector((0,0,1.0)))),(1,.95,.88),4.3,5); sun(tuple(-(d*.5+r*1.0+Vector((0,0,.25)))),(.70,.82,1),1.5,20); sun(tuple(-(d*-1+r*.6+Vector((0,0,.5)))),(.8,.88,1),2.6,15)
        sp=25
        if heli:   # the blades as narrow on the screen as they get, so the machine itself is larger
            b=next(p for p in g['ps'] if p[2]=='blades'); V=read(b[1])[0]['blades'][0]; V=V-V.mean(0)*[1,0,1]; best=lambda a:np.ptp((V@R(math.radians(a),'y').T)@np.array([r.x,r.z,r.y])); sp=min(range(0,180,5),key=best)+(-40 if id_ in('huey','cobra') else 0)
        put(g,spin=sp); P=box(); P=P[P[:,2]<=(P[:,2].max() if heli or id_ in ('bl680','socr') else max([np.percentile(P[:,2],99.3)]+[read(q[1])[0][q[2]][0][:,1].max()+float(q[4]) for q in g['ps'] if q[2]=='radar'])+.05)]; u=np.array(d.cross(r)); R_=np.array(r); pts=P
        # perspective camera far enough away for a calm shape, then fitted to the frame
        m=(P.min(0)+P.max(0))/2; fov=22; far=np.ptp(P@R_)*3.0+4; c=cam(tuple(m+np.array(d)*far),tuple(m),fov=fov); bpy.context.view_layer.update()
        from bpy_extras.object_utils import world_to_camera_view as w2c
        S=P[::max(1,len(P)//6000)]; 
        for _ in range(4):
            X=np.array([w2c(sc,c,Vector(p))[:] for p in S]); lo,hi=X[:,:2].min(0),X[:,:2].max(0); size=max((hi-lo)[0]/.93,(hi-lo)[1]/.90); cx,cy=(lo+hi)/2
            c.data.shift_x+=(cx-.5); c.data.shift_y+=(cy-.5)*512/768; c.data.angle=2*math.atan(math.tan(c.data.angle/2)*size); c.data.shift_x/=size; c.data.shift_y/=size; bpy.context.view_layer.update()
        shoot(OUT+'/vehicles/%s.png'%id_); print(id_,g['name'])
