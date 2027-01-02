import sys; from rf import *
import os; HERE=os.path.dirname(os.path.abspath(__file__)); OUT=os.environ.get('PICTURES','/tmp/pictures')
for id_ in sys.argv[1:]:
    sc=reset(768,384,48)
    for n in ('','_lever','_pin'): piece('grenades',id_+n)
    a=math.radians(-20); d=Vector((math.cos(a),math.sin(a),.12)).normalized(); r=Vector((0,0,1)).cross(d).normalized()
    world((.34,.36,.38),1.5); sun(tuple(-(d*.55-r*.8+Vector((0,0,1)))),(1,.95,.88),4.2,5); sun(tuple(-(d*.5+r+Vector((0,0,.25)))),(.7,.82,1),1.5,20); sun(tuple(-(d*-1+r*.6+Vector((0,0,.5)))),(.8,.88,1),2.6,15)
    P=box(); m=(P.min(0)+P.max(0))/2; h=np.ptp(P[:,2]); cam(tuple(m+np.array(d)*2),tuple(m),ortho=h*2*1.08); shoot(OUT+'/%s.png'%id_)
