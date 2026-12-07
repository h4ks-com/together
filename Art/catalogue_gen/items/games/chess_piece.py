"""Giant chess pieces, Staunton pattern, turned from lacquered wood: cream for white, ebony for black, each on a green
felt pad. Waist-high (pawn 60 cm to king 110 cm) and no wider than 40 cm across the base, so two pieces on next-door
squares leave a gap a person can walk through (the knight's first move goes between the pawns).
Run with the piece's id:  blender -b --factory-startup -P items/games/chess_piece.py -- chess_knight_white
Front (the knight's face, the bishop's mitre cut) at -y: in the game, toward the other side."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import bpy
import cat_kit as K

iid = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv else 'chess_king_white'
_, kind, side = iid.split('_')
tk = K.start(iid)
M = tk.mat
c = tk.col('item')

if side == 'white':
    wood = M('wood_ivory', '#F0E4CC', paint=0.05, scale=2.5, rough=0.35)
    trim = M('wood_ivory_shade', '#D9C6A4', paint=0.05, scale=2.5, rough=0.35)
else:
    wood = M('wood_ebony', '#2E2830', paint=0.06, scale=2.5, rough=0.3)
    trim = M('wood_ebony_shade', '#463C46', paint=0.06, scale=2.5, rough=0.3)
felt = M('fabric_felt_green', '#3F8F6B', paint=0.05, scale=14)

R = 0.2          # the base's radius


def base(top):
    """The Staunton foot every piece shares: felt pad, a wide domed plinth with two beads, rising into the stem."""
    tk.lathe('felt', [(0.0, 0.0), (R - 0.006, 0.0), (R - 0.004, 0.006), (0.0, 0.006)], (0, 0, 0), felt, c, segs=56, resample=0)
    prof = [(0.0, 0.006), (R, 0.006), (R, 0.026), (R - 0.008, 0.034), (R - 0.004, 0.044), (R - 0.022, 0.052),
            (R - 0.03, 0.062), (R - 0.026, 0.07), (R - 0.05, 0.09), (R - 0.08, 0.115), (R - 0.098, 0.14), (0.0, top)]
    return tk.lathe('base', prof[:-1] + [(prof[-2][0] - 0.005, prof[-2][1] + 0.01), (0.0, prof[-2][1] + 0.01)], (0, 0, 0), wood, c, segs=56)


def collar(z, r, h=0.022):
    """A turned collar (the ring under a piece's head): a bead between two fillets."""
    tk.lathe('collar', [(0.0, z - h / 2), (r * 0.82, z - h / 2), (r, z - h * 0.2), (r, z + h * 0.2), (r * 0.82, z + h / 2), (0.0, z + h / 2)],
             (0, 0, 0), trim, c, segs=48)


if kind == 'pawn':
    base(0.15)
    tk.lathe('stem', [(0.0, 0.13), (0.11, 0.13), (0.094, 0.17), (0.078, 0.24), (0.07, 0.3), (0.068, 0.33), (0.0, 0.34)], (0, 0, 0), wood, c, segs=48)
    collar(0.345, 0.125, 0.03)
    tk.lathe('neck', [(0.0, 0.355), (0.078, 0.355), (0.07, 0.375), (0.0, 0.39)], (0, 0, 0), wood, c, segs=48, resample=0)
    tk.blob('head', (0, 0, 0.475), (0.118, 0.118, 0.12), wood, c, segs=48, rings=28)

elif kind == 'rook':
    base(0.15)
    tk.lathe('tower', [(0.0, 0.13), (0.13, 0.13), (0.114, 0.18), (0.1, 0.3), (0.098, 0.44), (0.104, 0.5), (0.0, 0.51)], (0, 0, 0), wood, c, segs=48)
    collar(0.52, 0.13, 0.03)
    top = tk.lathe('top', [(0.0, 0.53), (0.128, 0.53), (0.142, 0.56), (0.145, 0.75), (0.0, 0.75)], (0, 0, 0), wood, c, segs=56, resample=0)
    # hollow the top, and cut the battlements: six gaps
    tk.cut(top, tk.cyl('hollow', 0, 0, 0.69, 0.8, 0.1, segs=48))
    for k in range(3):      # each cut goes right across: two gaps
        a = k * math.pi / 3
        gap = tk.box('gap', -0.025, -0.2, 0.68, 0.025, 0.2, 0.8)
        tk.rot(gap, rz=math.degrees(a), pivot=(0, 0, 0))
        tk.cut(top, gap)
    tk.lathe('band', [(0.0, 0.6), (0.147, 0.6), (0.149, 0.612), (0.147, 0.624), (0.0, 0.624)], (0, 0, 0), trim, c, segs=56)

elif kind == 'bishop':
    base(0.15)
    tk.lathe('stem', [(0.0, 0.13), (0.12, 0.13), (0.096, 0.2), (0.075, 0.36), (0.068, 0.5), (0.07, 0.56), (0.0, 0.57)], (0, 0, 0), wood, c, segs=48)
    collar(0.575, 0.12, 0.028)
    tk.lathe('collar2', [(0.0, 0.59), (0.095, 0.59), (0.1, 0.6), (0.0, 0.61)], (0, 0, 0), trim, c, segs=48, resample=0)
    # the mitre: an egg rising to a point, with the slanted cut across its front
    mitre = tk.lathe('mitre', [(0.0, 0.6), (0.06, 0.605), (0.1, 0.65), (0.108, 0.7), (0.095, 0.76), (0.062, 0.81), (0.025, 0.84), (0.0, 0.85)],
                     (0, 0, 0), wood, c, segs=56)
    slit = tk.box('slit', -0.2, -0.012, 0.6, 0.2, 0.012, 1.0)
    tk.rot(slit, rx=-38, pivot=(0, 0, 0.74))
    tk.rot(slit, rz=0, pivot=(0, 0, 0))
    for v in slit.data.vertices:          # the cut runs from the front, rising toward the back-left
        v.co.y -= 0.07
    tk.cut(mitre, slit)
    tk.blob('finial', (0, 0, 0.87), (0.026, 0.026, 0.03), wood, c, segs=24, rings=14)

elif kind == 'queen':
    base(0.15)
    tk.lathe('stem', [(0.0, 0.13), (0.124, 0.13), (0.1, 0.2), (0.078, 0.4), (0.07, 0.6), (0.072, 0.66), (0.0, 0.67)], (0, 0, 0), wood, c, segs=48)
    collar(0.675, 0.13, 0.03)
    tk.lathe('collar2', [(0.0, 0.69), (0.1, 0.69), (0.105, 0.7), (0.0, 0.71)], (0, 0, 0), trim, c, segs=48, resample=0)
    # the coronet: a cup flaring out, with a ring of balls round its rim
    crown = tk.lathe('crown', [(0.0, 0.7), (0.07, 0.705), (0.09, 0.76), (0.13, 0.86), (0.135, 0.875), (0.0, 0.875)], (0, 0, 0), wood, c, segs=56)
    tk.cut(crown, tk.lathe('dish', [(0.0, 0.84), (0.11, 0.875), (0.11, 0.95), (0.0, 0.95)], (0, 0, 0), None, c, segs=48, resample=0))
    for k in range(10):
        a = k * 2 * math.pi / 10
        tk.blob('pearl', (math.cos(a) * 0.128, math.sin(a) * 0.128, 0.885), (0.022, 0.022, 0.022), trim, c, segs=16, rings=10)
    tk.blob('dome', (0, 0, 0.865), (0.085, 0.085, 0.07), wood, c, segs=40, rings=20)
    tk.blob('orb', (0, 0, 0.965), (0.036, 0.036, 0.036), trim, c, segs=24, rings=14)

elif kind == 'king':
    base(0.15)
    tk.lathe('stem', [(0.0, 0.13), (0.126, 0.13), (0.102, 0.2), (0.08, 0.42), (0.072, 0.64), (0.074, 0.7), (0.0, 0.71)], (0, 0, 0), wood, c, segs=48)
    collar(0.715, 0.132, 0.03)
    tk.lathe('collar2', [(0.0, 0.73), (0.102, 0.73), (0.107, 0.74), (0.0, 0.75)], (0, 0, 0), trim, c, segs=48, resample=0)
    tk.lathe('crown', [(0.0, 0.74), (0.072, 0.745), (0.09, 0.8), (0.122, 0.89), (0.126, 0.91), (0.09, 0.93), (0.05, 0.945), (0.0, 0.95)],
             (0, 0, 0), wood, c, segs=56)
    tk.lathe('band', [(0.0, 0.895), (0.128, 0.895), (0.13, 0.905), (0.128, 0.915), (0.0, 0.915)], (0, 0, 0), trim, c, segs=56)
    # the cross, square-section with flared ends, facing front
    tk.box('upright', -0.018, -0.016, 0.94, 0.018, 0.016, 1.1, wood, c, bevel=0.006, segs=3)
    tk.box('arm', -0.06, -0.016, 1.01, 0.06, 0.016, 1.046, wood, c, bevel=0.006, segs=3)
    for x in (-0.06, 0.06):
        tk.box('flare', x - 0.008, -0.018, 1.004, x + 0.008, 0.018, 1.052, trim, c, bevel=0.005, segs=2)
    tk.box('flare_top', -0.024, -0.018, 1.088, 0.024, 0.018, 1.1, trim, c, bevel=0.005, segs=2)

elif kind == 'knight':
    base(0.15)
    tk.lathe('plinth', [(0.0, 0.13), (0.132, 0.13), (0.12, 0.16), (0.118, 0.19), (0.0, 0.2)], (0, 0, 0), wood, c, segs=48)
    collar(0.205, 0.135, 0.03)
    # the horse: neck rising from the collar, leaning back, the head turning forward and down to the muzzle.
    # Path in the y-z plane (front -y); widths across, depths along the body's other side.
    path = [(0, 0.03, 0.22), (0, 0.04, 0.3), (0, 0.045, 0.4), (0, 0.035, 0.5), (0, 0.005, 0.6), (0, -0.04, 0.67),
            (0, -0.095, 0.69), (0, -0.15, 0.665), (0, -0.19, 0.62), (0, -0.205, 0.595)]
    widths = [0.105, 0.1, 0.088, 0.072, 0.064, 0.062, 0.058, 0.052, 0.046, 0.04]
    depths = [0.12, 0.118, 0.112, 0.1, 0.088, 0.08, 0.076, 0.068, 0.058, 0.042]
    K.sweep('neck_head', path, widths, depths, wood, c, n=36, p=2.3)
    # the jaw and cheek: a rounder mass under the head, the throat line running down to the chest
    tk.blob('cheek', (0, -0.07, 0.625), (0.066, 0.075, 0.06), wood, c, segs=32, rings=18)
    tk.blob('chest', (0, -0.035, 0.3), (0.1, 0.09, 0.13), wood, c, segs=32, rings=18)
    # forehead bulge and nose bridge
    tk.blob('brow', (0, -0.08, 0.705), (0.055, 0.05, 0.035), wood, c, segs=28, rings=14)
    # ears: pricked forward, tapering cones leaning back
    for sx in (-1, 1):
        K.sweep('ear', [(sx * 0.034, -0.025, 0.7), (sx * 0.038, -0.02, 0.745), (sx * 0.036, -0.005, 0.79), (sx * 0.03, 0.01, 0.815)],
                [0.022, 0.018, 0.011, 0.002], [0.016, 0.014, 0.009, 0.002], wood, c, n=16, p=2.0, resample=3)
    # eyes: set into the sides of the head, with a lid ridge
    for sx in (-1, 1):
        tk.blob('eye', (sx * 0.055, -0.085, 0.672), (0.012, 0.016, 0.011), trim, c, segs=16, rings=10)
        tk.blob('lid', (sx * 0.055, -0.083, 0.684), (0.014, 0.019, 0.006), wood, c, segs=16, rings=8)
        # nostrils at the muzzle
        tk.blob('nostril', (sx * 0.026, -0.2, 0.61), (0.011, 0.009, 0.013), trim, c, segs=14, rings=8)
    # the mane: a carved ridge of locks down the back of the neck, from behind the ears to the collar
    for k, (y, z) in enumerate([(0.01, 0.71), (0.05, 0.68), (0.08, 0.63), (0.11, 0.56), (0.13, 0.49), (0.145, 0.42),
                                (0.15, 0.35), (0.15, 0.28), (0.145, 0.23)]):
        tk.blob('lock', (0, y, z), (0.03 - k * 0.001, 0.035, 0.046), trim, c, segs=18, rings=10)

K.finish()
