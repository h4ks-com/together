import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('lamp_table_ceramic')
M = tk.mat
c = tk.col('item')

glaze = M('ceramic_mint', '#A6C5C3', rough=0.3, paint=0.03)
glaze_d = M('ceramic_mint_dark', '#8FB3B1', rough=0.3, paint=0.03)
brass = M('metal_brass', '#D9B36A', rough=0.4, paint=0.04)
shade = M('lamp_shade_cream', '#FFF0D8', paint=0.03, emit='#FFCA79', emit_strength=1.8)
shade_trim = M('fabric_trim_cream', '#F4E2C4', paint=0.03, scale=20)
bulb = M('lamp_bulb', '#FFF4DC', paint=0.0, emit='#FFE2A8', emit_strength=6.0)
felt = M('fabric_felt_dark', '#6E6270', paint=0.04, scale=20)

# glazed ceramic body: a turned vase with a foot, a waist and a shoulder
tk.lathe('Body', [(0.0, 0.0), (0.06, 0.0), (0.062, 0.008), (0.055, 0.02), (0.058, 0.06), (0.075, 0.1), (0.078, 0.13),
                  (0.07, 0.17), (0.045, 0.2), (0.042, 0.215), (0.05, 0.225), (0.0, 0.228)],
         (0.0, 0.0, 0.0), glaze, c, segs=48, axis='z', resample=3)
tk.lathe('Glaze band', [(0.058, 0.0), (0.06, 0.01), (0.058, 0.02), (0.0, 0.02)], (0.0, 0.0, 0.02), glaze_d, c,
         segs=48, axis='z', resample=0)
tk.lathe('FootFelt', [(0.0, 0.0), (0.06, 0.0), (0.06, -0.003), (0.0, -0.003)], (0.0, 0.0, 0.0), felt, c, segs=40,
         axis='z', resample=0)

# brass neck and a socket collar
tk.cyl('Neck', 0.0, 0.0, 0.225, 0.3, 0.008, 0.008, brass, c, segs=14)
tk.lathe('SocketCollar', [(0.0, 0.0), (0.02, 0.0), (0.022, 0.012), (0.02, 0.024), (0.0, 0.024)], (0.0, 0.0, 0.235), brass,
         c, segs=24, axis='z', resample=0)
tk.lathe('Bulb', [(0.0, 0.0), (0.03, 0.0), (0.035, 0.02), (0.028, 0.045), (0.0, 0.05)], (0.0, 0.0, 0.26), bulb, c,
         segs=20, axis='z', resample=3)

# pleated cream shade, a cone that flares at the bottom, with a fabric trim line
tk.lathe('Shade', [(0.16, 0.0), (0.155, 0.12), (0.12, 0.2), (0.1, 0.25)], (0.0, 0.0, 0.25), shade, c, segs=72,
         axis='z', pleats=(24, 0.03), smooth_angle=70, resample=3)
tk.lathe('ShadeTrim', [(0.156, 0.0), (0.162, 0.006), (0.158, 0.012), (0.152, 0.006)], (0.0, 0.0, 0.25), shade_trim, c,
         segs=72, axis='z', resample=0, closed=True)
tk.lathe('ShadeTopTrim', [(0.1, 0.0), (0.104, 0.005), (0.1, 0.01), (0.096, 0.005)], (0.0, 0.0, 0.5), shade_trim, c,
         segs=72, axis='z', resample=0, closed=True)
K.finish()
