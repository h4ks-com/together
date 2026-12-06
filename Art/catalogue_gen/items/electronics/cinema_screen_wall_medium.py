import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('cinema_screen_wall_medium')
M = tk.mat
c = tk.col('item')

velvet = M('fabric_cinema_black', '#1E1B22', rough=1.0, paint=0.02, scale=6)
frame = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
screen = M('tv_screen', '#2F3B55', rough=0.12, paint=0.03)
metal = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
led = M('paint_led_mint', '#A8F0D0', rough=0.3, paint=0, emit='#A8F0D0', emit_strength=1.5)

# A fixed-frame cinema screen: 16:9 picture, a wide black velvet border that soaks up the edge of the picture, on a
# slim frame that stands a few centimetres off the wall on four brackets. Front faces -y; the wall is behind (+y).
W = 3                      # overall width
B = 0.07                     # velvet border
PW = W - 2 * B               # picture width
PH = PW * 9 / 16
H = PH + 2 * B
D = 0.045                    # frame depth
tk.box('Frame', -W / 2, 0.0, 0.0, W / 2, D, H, frame, c, bevel=0.008, segs=2)
# velvet border: four rounded bars proud of the frame
tk.box('VelvetTop', -W / 2, -0.012, H - B, W / 2, 0.004, H, velvet, c, bevel=0.005, segs=2)
tk.box('VelvetBottom', -W / 2, -0.012, 0.0, W / 2, 0.004, B, velvet, c, bevel=0.005, segs=2)
tk.box('VelvetLeft', -W / 2, -0.012, 0.0, -W / 2 + B, 0.004, H, velvet, c, bevel=0.005, segs=2)
tk.box('VelvetRight', W / 2 - B, -0.012, 0.0, W / 2, 0.004, H, velvet, c, bevel=0.005, segs=2)
# the picture surface, set just behind the velvet's face
tk.box('tv_screen', -PW / 2, -0.004, B, PW / 2, -0.001, B + PH, screen, c, bevel=0.0, segs=1)
# standby light, bottom right of the border
tk.blob('Standby', (W / 2 - 0.12, -0.013, B / 2), (0.006, 0.003, 0.006), led, c, segs=10, rings=6)
# wall brackets and the tensioning bolts down each side of the frame
for sx in (-1, 1):
    for sz in (0.2, 0.8):
        x = sx * (W / 2 - 0.3)
        tk.box('Bracket', x - 0.04, D, H * sz - 0.06, x + 0.04, D + 0.035, H * sz + 0.06, metal, c, bevel=0.004, segs=2)
n = max(3, int(H / 0.35))
for sx in (-1, 1):
    for k in range(n):
        z = H * (k + 0.5) / n
        tk.rod('Bolt', (sx * (W / 2 + 0.001), D / 2, z), (sx * (W / 2 + 0.006), D / 2, z), 0.007, metal, c, segs=10)
K.finish()
