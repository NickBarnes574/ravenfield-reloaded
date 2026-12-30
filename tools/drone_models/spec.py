import math
# Drone geometry spec (body units before the per-type size). Emits C# Kit calls and renders previews.
# Shapes: ('box', c, s, e, col) | ('cyl', c, r, l, sides, e, col) | ('cone', c, r, l, sides, e, col); e = Unity euler deg.

def fpv():
    P = []
    B = lambda c, s, e, col: P.append(('box', c, s, e, col))
    C = lambda c, r, l, n, e, col: P.append(('cyl', c, r, l, n, e, col))
    K = lambda c, r, l, n, e, col: P.append(('cone', c, r, l, n, e, col))
    m = 0.115
    # frame: bottom plate, four separate arms (wider at the root), motor pads
    B((0, 0, 0), (0.07, 0.006, 0.15), (0, 0, 0), 'Carbon')
    for sx in (1, -1):
        for sz in (1, -1):
            yaw = math.degrees(math.atan2(sx, sz))
            mid = (sx * m * 0.52, 0, sz * m * 0.52)
            B(mid, (0.026, 0.007, 0.17), (0, yaw, 0), 'Carbon')
            B((sx * m * 0.25, 0, sz * m * 0.25), (0.036, 0.0075, 0.05), (0, yaw, 0), 'Carbon')   # arm root
            C((sx * m, 0.0, sz * m), 0.02, 0.008, 12, (0, 0, 0), 'Carbon')                      # motor pad
            # motor: stator base, bell, prop nut, wires down the arm
            C((sx * m, 0.009, sz * m), 0.0145, 0.01, 12, (0, 0, 0), 'Metal')
            C((sx * m, 0.02, sz * m), 0.016, 0.014, 14, (0, 0, 0), 'Motor')
            C((sx * m, 0.03, sz * m), 0.0045, 0.008, 6, (0, 0, 0), 'Metal')
            B((sx * m * 0.62, 0.0055, sz * m * 0.62), (0.006, 0.003, 0.11), (0, yaw, 0), 'Lens')
    for c in ((0.028, 0, 0.042), (-0.028, 0, 0.042), (0.028, 0, -0.042), (-0.028, 0, -0.042)):
        C((c[0], 0.019, c[2]), 0.0035, 0.032, 6, (0, 0, 0), 'Metal')                            # standoffs
    B((0, 0.036, -0.004), (0.064, 0.004, 0.1), (0, 0, 0), 'Carbon')                             # top plate
    B((0, 0.014, -0.004), (0.034, 0.008, 0.034), (0, 0, 0), 'Motor')                            # ESC
    B((0, 0.024, -0.004), (0.03, 0.006, 0.03), (0, 0, 0), 'Lens')                               # FC
    B((0.0, 0.028, 0.012), (0.006, 0.003, 0.004), (0, 0, 0), 'Team')                            # FC LED
    # battery: pack, label band, two straps with buckles, XT60 lead to the back
    B((0, 0.059, -0.006), (0.042, 0.04, 0.098), (0, 0, 0), 'Pack')
    B((0, 0.0795, -0.006), (0.043, 0.002, 0.06), (0, 0, 0), 'Metal')
    for z in (-0.034, 0.024):
        B((0, 0.059, z), (0.047, 0.044, 0.012), (0, 0, 0), 'Carbon')
        B((0.0, 0.082, z), (0.016, 0.004, 0.014), (0, 0, 0), 'Metal')
    C((0.012, 0.05, -0.062), 0.0035, 0.03, 6, (90, 0, 0), 'Carbon')
    B((0.012, 0.045, -0.078), (0.016, 0.008, 0.01), (0, 0, 0), 'Tan')                           # XT60 plug
    # camera cage (two side plates), camera body tilted up, lens with hood
    for x in (0.019, -0.019):
        B((x, 0.02, 0.07), (0.003, 0.032, 0.036), (0, 0, 0), 'Carbon')
    B((0, 0.02, 0.07), (0.028, 0.026, 0.026), (-25, 0, 0), 'Metal')
    C((0, 0.025, 0.085), 0.0095, 0.012, 12, (65, 0, 0), 'Carbon')
    C((0, 0.0275, 0.091), 0.0065, 0.004, 12, (65, 0, 0), 'Lens')
    # VTX antenna (angled tube + mushroom), two receiver whips in a V
    C((0, 0.068, -0.082), 0.003, 0.06, 6, (-35, 0, 0), 'Carbon')
    C((0, 0.094, -0.1), 0.011, 0.012, 10, (-35, 0, 0), 'Carbon')
    for s in (1, -1):
        C((s * 0.02, 0.05, -0.07), 0.0012, 0.06, 4, (-50, 0, s * 35), 'Lens')
    # warhead: tan body, ogive nose, fuse, olive tail boom with fins, black zip ties
    K_ = 90
    C((0, -0.042, 0.005), 0.034, 0.16, 16, (K_, 0, 0), 'Tan')
    C((0, -0.042, 0.095), 0.03, 0.02, 16, (K_, 0, 0), 'Tan')
    K((0, -0.042, 0.105), 0.03, 0.06, 16, (K_, 0, 0), 'Tan')
    C((0, -0.042, 0.168), 0.006, 0.02, 8, (K_, 0, 0), 'Metal')
    C((0, -0.042, -0.1), 0.017, 0.05, 10, (K_, 0, 0), 'Olive')
    C((0, -0.042, -0.135), 0.012, 0.02, 10, (K_, 0, 0), 'Metal')
    for i in range(4):
        a = i * 90 + 45
        o = (math.sin(math.radians(a)) * 0.024, math.cos(math.radians(a)) * 0.024)
        B((o[0], -0.042 + o[1], -0.128), (0.002, 0.026, 0.03), (0, 0, -a), 'Olive')
    for z in (-0.045, 0.045):
        C((0, -0.042, z), 0.0355, 0.006, 16, (K_, 0, 0), 'Lens')
        B((0, -0.012, z), (0.01, 0.028, 0.006), (0, 0, 0), 'Carbon')
    B((0, 0.012, -0.08), (0.016, 0.006, 0.006), (0, 0, 0), 'Team')                             # rear light
    corners = [(m, 0, m), (-m, 0, m), (m, 0, -m), (-m, 0, -m)]
    return dict(parts=P, payloads=[], rotors=dict(at=corners, height=0.036, blades=3, length=0.088, width=0.017), cam=(0, 0.024, 0.092))

def bomb():
    P = []
    B = lambda c, s, e, col: P.append(('box', c, s, e, col))
    C = lambda c, r, l, n, e, col: P.append(('cyl', c, r, l, n, e, col))
    K = lambda c, r, l, n, e, col: P.append(('cone', c, r, l, n, e, col))
    r = 0.42
    C((0, -0.012, 0), 0.13, 0.008, 12, (0, 0, 0), 'Carbon')                 # bottom plate
    C((0, 0.022, 0), 0.13, 0.008, 12, (0, 0, 0), 'Carbon')                  # top plate
    for i in range(6):
        a = math.radians(i * 60)
        C((math.sin(a) * 0.1, 0.005, math.cos(a) * 0.1), 0.006, 0.034, 6, (0, 0, 0), 'Metal')   # standoffs
    C((0, 0.005, 0), 0.07, 0.028, 12, (0, 0, 0), 'Motor')                  # power board
    C((0, 0.05, 0), 0.085, 0.045, 12, (0, 0, 0), 'Metal')                   # dome
    K((0, 0.0725, 0), 0.085, 0.03, 12, (0, 0, 0), 'Metal')
    B((0, 0.112, -0.01), (0.1, 0.05, 0.18), (0, 0, 0), 'Pack')              # battery
    B((0, 0.112, -0.01), (0.104, 0.054, 0.02), (0, 0, 0), 'Carbon')         # strap
    B((0, 0.14, -0.01), (0.03, 0.004, 0.024), (0, 0, 0), 'Metal')           # buckle
    C((0, 0.15, 0.07), 0.005, 0.07, 6, (0, 0, 0), 'Carbon')                 # GPS mast
    C((0, 0.188, 0.07), 0.034, 0.012, 12, (0, 0, 0), 'Metal')
    K((0, 0.194, 0.07), 0.034, 0.008, 12, (0, 0, 0), 'Metal')
    for s in (1, -1):
        C((s * 0.07, 0.09, -0.09), 0.004, 0.09, 6, (-15, 0, s * 20), 'Carbon')   # data link antennas
        C((s * 0.086, 0.133, -0.102), 0.006, 0.02, 6, (-15, 0, s * 20), 'Lens')
    motors = []
    for i in range(6):
        a = (30 + i * 60)
        ar = math.radians(a)
        d = (math.sin(ar), 0, math.cos(ar))
        C(tuple(x * (r / 2 + 0.05) for x in d), 0.014, r - 0.08, 8, (90, a, 0), 'Carbon')     # arm tube
        C(tuple(x * 0.15 for x in d), 0.022, 0.05, 8, (90, a, 0), 'Metal')                       # folding clamp
        B(tuple(x * 0.25 for x in d), (0.034, 0.016, 0.06), (0, a, 0), 'Lens')                   # ESC
        mp = tuple(x * r for x in d)
        B((mp[0], -0.004, mp[2]), (0.05, 0.012, 0.05), (0, a, 0), 'Carbon')                     # motor mount
        C((mp[0], 0.012, mp[2]), 0.026, 0.014, 12, (0, 0, 0), 'Metal')                           # stator
        C((mp[0], 0.032, mp[2]), 0.03, 0.026, 14, (0, 0, 0), 'Motor')                            # bell
        C((mp[0], 0.05, mp[2]), 0.007, 0.01, 6, (0, 0, 0), 'Metal')
        B((mp[0], -0.014, mp[2]), (0.014, 0.006, 0.014), (0, a, 0), 'Team' if i in (2, 3) else 'Lens')   # under-motor light (rear = team)
        motors.append(mp)
    # landing gear: two T legs each side and a skid with feet
    for x in (0.15, -0.15):
        for z in (0.11, -0.11):
            C((x * 0.86, -0.11, z), 0.009, 0.2, 6, (0, 0, -12 if x > 0 else 12), 'Carbon')
        C((x, -0.212, 0), 0.011, 0.38, 6, (90, 0, 0), 'Carbon')
        for z in (0.19, -0.19):
            C((x, -0.212, z), 0.014, 0.02, 8, (90, 0, 0), 'Lens')
        C((x * 0.86, -0.11, 0), 0.006, 0.22, 6, (90, 0, 0), 'Carbon')       # brace
    # drop rack: rail, servo, three hooks
    B((0, -0.04, 0), (0.2, 0.014, 0.05), (0, 0, 0), 'Metal')
    B((0.0, -0.028, -0.03), (0.04, 0.02, 0.02), (0, 0, 0), 'Carbon')         # servo
    for x in (-0.07, 0, 0.07):
        B((x, -0.052, 0), (0.008, 0.012, 0.012), (0, 0, 0), 'Carbon')
    # small gimbal camera at the front
    B((0, -0.025, 0.14), (0.02, 0.02, 0.02), (0, 0, 0), 'Carbon')
    B((0, -0.045, 0.145), (0.04, 0.034, 0.034), (0, 0, 0), 'Carbon')
    C((0, -0.045, 0.164), 0.011, 0.006, 12, (90, 0, 0), 'Lens')
    payloads = []
    for x in (-0.07, 0, 0.07):
        Q = []
        Q.append(('cyl', (x, -0.125, 0), 0.03, 0.1, 12, (0, 0, 0), 'Olive'))
        Q.append(('cone', (x, -0.175, 0), 0.03, 0.045, 12, (180, 0, 0), 'Olive'))
        Q.append(('cyl', (x, -0.2205, 0), 0.006, 0.012, 6, (0, 0, 0), 'Metal'))
        Q.append(('cyl', (x, -0.14, 0), 0.0305, 0.008, 12, (0, 0, 0), 'Tan'))
        Q.append(('cyl', (x, -0.065, 0), 0.018, 0.03, 10, (0, 0, 0), 'Olive'))
        for i in range(4):
            a = i * 90 + 45
            Q.append(('box', (x + math.sin(math.radians(a)) * 0.022, -0.068, math.cos(math.radians(a)) * 0.022), (0.003, 0.04, 0.022), (0, a, 0), 'Metal'))
        payloads.append(Q)
    return dict(parts=P, payloads=payloads, rotors=dict(at=motors, height=0.045, blades=2, length=0.2, width=0.032), cam=(0, -0.045, 0.17))

def recon():
    P = []
    B = lambda c, s, e, col: P.append(('box', c, s, e, col))
    C = lambda c, r, l, n, e, col: P.append(('cyl', c, r, l, n, e, col))
    K = lambda c, r, l, n, e, col: P.append(('cone', c, r, l, n, e, col))
    B((0, 0, -0.01), (0.09, 0.055, 0.17), (0, 0, 0), 'Metal')                   # body
    B((0, 0.032, -0.015), (0.075, 0.012, 0.14), (0, 0, 0), 'Metal')             # top shell
    B((0, 0.04, -0.05), (0.06, 0.006, 0.06), (0, 0, 0), 'Carbon')               # battery top
    B((0, 0.002, 0.085), (0.074, 0.044, 0.04), (-18, 0, 0), 'Metal')            # nose
    C((0, 0.042, 0.03), 0.016, 0.01, 12, (0, 0, 0), 'PropBlack')             # GPS bump
    for s in (1, -1):
        B((s * 0.0455, 0.0, -0.03), (0.002, 0.02, 0.06), (0, 0, 0), 'Carbon')    # side vents
        B((s * 0.018, 0.008, 0.106), (0.012, 0.012, 0.006), (-18, 0, 0), 'Lens')  # front sensor pair
        B((s * 0.018, 0.006, -0.096), (0.012, 0.012, 0.004), (0, 0, 0), 'Lens')   # rear sensor pair
        B((s * 0.03, -0.028, -0.02), (0.012, 0.004, 0.012), (0, 0, 0), 'Lens')    # down sensors
    B((0, -0.018, -0.097), (0.03, 0.006, 0.004), (0, 0, 0), 'Team')            # rear light
    motors = [(0.15, 0.012, 0.1), (-0.15, 0.012, 0.1), (0.135, 0.032, -0.1), (-0.135, 0.032, -0.1)]
    for mp in motors:
        sx = 1 if mp[0] > 0 else -1
        hinge = (sx * 0.045, mp[1] * 0.4, mp[2] * 0.45)
        C(hinge, 0.009, 0.03, 8, (0, 0, 0), 'Carbon')                           # hinge
        dx, dy, dz = mp[0] - hinge[0], mp[1] - hinge[1], mp[2] - hinge[2]
        L = math.sqrt(dx * dx + dy * dy + dz * dz)
        yaw = math.degrees(math.atan2(dx, dz)); pitch = -math.degrees(math.asin(dy / L))
        mid = ((mp[0] + hinge[0]) / 2, (mp[1] + hinge[1]) / 2, (mp[2] + hinge[2]) / 2)
        B(mid, (0.02, 0.014, L), (pitch, yaw, 0), 'Metal')                     # arm
        C((mp[0], mp[1] + 0.006, mp[2]), 0.016, 0.012, 12, (0, 0, 0), 'Metal')
        C((mp[0], mp[1] + 0.018, mp[2]), 0.0135, 0.016, 12, (0, 0, 0), 'Carbon')
        if mp[2] > 0:
            B((mp[0], mp[1] - 0.026, mp[2]), (0.008, 0.038, 0.008), (0, 0, 0), 'Carbon')     # front legs
            B((mp[0], mp[1] - 0.006, mp[2] + 0.014), (0.008, 0.005, 0.005), (0, 0, 0), 'Team')
        else:
            B((mp[0], mp[1] - 0.006, mp[2] - 0.014), (0.008, 0.005, 0.005), (0, 0, 0), 'Lens')
    B((0, -0.034, -0.06), (0.05, 0.012, 0.03), (0, 0, 0), 'Carbon')            # rear feet
    # 3-axis gimbal under the nose: mount, yoke, camera head, lens
    B((0, -0.032, 0.075), (0.026, 0.012, 0.02), (0, 0, 0), 'Carbon')
    C((0, -0.04, 0.075), 0.006, 0.012, 8, (0, 0, 0), 'Metal')
    B((0, -0.047, 0.075), (0.048, 0.004, 0.012), (0, 0, 0), 'Metal')
    for s in (1, -1):
        B((s * 0.022, -0.06, 0.08), (0.004, 0.026, 0.012), (0, 0, 0), 'Metal')
    B((0, -0.062, 0.085), (0.036, 0.028, 0.032), (0, 0, 0), 'Carbon')
    C((0, -0.062, 0.103), 0.0115, 0.006, 14, (90, 0, 0), 'Metal')
    C((0, -0.062, 0.106), 0.0085, 0.002, 14, (90, 0, 0), 'Lens')
    return dict(parts=P, payloads=[], rotors=dict(at=motors, height=0.028, blades=2, length=0.12, width=0.016), cam=(0, -0.062, 0.11))

ALL = dict(Fpv=fpv, Bomb=bomb, Recon=recon)
