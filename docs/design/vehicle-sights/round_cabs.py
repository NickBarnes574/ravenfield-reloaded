# The round sights: small things around the eyepiece, every vehicle its own. Seen dark and only at the sides.
import sys
from cab import *
R=.632
SETS={ # paint, paint 2, wall
 't72':((96,110,98),(66,78,70),(120,168,156)), 'bmp2':((120,126,116),(80,86,80),(150,160,140)), 'btr80':((110,106,88),(76,74,62),(164,156,128)), 'mtlb':((92,104,80),(62,72,56),(132,146,112)), 'bradley':((136,140,142),(92,96,98),(168,172,170)),
 'shilka':((104,116,96),(70,80,64),(142,156,128)), 'cobra':((70,74,76),(48,51,53),(104,110,112)), 'mi24':((92,120,122),(62,84,86),(112,160,162))}
def make(n,path):
    PAL.clear(); body,body2,wall=SETS[n]
    for a in(('black',30,31,30),('rubber',27,25,23),('steel',118,118,112),('bright',168,170,166),('label',214,208,184),('white',226,220,198),('red',168,34,24),('amber',255,170,52),('green',104,206,104),('cable',58,50,42),('leather',78,52,34),('dial',24,26,26),('body',*body),('body2',*body2),('wall',*wall)): col(*a)
    b=P(); N=72
    b.loft([(circ(R,N),.03,'black'),(circ(R,N),-.08,'rubber'),(circ(R+.012,N),-.11,'rubber'),(circ(R+.045,N),-.11,'rubber'),(circ(R+.058,N),-.08,'rubber'),(circ(R+.058,N),.0,'black'),(circ(R+.085,N),.0,'steel'),(circ(R+.095,N),.03,'steel')])
    plate=[(R+.11)]; b.loft([(circ(R+.09,N),.03,'body'),(circ(R+.17,N),.03,'body'),(circ(R+.19,N),.06,'body2'),(circ(R+.19,N),.60,'body2')])
    for i in range(8): a=(i+.5)*math.pi/4; scr(b,(R+.13)*math.cos(a),(R+.13)*math.sin(a),.03,.014)
    b.loft([(circ(R+.16,N),.34,'wall'),(circ(3.2,N),.30,'wall')])
    L,Q=-1.0,1.0
    def clock(x,y,r):
        b.lathe((x,y,0),[(r*1.25,.2,'body2'),(r*1.25,-.02,'body2'),(r*1.1,-.04,'steel'),(r,-.04,'steel'),(r*.97,-.025,'dial'),(0,-.025,'dial')],'dial',20)
        for i in range(12): a=i*math.pi/6; b.push((x+r*.84*math.cos(a),y+r*.84*math.sin(a),-.03),roll=math.degrees(a)); b.box((0,0,0),(r*.18,.006,.004),'white',.001); b.pop()
        b.push((x,y,-.035),roll=-50); b.box((0,r*.35,0),(.014,r*.75,.005),'amber',.002); b.pop()
    def eyepiece(x,y,r): b.box((x,y,.18),(r*3.2,r*3.2,.3),'body',.03); b.lathe((x,y,.03),[(r*1.2,0,'steel'),(r*1.2,-.04,'steel'),(r,-.04,'rubber'),(r*1.1,-.12,'rubber'),(r*.8,-.12,'rubber'),(r*.75,-.04,'black'),(0,-.04,'dial')],'rubber',16)
    def box(x,y,w,h,lamps,sw,c='body'):
        b.box((x,y,.10),(w,h,.18),c,.025); [scr(b,x+i*(w/2-.03),y+j*(h/2-.03),.01,.010) for i in(-1,1) for j in(-1,1)]
        for i,q in enumerate(lamps): lamp(b,x-.07+i*.07,y-h*.22,.01,q,.017)
        for i in range(sw): toggle(b,x-.07+i*.07,y+h*.14,.01,i%2==0,'bright')
        label(b,x,y+h*.36,.01,w*.5)
    def pipe(pts,r,c): b.tube(pts,r,c)
    if n=='t72':
        eyepiece(L,.36,.11); clock(L-.02,-.18,.15); box(Q+.02,.30,.30,.36,('green','amber'),3); box(Q+.02,-.20,.30,.38,(),0); knob(b,Q-.02,-.14,.01,.05); b.box((Q+.06,-.31,0),(.09,.06,.03),'red',.01); pipe([(-1.5,.66,.1),(-.8,.72,.1),(-.3,.90,.16)],.022,'steel'); [pipe([(.86+i*.05,.55,.08),(.84+i*.05,.64,.05),(.72+i*.05,.90,.1)],.014,'cable') for i in range(4)]
    elif n=='bmp2':
        box(L-.02,.26,.28,.44,('green','green','red'),0); eyepiece(L,-.24,.09); knob(b,Q,.34,.06,.06,turn=70); clock(Q+.02,-.02,.12); box(Q,-.36,.28,.22,(),3); pipe([(1.3,.62,.1),(.8,.68,.08),(.2,.95,.12)],.030,'steel'); [pipe([(-.86-i*.05,-.5,.08),(-.80-i*.05,-.62,.05),(-.66,-.9,.1)],.016,'cable') for i in range(3)]
    elif n=='btr80':
        clock(L,.24,.13); b.box((L,-.22,.10),(.26,.34,.16),'body2',.03); knob(b,L,-.18,.02,.06,turn=-40); b.box((Q,.10,.12),(.20,.90,.2),'body',.03); [scr(b,Q,y,.02,.02) for y in(-.25,-.05,.15,.35)]; pipe([(-1.4,.62,.12),(-.7,.74,.12),(0,.92,.14),(.9,.78,.12)],.026,'cable')
    elif n=='mtlb':
        box(L,-.10,.26,.5,('red',),2,'body2'); knob(b,L,.34,.08,.055,turn=10); eyepiece(Q,.22,.10); b.box((Q,-.26,.10),(.28,.24,.16),'body',.02); label(b,Q,-.2,.02,.18,3); pipe([(1.4,-.55,.1),(.8,-.68,.08),(.3,-.95,.1)],.028,'steel')
    elif n=='shilka':    # the radar man's round screen at the left, his switches under it; the gunner's box and a wheel at the right
        b.lathe((L-.06,.20,.02),[(.27,.2,'body2'),(.27,0,'body2'),(.24,-.03,'steel'),(.21,-.03,'rubber'),(.20,.0,'black'),(0,.01,'dial')],'dial',28); [b.lathe((L-.06,.20,-.002),[(r+.004,0,'green'),(r+.004,-.003,'green'),(r-.004,-.003,'green'),(r-.004,0,'green')],'green',28) for r in(.07,.14)]
        b.push((L-.06,.20,-.004),roll=-38); b.box((0,.09,0),(.008,.18,.003),'green',.001); b.pop(); [b.box((L-.06+x,.20+y,-.004),(.020,.012,.003),'amber',.001) for x,y in((.06,.10),(-.09,-.03))]
        box(L-.05,-.30,.34,.30,('green','amber','red'),3,'body2'); box(Q+.03,.30,.30,.30,('green',),2); label(b,Q+.03,.24,.01,.16,2); knob(b,Q,-.14,.05,.085,turn=35); eyepiece(Q+.04,-.40,.07); pipe([(-1.4,.66,.12),(-.8,.76,.1),(-.2,.95,.14)],.026,'steel'); [pipe([(.86+i*.05,.52,.08),(.82+i*.05,.64,.05),(.70+i*.05,.92,.1)],.013,'cable') for i in range(3)]
    elif n=='cobra':     # two eyecups side by side and the grip's top: the second eye's cup at the left
        b.lathe((-1.12,0,.02),[(.40,.2,'body2'),(.40,0,'body2'),(.37,-.03,'rubber'),(.37,-.10,'rubber'),(.29,-.10,'rubber'),(.27,0,'black'),(0,.02,'dial')],'rubber',32); box(Q+.02,.28,.28,.34,('green','amber'),2); knob(b,Q-.04,-.12,.02,.05,turn=20); b.box((Q+.02,-.40,.06),(.20,.30,.18),'black',.06); b.box((Q+.02,-.30,-.05),(.06,.05,.04),'red',.01)
    elif n=='mi24':
        knob(b,L-.02,.30,.04,.065,turn=-25); clock(L-.02,-.14,.12); box(Q+.02,.20,.28,.52,('red','green'),3,'body2'); b.box((Q+.02,-.30,.10),(.30,.22,.16),'body',.03); label(b,Q+.02,-.25,.02,.2,2); pipe([(-1.4,.56,.12),(-.8,.70,.1),(-.2,.94,.14)],.024,'steel'); [pipe([(.84+i*.05,.56,.08),(.80+i*.05,.66,.05),(.66+i*.05,.92,.1)],.013,'cable') for i in range(3)]
    else:
        box(L-.02,.20,.30,.56,('green','amber'),3); knob(b,L-.02,.24,.01,.045,turn=15); box(L-.02,-.32,.30,.30,(),2); box(Q+.02,.28,.32,.40,('green','green','amber'),2); knob(b,Q-.05,-.14,.06,.055,turn=-60); knob(b,Q+.10,-.14,.06,.04,turn=30); label(b,Q+.02,-.27,.06,.24,2); [pipe([(.90+i*.06,-.40,.10),(.88+i*.05,-.58,.06),(.70+i*.05,-.92,.1)],.018,'black') for i in range(3)]
    write(path,{'body':b})
import os; os.makedirs('/tmp/cab',exist_ok=True)
for n in SETS: make(n,f'/tmp/cab/{n}-sight.bin')
