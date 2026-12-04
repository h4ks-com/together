import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('speaker_bookshelf')
M = tk.mat
c = tk.col('item')

wood = M('wood_oak', '#C99A6B', rough=0.5, paint=0.06, scale=4)
cloth = M('fabric_grille_mint', '#A9D8C8', paint=0.04, scale=40)
cone = M('plastic_charcoal', '#3A3642', rough=0.5, paint=0.02)
ring = M('plastic_black', '#2B2730', rough=0.45, paint=0.02)
dome = M('metal_brass', '#D9B36A', rough=0.35, paint=0.04)
port = M('plastic_dark', '#24212A', rough=0.7, paint=0.01)
feet = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)

def speaker(name, x):
    p = [tk.box('cab', x - 0.08, -0.1, 0.02, x + 0.08, 0.1, 0.32, wood, c, bevel=0.014, segs=3)]
    # front baffle: a cloth panel with a rounded edge, proud of the cabinet
    p.append(tk.box('baffle', x - 0.068, -0.104, 0.03, x + 0.068, -0.098, 0.3, cloth, c, bevel=0.008, segs=3))
    for z in (0.02, 0.32):
        for sx in (-0.06, 0.06):
            p.append(tk.cyl('foot', x + sx, 0.0, 0.0, 0.02, 0.009, 0.009, feet, c, segs=8))
    tk.join(p, name)
    # woofer: a black ring with a dark cone and a dust cap
    tk.lathe(name + '_WooferRing', [(0.058, 0.0), (0.06, -0.004), (0.052, -0.006), (0.05, -0.002), (0.05, 0.0)],
             (x, -0.105, 0.2), ring, c, segs=40, axis='y', resample=0)
    tk.lathe(name + '_WooferCone', [(0.0, 0.0), (0.05, 0.0), (0.04, -0.005), (0.015, -0.008), (0.0, -0.009)],
             (x, -0.104, 0.2), cone, c, segs=40, axis='y', resample=3)
    # tweeter dome above it, in brass
    tk.blob(name + '_Tweeter', (x, -0.1, 0.085), (0.02, 0.012, 0.02), dome, c, segs=18, rings=8)
    tk.lathe(name + '_TweeterRing', [(0.024, 0.0), (0.026, -0.002), (0.022, -0.003), (0.0, -0.003)], (x, -0.1, 0.085), ring, c,
             segs=24, axis='y', resample=0)

speaker('SpeakerLeft', -0.1)
speaker('SpeakerRight', 0.1)
K.finish()
