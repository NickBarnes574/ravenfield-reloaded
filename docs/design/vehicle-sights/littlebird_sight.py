# The Little Bird copilot's camera screen: the one left of his panel (mi24-ah6 thread), nearly black, gray buttons at its sides, gray and green ones below.
from cab import *
for a in(('black',22,23,24),('rubber',28,29,30),('steel',118,120,120),('bright',150,152,152),('label',214,214,206),('body',40,42,44),('body2',30,32,33),('wall',22,24,24),('green',40,150,74),('amber',255,170,52)): col(*a)
b=P(); W,H,C=1.06,.60,.03
b.loft([(rr(W,H,C),.03,'black'),(rr(W,H,C),-.005,'rubber'),(rr(W+.012,H+.012,C),-.016,'rubber'),(rr(W+.085,H+.05,C),-.020,'body'),(rr(W+.10,H+.065,.04),.0,'body2'),(rr(3.5,2,.1),.02,'wall')])
for s in(-1,1):
    for i in range(4): b.box((s*(W+.050),.30-i*.20,-.030),(.030,.085,.022),'steel',.006)
    for y in(-1,1): b.box((s*(W+.055),y*(H+.005),-.022),(.016,.016,.008),'bright',.007)
for i in range(7): b.box((-.66+i*.22,-(H+.022),-.030),(.085,.026,.022),'green' if i in(0,3,6) else 'steel',.006)
b.box((0,0,.2),(.001,.001,.001),'black',.0001)
write('/tmp/cab/littlebird-sight.bin',{'body':b})
