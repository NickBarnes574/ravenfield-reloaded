"""Reads Mountain Base's map.bin (MBT8) into arrays, in the game's own axes (x east, y up, z north)."""
import sys,gzip,struct,numpy as np
def read(file):
    b=open(file,'rb').read(); b=gzip.decompress(b) if b[:2]==b'\x1f\x8b' else b; p=[4]; assert b[:4]==b'MBT8'
    def I(): v=struct.unpack_from('<i',b,p[0])[0]; p[0]+=4; return v
    def F(n=1): v=struct.unpack_from('<%df'%n,b,p[0]); p[0]+=4*n; return v if n>1 else v[0]
    def B(): v=b[p[0]]; p[0]+=1; return v
    def A(t,n): a=np.frombuffer(b,t,n,p[0]); p[0]+=a.nbytes; return a
    def S(): n=B(); s=b[p[0]:p[0]+n].decode(); p[0]+=n; return s
    def loose(): t=I(); return A('<f4',t*9).reshape(-1,3,3),A('u1',t)
    m=dict(water=F()); m['pal']=A('u1',I()*3).reshape(-1,3)/255.; m['glow']=A('u1',I())
    parts=[]
    for _ in range(I()):
        k=I(); t=I(); lit=B(); o=np.array(F(3)); size=F(); m1=I(); f=A('<i2',m1*3).reshape(3,m1); ix=A('<u2',t*3).astype(int)
        new=ix==0; top=np.cumsum(new)-new-1; e=top+1-ix; V=(f[:,e].T*size+o).reshape(-1,3,3).astype('f4'); C=A('u1',t); L=A('i1',t*6).reshape(-1,3,2) if lit else None; parts.append((k,V,C,L))
    m['parts']=parts; n=I(); m['trees']=A('<f4',n*4).reshape(-1,4); m['tkind']=A('u1',n); m['tpal']=A('u1',B()*3).reshape(-1,3)/255.; m['tshapes']=[(B(),[loose() for _ in range(3)]) for _ in range(B())]
    def places(rad): 
        o=[]
        for _ in range(I()): nm=S() ; P=F(3); o.append((nm,P,F() if rad else 0))
        return o
    q=p[0]
    m['sites']=places(True); m['views']=places(False); m['landing']=places(False)
    m['tunnel']=[F(3) for _ in range(I())]; m['lamps']=[]
    for _ in range(I()): P=F(3); cool=B(); pw,re=F(2); B(); m['lamps'].append((P,cool,pw,re,B()))
    m['marks']=[(S(),S(),F(3),F()) for _ in range(I())]; m['props']={}
    for _ in range(I()): nm=S(); m['props'][nm]=loose()
    F(3); m['shapes']=[]
    for _ in range(I()): nm=S(); far=B(); m['shapes'].append((nm,far,*loose()))
    n=I(); u=[A('<u2',n) for _ in range(3)]; m['plant']=np.stack([u[0]*.04-1300,u[2]*.01,u[1]*.04-1300],1); m['pshape'],m['pturn'],m['psize'],m['peast'],m['pnorth']=[A('u1',n) for _ in range(5)]
    for _ in range(I()): B(); A('<f4',I()*2)
    H=[]
    for _ in range(I()):
        x,y,z,yaw=F(4); n=I(); p[0]+=33*n; j=I(); p[0]+=8*j; r=I(); R=np.frombuffer(b,np.dtype([('c','<u2'),('l','u1'),('n','<i4')]),r,p[0]); p[0]+=7*r; t=I(); V=A('<f4',t*9).reshape(-1,3,3); C=A('u1',t); L=A('i1',t*6).reshape(-1,3,2); H.append(((x,y,z),yaw,np.repeat(R['l'],R['n']),V,C,L))
    m['houses']=H; assert p[0]==len(b),(p[0],len(b)); return m
if __name__=='__main__':
    m=read(sys.argv[1]); from collections import defaultdict; d=defaultdict(int)
    for k,V,C,L in m['parts']: d[k]+=len(C)
    print(dict(d),'trees',len(m['trees']),'plants',len(m['plant']),'houses',len(m['houses'])); print(m['sites'],m['views'],m['landing']); print(len(m['lamps']),set((a,b) for a,b,_,_ in m['marks'])); g=np.concatenate([V for k,V,C,L in m['parts'] if k==2]); print('far',g.min((0,1)),g.max((0,1))); print(m['houses'][0][:2],m['houses'][0][3].min((0,1)),m['water'],m['glow'])
