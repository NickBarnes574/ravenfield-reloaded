# light through the slit between a sight's glass and its rim: rays through the opening near its edge that meet no surface facing them before 20 mm behind the rim
import struct,sys,numpy as np
d=open(sys.argv[1],'rb').read();o=6
def u(f):
    global o; v=struct.unpack_from('<'+f,d,o); o+=struct.calcsize('<'+f); return v
for i in range(u('H')[0]): n,=u('B'); o+=n+3
P={}
for k in range(u('H')[0]):
    n,=u('B'); name=d[o:o+n].decode(); o+=n; c,t=u('Hi'); a=np.frombuffer(d,np.uint8,c*16,o).reshape(c,16); o+=c*16
    P[name]=(a[:,:12].copy().view('<f4').astype(float)*1000,np.frombuffer(d,'<u2',t,o).reshape(-1,3).astype(int)); o+=2*t
R=[('sight_specter',0,38,-78,17.4,1,20),('sight_specter',0,38,66,21,-1,20),('moving_magnifier',-15,34,-56,16.4,1,20),('moving_magnifier',-15,34,47.6,18,-1,20),
 ('sight_combat',0,36,-74,16,1,16),('sight_combat',0,36,82,21,-1,18),('sight_scope',0,37,-118,18,1,14),('sight_scope',0,37,125,18.4,-1,14),
 ('sight_art',0,30,-162,18,1,16),('sight_art',0,30,166,20.6,-1,16),('sight_m3a',0,36,-158,20.4,1,20),('sight_m3a',0,36,170,25,-1,20),
 ('sight_mk5',0,40,-176,22.6,1,20),('sight_mk5',0,40,218,30,-1,20),('sight_atacr',0,41,-182,23.8,1,20),('sight_atacr',0,41,262,31.6,-1,20),
 ('sight_mgo',0,40,-72,14,1,14),('sight_mgo',0,40,84,22,-1,14),('sight_pas13',0,54,-136,16,1,16),('sight_pas13',0,54,115,30,-1,18)]
for name,x,y,z,r,s,n in R:
    if name not in P: continue
    v,t=P[name]; v=v-np.array([x,y,z]); A,B,C=v[t[:,0]],v[t[:,1]],v[t[:,2]]; near=(np.minimum(np.minimum(A[:,2]*s,B[:,2]*s),C[:,2]*s)<45); A,B,C=A[near],B[near],C[near]; e1=B-A; e2=C-A; N=np.cross(e1,e2); out=[]
    th=np.linspace(0,2*np.pi,361)[:-1]+.003; seg=np.pi*2/n; edge=r*np.cos(seg/2)/np.cos((th%seg)-seg/2)     # the rim is a polygon with a corner at half a step
    th2=th+seg/2; O=np.concatenate([np.stack([edge*k*np.cos(th2),edge*k*np.sin(th2),0*th],1) for k in(.90,.94,.97,.985,.995,.999)])
    for yaw,pit in((0,0),(.15,-.1),(.35,-.2),(-.6,.3)):
        D=np.array([yaw,pit,s]); leak=0
        face=(N@D)<0; a,b,c=A[face],e1[face],e2[face]; p=np.cross(D,c); det=(b*p).sum(1); iv=1/det; best=np.full(len(O),1e9)
        for i in range(len(a)):
            q=O-a[i]-D*5; uu=q@p[i]*iv[i]; w=np.cross(q,b[i]); vv=w@D*iv[i]; tt=w@c[i]*iv[i]; m=(uu>=-1e-9)&(vv>=-1e-9)&(uu+vv<=1+1e-9)&(tt>0); best[m]=np.minimum(best[m],tt[m])
        out.append(int((best>29).sum()))
    print('%-17s %-5s'%(name,'rear' if s>0 else 'front'),'rays through, of',len(O),out)
