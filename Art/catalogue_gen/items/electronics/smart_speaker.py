import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('smart_speaker')
M = tk.mat
c = tk.col('item')
black = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
dark = M('plastic_charcoal', '#3A3642', rough=0.5, paint=0.02)
white = M('plastic_white', '#F3EFF2', rough=0.5, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
led = M('paint_led_mint', '#A8F0D0', rough=0.3, paint=0, emit='#A8F0D0', emit_strength=1.5)
cloth = M('fabric_speaker_blush', '#E9B8C6', rough=1.0, paint=0.03, scale=8)
# A cloth-wrapped pebble with a touch top ringed by a light, standing on a rubber base.
tk.lathe('Body', [(0.0, 0.006), (0.058, 0.006), (0.07, 0.03), (0.075, 0.07), (0.07, 0.115), (0.058, 0.142), (0.04, 0.152), (0.0, 0.152)], (0, 0, 0), cloth, c, segs=40)
tk.lathe('Top', [(0.0, 0.153), (0.036, 0.153), (0.039, 0.151), (0.0, 0.151)], (0, 0, 0), white, c, segs=40, resample=0)
tk.lathe('LightRing', [(0.039, 0.1505), (0.044, 0.1495), (0.044, 0.152), (0.039, 0.153)], (0, 0, 0), led, c, segs=40, resample=0, closed=True)
for k in range(4):
    a = math.radians(k * 90 + 45)
    tk.blob('TouchDot', (0.02 * math.cos(a), 0.02 * math.sin(a), 0.1535), (0.003, 0.003, 0.0008), dark, c, segs=8, rings=6)
tk.lathe('Base', [(0.0, 0.0), (0.054, 0.0), (0.058, 0.006), (0.0, 0.006)], (0, 0, 0), rubber, c, segs=40, resample=0)
tk.tube_path('Cable', [(0.0, 0.058, 0.012), (0.0, 0.085, 0.004), (0.02, 0.12, 0.004)], 0.003, white, c, segs=8)
K.finish()
