from cab import *
for a in(('wall',226,226,208),('wall2',206,206,190),('black',26,28,29),('body',58,62,60),('body2',44,47,46),('rubber',20,20,21),('steel',120,124,126),('gun',74,78,80),('bright',178,182,184),('label',205,207,198),('white',230,230,222),('red',176,36,26),('amber',255,176,58),('green',96,214,110),('cable',34,35,36),('olive',82,88,62),('brass',186,146,70),('screen',28,52,40),('strap',96,92,70)): col(*a)
W,H,C=1.06,.60,.13
b=P()
# the sight's body: rubber lip, frame, face, sides going back
b.loft([(rr(W,H,C),.03,'black'),(rr(W,H,C),-.10,'rubber'),(rr(W+.012,H+.012,C+.012),-.125,'rubber'),(rr(W+.040,H+.040,C+.035),-.125,'rubber'),(rr(W+.055,H+.055,C+.05),-.09,'rubber'),(rr(W+.055,H+.055,C+.05),-.02,'rubber'),(rr(W+.24,H+.23,.10),-.02,'body'),(rr(W+.27,H+.26,.10),.02,'body2'),(rr(W+.27,H+.26,.10),.62,'body2')])
for x in(-1,1):
    for y in(-.62,0,.62): scr(b,x*(W+.185),y,-.02,.022)
# brow pad over the lip
for i in range(7):
    x=-.69+i*.23; b.box((x,H+.20-.035*(abs(i-3)/3)**2,-.20),(.222,.15,.20),'rubber',.05,roll=-(i-3)*1.6)
b.box((0,H+.285,-.05),(1.7,.05,.16),'steel',.015)
# left: fire control panel, black, turned to the eye
b.push((-1.56,.16,-.16),yaw=-24)
b.box((0,0,.08),(.56,1.42,.18),'black',.025); b.box((0,0,-.02),(.50,1.34,.03),'body2',.012)
for x in(-.22,.22):
    for y in(-.64,.64): scr(b,x,y,-.035,.014)
label(b,0,.60,-.035,.30)
lamp(b,-.15,.48,-.035,'amber'); lamp(b,0,.48,-.035,'green'); lamp(b,.15,.48,-.035,'red'); [label(b,x,.42,-.035,.09) for x in(-.15,0,.15)]
knob(b,-.10,.24,-.035,.072,turn=40); knob(b,.14,.24,-.035,.05,turn=-50); label(b,-.10,.37,-.035,.18); label(b,.14,.34,-.035,.11)
for i,u in enumerate((1,0,1)): toggle(b,-.15+i*.15,-.02,-.035,u)
b.box((0,-.24,-.04),(.40,.17,.02),'steel',.01); b.box((0,-.24,-.052),(.35,.125,.012),'screen',.004); [b.box((-.11+i*.075,-.24,-.06),(.04,.07,.004),'green',.001) for i in range(4)]
for i in range(3):
    for j in range(2): b.box((-.13+i*.13,-.42-j*.12,-.05),(.09,.08,.04),'body' if (i+j)%3 else 'label',.012)
b.pop()
# right: heat view panel
b.push((1.56,.20,-.16),yaw=24)
b.box((0,0,.08),(.56,1.22,.18),'body',.025); b.box((0,.0,-.02),(.50,1.14,.03),'black',.012)
for x in(-.22,.22):
    for y in(-.54,.54): scr(b,x,y,-.035,.014)
label(b,0,.50,-.035,.26); knob(b,-.11,.30,-.035,.062,turn=20); knob(b,.12,.30,-.035,.062,turn=-70); label(b,-.11,.42,-.035,.14); label(b,.12,.42,-.035,.14)
knob(b,0,.03,-.035,.095,'body',turn=-30); label(b,0,.19,-.035,.24)
for i,u in enumerate((0,1,1)): toggle(b,-.15+i*.15,-.22,-.035,u)
b.box((-.10,-.43,-.05),(.17,.11,.05),'red',.02); lamp(b,.12,-.43,-.035,'green',.030)
b.pop()
# cables out of the panels
for s in(-1,1):
    for i in range(3): x=s*(1.40+i*.13); b.tube([(x,.80+.02*i,0),(x,1.02,.02),(x-s*.10,1.18,.12),(x-s*.22,1.5,.25)],.030,'cable')
    b.tube([(s*1.45,-.50,.0),(s*1.44,-.75,-.02),(s*1.36,-.92,.05),(s*1.2,-1.3,.10)],.036,'cable')
# turret walls behind, with a seam and bolts
b.loft([(rr(1.74,1.06,.1),.60,'wall'),(rr(2.35,1.35,.1),.55,'wall'),(rr(2.9,1.75,.1),.10,'wall2'),(rr(4.4,2.4,.1),-.5,'wall2')])
for s in(-1,1):
    for i in range(6): scr(b,s*1.78,-1.1+i*.44,.56,.028,'wall2')
# roof: periscope and lamp
b.box((-1.05,1.12,.20),(.62,.14,.34),'wall2',.03); b.box((.95,1.13,.16),(.50,.12,.26),'olive',.03); b.lathe((.95,1.07,-.02),[(.10,.06,'steel'),(.10,0,'steel'),(.075,-.005,'white'),(0,-.01,'white')],'white',12)
# breech of the gun to the left, behind the panel
g=P()
g.push((-1.86,-1.04,-.10),yaw=8); g.box((0,0,.1),(.72,.95,.9),'gun',.05); g.box((0,0,-.38),(.50,.62,.10),'bright',.03); g.lathe((0,0,-.43),[(.20,0,'steel'),(.19,-.02,'steel'),(.13,-.03,'gun'),(0,-.03,'gun')],'gun',16); g.box((.40,.30,-.1),(.07,.07,.7),'bright',.015); g.pop()
# the gunner's two grips, below the sight
h=P()
h.box((0,-1.02,-.28),(.74,.14,.20),'body2',.03); h.lathe((0,-1.02,-.38),[(.10,0),(.10,-.03),(.05,-.05),(0,-.05)],'steel',12)
for s in(-1,1):
    h.push((s*.50,-.95,-.34),roll=-s*12,pitch=-10); h.box((0,0,0),(.13,.40,.15),'black',.045); h.box((0,.215,.0),(.16,.07,.18),'body',.02); h.box((-s*.03,.25,-.06),(.05,.03,.05),'red',.008); h.box((0,.06,.10),(.07,.16,.05),'steel',.015); h.pop()
write(sys.argv[1],{'body':b,'breech':g,'grips':h})
