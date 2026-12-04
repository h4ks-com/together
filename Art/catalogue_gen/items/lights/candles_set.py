import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('candles_set')
M = tk.mat
c = tk.col('item')

tray = M('ceramic_cream', '#F6EFE2', rough=0.35, paint=0.03)
tray_rim = M('ceramic_peach', '#F7C7A8', rough=0.35, paint=0.03)
wax = M('paper_candle_cream', '#FFF6E6', rough=0.6, paint=0.02)
wax_p = M('paper_candle_pink', '#F6BFD0', rough=0.6, paint=0.02)
wax_m = M('paper_candle_mint', '#BFE6D6', rough=0.6, paint=0.02)
wick = M('plastic_black', '#2B2730', rough=0.8, paint=0.01)
flame = M('lamp_flame', '#FFE49A', rough=0.4, paint=0.0, emit='#FFC857', emit_strength=6.0)

# a round tray with a raised rim and a little foot
tk.lathe('Tray', [(0.0, 0.0), (0.13, 0.0), (0.14, 0.008), (0.135, 0.016), (0.12, 0.02), (0.0, 0.02)], (0.0, 0.0, 0.01),
         tray, c, segs=48, axis='z', resample=3)
tk.lathe('TrayRim', [(0.128, 0.02), (0.14, 0.02), (0.145, 0.026), (0.138, 0.032), (0.128, 0.028)], (0.0, 0.0, 0.0),
         tray_rim, c, segs=48, axis='z', resample=0, closed=True)

# three candles of different heights, each with a wick, a melted rim and a flame
CANDLES = [(-0.06, 0.0, 0.2, 0.024, wax), (0.04, -0.03, 0.14, 0.022, wax_p), (0.05, 0.05, 0.1, 0.02, wax_m)]
for x, y, h, r, m in CANDLES:
    base = 0.03
    tk.lathe('Candle', [(0.0, 0.0), (r, 0.0), (r, h - 0.01), (r + 0.002, h - 0.004), (r - 0.002, h), (0.0, h)],
             (x, y, base), m, c, segs=32, axis='z', resample=0)
    tk.lathe('Drip', [(0.0, 0.0), (r * 0.5, 0.0), (r * 0.5, 0.012), (0.0, 0.012)], (x + r * 0.9, y, base + h - 0.035),
             m, c, segs=8, axis='z', resample=0)
    tk.rod('Wick', (x, y, base + h), (x, y, base + h + 0.012), 0.0018, wick, c, segs=4)
    tk.blob('Flame', (x, y, base + h + 0.022), (0.009, 0.009, 0.018), flame, c, segs=10, rings=8)
K.finish()
