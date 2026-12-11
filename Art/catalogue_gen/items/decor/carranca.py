import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('carranca')
M = tk.mat
c = tk.col('item')
random.seed(29)

# A carranca from the São Francisco river: the carved figurehead that once rode the prow of the barges to scare
# off river spirits, now a guardian in the house. A fierce half-human, half-lion head on a long thick neck, its
# mouth wide open in a roar (red inside, big white teeth and fangs), bulging round eyes, a broad flat nose,
# heavy brows, and a mane of thick carved locks flowing back and down the neck; painted in the folk manner: dark
# red-brown face, black mane, white and red details. It stands on a squared wooden block.
face = M('paint_carranca_face', '#8A3A24', rough=0.55, paint=0.08, scale=5)
mane = M('paint_carranca_mane', '#1E1A18', rough=0.55, paint=0.08, scale=5)
mouth = M('paint_carranca_mouth', '#B82020', rough=0.45, paint=0.04)
teeth = M('paint_carranca_teeth', '#F1EDE4', rough=0.4, paint=0.03)
eye_w = M('paint_carranca_eye', '#F1EDE4', rough=0.35, paint=0.03)
eye_b = M('paint_carranca_pupil', '#141210', rough=0.3, paint=0.03)
wood = M('wood_carranca_block', '#5A3A24', rough=0.6, paint=0.06, scale=4)

parts = [W.bevbox('block', -0.11, -0.11, 0.0, 0.11, 0.13, 0.1, wood, bevel=0.008, segs=2)]
# neck: a thick column leaning forward (towards -y, the way the head faces)
neck = [(0, 0.02, 0.1), (0, 0.0, 0.25), (0, -0.03, 0.36)]
parts.append(tk.tube_path('neck', tk.densify(neck, 3), [0.085, 0.08, 0.075, 0.072, 0.07, 0.07, 0.07], face, c, segs=16))
HC = (0, -0.06, 0.45)
parts.append(tk.blob('skull', (HC[0], HC[1] + 0.02, HC[2] + 0.02), (0.085, 0.09, 0.09), face, c, segs=20, rings=14))
parts.append(tk.blob('jaw', (HC[0], HC[1] - 0.04, HC[2] - 0.065), (0.065, 0.07, 0.03), face, c, segs=16, rings=10))
parts.append(tk.blob('upper_lip', (HC[0], HC[1] - 0.085, HC[2] - 0.005), (0.06, 0.04, 0.03), face, c, segs=16, rings=10))
parts.append(tk.blob('mouth_in', (HC[0], HC[1] - 0.1, HC[2] - 0.04), (0.045, 0.02, 0.025), mouth, c, segs=14, rings=8))
parts.append(tk.blob('nose', (HC[0], HC[1] - 0.115, HC[2] + 0.025), (0.032, 0.022, 0.02), face, c, segs=12, rings=8))
for s in (-1, 1):
    parts.append(tk.blob('nostril', (HC[0] + s * 0.014, HC[1] - 0.13, HC[2] + 0.02), (0.007, 0.004, 0.005), eye_b, c, segs=6, rings=4))
    parts.append(tk.blob('eye', (HC[0] + s * 0.038, HC[1] - 0.08, HC[2] + 0.065), (0.022, 0.016, 0.022), eye_w, c, segs=12, rings=8))
    parts.append(tk.blob('pupil', (HC[0] + s * 0.038, HC[1] - 0.095, HC[2] + 0.065), (0.009, 0.004, 0.011), eye_b, c, segs=8, rings=5))
    parts.append(tk.blob('brow', (HC[0] + s * 0.04, HC[1] - 0.078, HC[2] + 0.092), (0.03, 0.016, 0.012), face, c, segs=10, rings=6))
    parts.append(tk.blob('cheek', (HC[0] + s * 0.06, HC[1] - 0.055, HC[2] + 0.005), (0.026, 0.03, 0.028), face, c, segs=10, rings=6))
    parts.append(tk.blob('ear', (HC[0] + s * 0.085, HC[1] + 0.01, HC[2] + 0.07), (0.012, 0.022, 0.03), face, c, segs=8, rings=6))
    # fangs
    parts.append(tk.lathe('fang', [(0.0, 0.0), (0.007, 0.0), (0.0, -0.03)], (HC[0] + s * 0.035, HC[1] - 0.105, HC[2] - 0.022), teeth, c, segs=8, resample=0))
    parts.append(tk.lathe('fang_lo', [(0.0, 0.0), (0.006, 0.0), (0.0, 0.025)], (HC[0] + s * 0.03, HC[1] - 0.1, HC[2] - 0.062), teeth, c, segs=8, resample=0))
for k in range(4):
    x = (k - 1.5) * 0.013
    parts.append(W.bevbox('tooth', x - 0.0055, HC[1] - 0.112, HC[2] - 0.03, x + 0.0055, HC[1] - 0.1, HC[2] - 0.015, teeth, bevel=0.002, segs=1))
    parts.append(W.bevbox('tooth_lo', x - 0.0055, HC[1] - 0.1, HC[2] - 0.065, x + 0.0055, HC[1] - 0.088, HC[2] - 0.052, teeth, bevel=0.002, segs=1))
# mane: thick locks sweeping back from the brow and down the neck, curled at the ends
for row in range(5):
    n = 9
    for k in range(n):
        a = math.pi * (0.05 + 0.9 * k / (n - 1))
        r = 0.085 + 0.005 * row
        start = (HC[0] + math.cos(a) * r, HC[1] - 0.03 + row * 0.03, HC[2] + 0.02 + math.sin(a) * r * 0.95)
        drop = 0.12 + 0.05 * row + random.uniform(-0.02, 0.02)
        end = (start[0] * 1.25, start[1] + 0.08 + 0.02 * row, start[2] - drop)
        mid = ((start[0] + end[0]) / 2 * 1.15, (start[1] + end[1]) / 2 + 0.03, (start[2] + end[2]) / 2 + 0.02)
        pts = tk.densify([start, mid, end], 3)
        rr = [0.016, 0.017, 0.017, 0.016, 0.014, 0.012, 0.01]
        parts.append(tk.tube_path('lock', pts, rr[:len(pts)] + [0.009] * (len(pts) - len(rr)), mane, c, segs=8))
        parts.append(tk.blob('curl', end, (0.012, 0.012, 0.012), mane, c, segs=8, rings=5))
# beard tufts under the jaw
for k in range(5):
    x = (k - 2) * 0.022
    parts.append(tk.tube_path('beard', [(x, HC[1] - 0.05, HC[2] - 0.085), (x * 1.1, HC[1] - 0.06, HC[2] - 0.13), (x * 1.2, HC[1] - 0.045, HC[2] - 0.16)], [0.012, 0.01, 0.006], mane, c, segs=8))
tk.join(parts, 'carranca')
K.finish()
