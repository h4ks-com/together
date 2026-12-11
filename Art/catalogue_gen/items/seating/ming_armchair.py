import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
from mathutils import Vector
tk = K.start('ming_armchair')
M = tk.mat
c = tk.col('item')

# A Ming horseshoe-back armchair (quanyi) in huanghuali: one continuous rail sweeps round the back and down into
# the arms, ending in out-turned hand-holds; an S-curved back splat with a carved ruyi panel; round legs that run
# up through the seat to become the posts; a woven cane seat in a mitred frame; cusped aprons; stepped stretchers
# with a wide footrest at the front.
wood = M('wood_huanghuali', '#B07A45', rough=0.38, paint=0.06, scale=4)
wood_dk = M('wood_huanghuali_dark', '#8E5C31', rough=0.38, paint=0.06, scale=5)
cane = M('wood_cane_mat', '#D7B97C', rough=0.6, paint=0.04, scale=12)
cane_bg = M('wood_cane_shadow', '#6B4F2E', rough=0.9, paint=0.03, scale=8)

SW, SD, SH = 0.31, 0.24, 0.5          # half width, half depth of the seat; seat height
LR = 0.016                            # leg radius
parts = []

# four legs, splayed a touch; the back two run up as posts to the horseshoe rail, the front two up to the arms
TOP = 0.98
for sx in (-1, 1):
    parts.append(tk.tube_path('front_post', [(sx * (SW + 0.01), -SD - 0.01, 0.0), (sx * SW, -SD, SH), (sx * (SW - 0.005), -SD + 0.005, 0.68)], [LR + 0.002, LR, LR - 0.002], wood, c, segs=14))
    parts.append(tk.tube_path('back_post', [(sx * (SW + 0.01), SD + 0.01, 0.0), (sx * SW, SD, SH), (sx * (SW - 0.03), SD + 0.03, 0.74), (sx * (SW - 0.06), SD + 0.05, 0.8)], [LR + 0.002, LR, LR - 0.002, LR - 0.002], wood, c, segs=14))
    # a goose-neck support under each arm, between the posts
    parts.append(tk.tube_path('goose_neck', [(sx * SW, -0.02, SH + 0.02), (sx * (SW + 0.012), -0.04, 0.6), (sx * (SW + 0.002), -0.06, 0.69)], [0.009, 0.008, 0.008], wood, c, segs=10))

# the horseshoe rail: one sweep from the right hand-hold, round behind, to the left
rail = []
for i in range(41):
    t = i / 40
    a = math.pi * t        # 0..pi across the back
    x = math.cos(a) * (SW + 0.015)
    y = 0.05 + math.sin(a) * (SD + 0.02)
    z = 0.69 + 0.2 * math.sin(a) ** 2.2
    rail.append((x, y, z))
# carry each end forward along the arms to the hand-holds, which turn out
for sx, idx in ((1, 0), (-1, -1)):
    end = rail[idx]
    fwd = [(sx * (SW + 0.012), -0.05, 0.69), (sx * (SW + 0.012), -0.16, 0.685), (sx * (SW + 0.025), -0.27, 0.682), (sx * (SW + 0.05), -0.3, 0.68)]
    if idx == 0:
        rail = list(reversed(fwd)) + rail
    else:
        rail = rail + fwd
parts.append(tk.tube_path('horseshoe', tk.densify(rail, 2), 0.015, wood, c, segs=14))

# back splat: an S-curved board from the seat's back rail up to the horseshoe, with a carved ruyi cloud panel
splat = []
for i in range(9):
    t = i / 8
    z = SH + 0.02 + t * (0.87 - SH - 0.02)
    y = SD - 0.005 + 0.06 * math.sin(t * math.pi * 0.9) - 0.03 * t
    splat.append((y, z))
parts.append(K.sweep('splat', [(0, y, z) for y, z in splat], [0.075, 0.08, 0.085, 0.085, 0.082, 0.08, 0.08, 0.082, 0.085], [0.008] * 9, wood, c, n=20, p=6.0, resample=3))
# ruyi panel near the top of the splat: a raised cloud-head medallion
ry, rz = splat[6]
parts.append(W.flat('ruyi', (0, ry - 0.0095, rz), (1, 0, 0), (0, 0, 1),
                     [('disc', 0, 0, 0.05, 0.042, wood_dk), ('disc', 0, 0, 0.042, 0.034, wood), ('disc', -0.026, 0.012, 0.016, 0.016, wood_dk),
                      ('disc', 0.026, 0.012, 0.016, 0.016, wood_dk), ('disc', 0, 0.024, 0.016, 0.016, wood_dk), ('disc', 0, -0.006, 0.012, 0.012, wood_dk)], c))

# seat frame, mitred, and the woven cane in it
fw = 0.04
for (x0, y0, x1, y1) in ((-SW - 0.02, -SD - 0.02, SW + 0.02, -SD + fw), (-SW - 0.02, SD - fw, SW + 0.02, SD + 0.02),
                         (-SW - 0.02, -SD, -SW + fw, SD), (SW - fw, -SD, SW + 0.02, SD)):
    parts.append(W.bevbox('seat_frame', x0, y0, SH - 0.04, x1, y1, SH, wood, bevel=0.006, segs=2))
parts += W.cane('seat_cane', (0, 0, SH - 0.006), (1, 0, 0), (0, 1, 0), 2 * SW - 0.06, 2 * SD - 0.06, cane, cane_bg, S=0.014, r=0.0016)

# cusped aprons under the seat on the front and sides
for side in ('front', 'left', 'right', 'back'):
    span = SW if side in ('front', 'back') else SD
    pts = []
    for i in range(25):
        t = -1 + 2 * i / 24
        pts.append((t * span, -0.03 - 0.035 * (1 - abs(t) ** 1.8)))
    outline = [(-span, 0.0)] + pts + [(span, 0.0)]
    if side == 'front':
        parts.append(W.slab('apron', outline, (0, -SD + 0.002, SH - 0.04), (1, 0, 0), (0, 0, 1), 0.014, wood, bev=0.002))
    elif side == 'back':
        parts.append(W.slab('apron', [(u, v * 0.4) for u, v in outline], (0, SD + 0.012, SH - 0.04), (1, 0, 0), (0, 0, 1), 0.014, wood, bev=0.002))
    else:
        sx = -1 if side == 'left' else 1
        parts.append(W.slab('apron', [(u, v * 0.6) for u, v in outline], (sx * (SW - 0.002) + (0.014 if sx > 0 else 0), 0, SH - 0.04), (0, 1, 0), (0, 0, 1), 0.014, wood, bev=0.002))

# stepped stretchers: the footrest lowest at the front, the sides a little higher, the back highest
parts.append(W.bevbox('footrest', -SW - 0.01, -SD - 0.03, 0.06, SW + 0.01, -SD + 0.02, 0.08, wood, bevel=0.004, segs=2))
parts.append(W.bevbox('foot_apron', -SW + 0.03, -SD - 0.015, 0.035, SW - 0.03, -SD + 0.005, 0.06, wood_dk, bevel=0.003, segs=1))
for sx in (-1, 1):
    parts.append(tk.rod('side_stretch', (sx * (SW + 0.006), -SD, 0.12), (sx * (SW + 0.006), SD, 0.12), 0.011, wood, c, segs=10))
parts.append(tk.rod('back_stretch', (-SW, SD + 0.006, 0.17), (SW, SD + 0.006, 0.17), 0.011, wood, c, segs=10))

tk.join(parts, 'ming_armchair')
K.finish()
