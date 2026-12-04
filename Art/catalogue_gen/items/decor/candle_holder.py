import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('candle_holder')
M = tk.mat
c = tk.col('item')

brass = M('metal_candle_brass', '#D8A95B', rough=0.28, paint=0.03, scale=10)
wax = M('paper_candle_wax', '#FFF6E4', rough=0.7, paint=0.02, scale=10)
flame = M('lamp_bulb_candle', '#FFE7A8', rough=0.5, paint=0.0, scale=4, emit='#FFD27A', emit_strength=2.0)

# a turned brass holder: foot, stem with a bead, and a shallow drip cup
tk.lathe('holder', [(0.0, 0.0), (0.06, 0.0), (0.066, 0.006), (0.06, 0.014), (0.03, 0.02),
                    (0.012, 0.035), (0.01, 0.06), (0.012, 0.075), (0.028, 0.09), (0.034, 0.1),
                    (0.04, 0.108), (0.042, 0.115), (0.0, 0.115)],
         (0, 0, 0), brass, c, segs=40, resample=3)
# a candle standing in the cup
tk.cyl('candle', 0.0, 0.0, 0.112, 0.2, 0.019, 0.019, wax, c, segs=20)
tk.cyl('candle_top', 0.0, 0.0, 0.2, 0.203, 0.0185, 0.0185, wax, c, segs=20)
tk.rod('wick', (0.0, 0.0, 0.2), (0.0, 0.0, 0.212), 0.0016, M('fabric_candle_wick', '#3A2E28', rough=1.0, paint=0.02, scale=10), c, segs=4)
tk.blob('flame', (0.0, 0.0, 0.222), (0.011, 0.011, 0.018), flame, c, segs=12, rings=8)

K.finish()
