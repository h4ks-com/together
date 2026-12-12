import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('garrafa_termica')
M = tk.mat
c = tk.col('item')

# The cafezinho tray: a pump-top coffee thermos (garrafa térmica) in glossy red with a chrome band and a white
# push-button lid, a handle down the back; on a round stainless tray with six little americano glasses (the ribbed
# copo americano) on saucers, two of them with coffee in, and a sugar bowl with a spoon.
red = M('plastic_thermos_red', '#B8262A', rough=0.25, paint=0.04, scale=5)
chrome = M('metal_chrome', '#C8CCD0', rough=0.15, paint=0.03, scale=5)
white = M('plastic_white', '#F1EFEA', rough=0.3, paint=0.03)
steel = M('metal_steel_tray', '#B9BDC0', rough=0.25, paint=0.04, scale=5)
glass = M('glass_cup', '#D9E7E4', rough=0.08, paint=0.02, scale=5)
coffee = M('paint_coffee', '#3A2214', rough=0.15, paint=0.02)
sugar = M('ceramic_sugar_bowl', '#F4F1EA', rough=0.2, paint=0.03, scale=5)
sug = M('paint_sugar', '#FBFAF4', rough=0.8, paint=0.03)

parts = [tk.lathe('tray', [(0.0, 0.0), (0.15, 0.0), (0.16, 0.01), (0.162, 0.016), (0.158, 0.016), (0.15, 0.004), (0.0, 0.004)], (0, 0, 0), steel, c, segs=48, resample=0)]
TX, TY = -0.05, 0.05
th = [tk.lathe('thermos', [(0.0, 0.0), (0.05, 0.0), (0.054, 0.01), (0.054, 0.2), (0.048, 0.22), (0.04, 0.235), (0.0, 0.235)], (TX, TY, 0.004), red, c, segs=32, resample=3)]
th.append(tk.lathe('band', [(0.0545, 0.0), (0.0555, 0.0), (0.0555, 0.018), (0.0545, 0.018)], (TX, TY, 0.004 + 0.18), chrome, c, segs=32, resample=0, closed=True))
th.append(tk.lathe('top', [(0.0, 0.0), (0.042, 0.0), (0.044, 0.02), (0.035, 0.035), (0.0, 0.04)], (TX, TY, 0.239), white, c, segs=28, resample=2))
th.append(tk.lathe('button', [(0.0, 0.0), (0.02, 0.0), (0.02, 0.012), (0.0, 0.014)], (TX, TY, 0.274), red, c, segs=20, resample=0))
th.append(K.sweep('pump_spout', [(TX - 0.03, TY, 0.255), (TX - 0.06, TY, 0.252), (TX - 0.075, TY, 0.244)], [0.012, 0.008, 0.007], [0.008, 0.006, 0.006], white, c, n=10, resample=2))
th.append(tk.tube_path('handle', [(TX + 0.054, TY, 0.2), (TX + 0.09, TY, 0.19), (TX + 0.095, TY, 0.12), (TX + 0.054, TY, 0.08)], 0.008, red, c, segs=8))
K.piece('thermos', th)
# six glasses on saucers round the front of the tray
for k in range(6):
    a = math.radians(-160 + k * 34)
    x, y = 0.04 + math.cos(a) * 0.1, -0.01 + math.sin(a) * 0.1
    g = [tk.lathe('saucer', [(0.0, 0.0), (0.03, 0.0), (0.034, 0.006), (0.0, 0.003)], (x, y, 0.004), white, c, segs=20, resample=0)]
    g.append(tk.lathe('glass', [(0.0, 0.0), (0.022, 0.0), (0.027, 0.07), (0.025, 0.07), (0.02, 0.003), (0.0, 0.003)], (x, y, 0.009), glass, c, segs=18, resample=0, pleats=(12, 0.03)))
    K.mark('cup_%d' % (k + 1), (x, y, 0.012))
    K.piece('glass_%d' % (k + 1), g)
# sugar bowl with spoon
sb = [tk.lathe('sugar_bowl', [(0.0, 0.0), (0.025, 0.0), (0.04, 0.02), (0.042, 0.045), (0.0, 0.03)], (0.07, 0.09, 0.004), sugar, c, segs=24, resample=3)]
sb.append(W.flat('sugar', (0.07, 0.09, 0.04), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.038, 0.038, sug)], c))
sb.append(tk.rod('spoon', (0.07, 0.09, 0.035), (0.1, 0.11, 0.08), 0.0025, chrome, c, segs=5))
K.piece('sugar_bowl', sb)
tk.join(parts, 'garrafa_termica')
K.mark('floor', (TX, TY, 0.014))
K.mark('rim', (TX + 0.04, TY, 0.235))
K.mark('cuprim', (0.04 + 0.1 * math.cos(math.radians(-160)) + 0.025, -0.01 + 0.1 * math.sin(math.radians(-160)), 0.075))
K.finish()
