import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('robot_vacuum')
M = tk.mat
c = tk.col('item')
black = M('plastic_black', '#2B2730', rough=0.4, paint=0.02)
dark = M('plastic_charcoal', '#3A3642', rough=0.5, paint=0.02)
white = M('plastic_white', '#F3EFF2', rough=0.5, paint=0.02)
chrome = M('metal_chrome', '#DDE3E8', rough=0.25, paint=0.03)
rubber = M('rubber_black', '#2A2A2E', rough=0.8, paint=0)
led = M('paint_led_mint', '#A8F0D0', rough=0.3, paint=0, emit='#A8F0D0', emit_strength=1.5)
# A low disc with a raised sensor turret, a bumper round the front half, side brush and wheels, on its charging dock.
R = 0.17
tk.lathe('Body', [(0.0, 0.012), (R - 0.012, 0.012), (R, 0.022), (R, 0.07), (R - 0.008, 0.08), (0.0, 0.08)], (0, 0, 0), white, c, segs=56)
tk.arc('Bumper', (0, 0, 0.046), R + 0.002, 180, 360, 0.012, dark, c, plane='xy', steps=28, segs=8)
tk.lathe('Turret', [(0.0, 0.08), (0.046, 0.08), (0.05, 0.085), (0.05, 0.098), (0.044, 0.104), (0.0, 0.104)], (0, 0.03, 0), dark, c, segs=36)
tk.lathe('TurretLens', [(0.047, 0.088), (0.0515, 0.088), (0.0515, 0.096), (0.047, 0.096)], (0, 0.03, 0), black, c, segs=36, resample=0, closed=True)
tk.lathe('Lid', [(0.0, 0.0805), (0.085, 0.0805), (0.088, 0.0795), (0.0, 0.0795)], (0, -0.055, 0), white, c, segs=40, resample=0)
for k, col in enumerate((led, chrome)):
    tk.lathe('Button', [(0.0, 0.0), (0.011, 0.0), (0.011, 0.003), (0.0, 0.003)], (-0.018 + k * 0.036, -0.13, 0.08), col, c, segs=18, resample=0)
for sx in (-1, 1):
    tk.lathe('Wheel', [(0.0, -0.012), (0.03, -0.012), (0.034, -0.006), (0.034, 0.006), (0.03, 0.012), (0.0, 0.012)], (sx * 0.11, 0.0, 0.034), rubber, c, segs=24, axis='x')
for k in range(3):
    a = math.radians(k * 120 + 20)
    tk.rod('Brush', (0.105, -0.105, 0.008), (0.105 + 0.05 * math.cos(a), -0.105 + 0.05 * math.sin(a), 0.003), 0.003, chrome, c, segs=6)
# the dock behind it
tk.box('DockBack', -0.09, R + 0.005, 0.0, 0.09, R + 0.05, 0.11, dark, c, bevel=0.01, segs=3)
tk.box('DockRamp', -0.09, R - 0.05, 0.0, 0.09, R + 0.01, 0.01, dark, c, bevel=0.004, segs=2)
tk.blob('DockLight', (0.0, R + 0.004, 0.09), (0.004, 0.002, 0.004), led, c, segs=8, rings=6)
K.finish()
