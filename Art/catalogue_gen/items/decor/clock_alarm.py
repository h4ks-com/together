import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('clock_alarm')
M = tk.mat
c = tk.col('item')

body = M('plastic_alarm_pink', '#F2B5C4', rough=0.35, paint=0.03, scale=6)
face = M('plastic_alarm_face', '#FFF8EC', rough=0.3, paint=0.02, scale=4)
brass = M('metal_alarm_brass', '#D8A95B', rough=0.3, paint=0.03, scale=10)
ink = M('paint_alarm_ink', '#4E4258', rough=0.5, paint=0.02, scale=4)
rubber = M('rubber_alarm_foot', '#5A4E60', rough=0.8, paint=0.02, scale=4)

# rounded body
tk.box('alarm_body', -0.07, -0.03, 0.012, 0.07, 0.03, 0.095, body, c, bevel=0.012, segs=4)
# the dial, set into the front
tk.lathe('alarm_dial', [(0.0, -0.004), (0.05, -0.004), (0.052, -0.002), (0.052, 0.0), (0.0, 0.0)],
         (0, -0.03, 0.054), face, c, segs=48, resample=0, axis='y')
# tick marks, a hand pair
for h in range(12):
    a = math.radians(90 - h * 30)
    tk.rod('tick%d' % h, (math.cos(a) * 0.038, -0.036, 0.054 + math.sin(a) * 0.038),
           (math.cos(a) * 0.046, -0.036, 0.054 + math.sin(a) * 0.046), 0.0018, ink, c, segs=4)
tk.rod('alarm_hour', (0, -0.036, 0.054), (0.012, -0.036, 0.07), 0.0022, ink, c, segs=6)
tk.rod('alarm_minute', (0, -0.036, 0.054), (-0.004, -0.036, 0.085), 0.0016, ink, c, segs=6)
tk.blob('alarm_hub', (0, -0.036, 0.054), (0.004, 0.003, 0.004), brass, c, segs=10, rings=6)
# two domed bells on top with a hammer between
for s in (-1, 1):
    tk.lathe('bell%d' % s, [(0.0, 0.0), (0.038, 0.0), (0.04, 0.008), (0.032, 0.03), (0.016, 0.042), (0.0, 0.044)],
             (s * 0.045, 0.0, 0.095), brass, c, segs=28, resample=3)
    tk.rod('bell_stem%d' % s, (s * 0.045, 0.0, 0.095), (s * 0.045, 0.0, 0.1), 0.004, brass, c, segs=6)
tk.rod('hammer_arm', (-0.045, 0.0, 0.14), (0.045, 0.0, 0.14), 0.0035, brass, c, segs=6)
tk.rod('hammer_stem', (0.0, 0.0, 0.1), (0.0, 0.0, 0.14), 0.003, brass, c, segs=6)
tk.blob('hammer_head', (0, 0, 0.143), (0.008, 0.006, 0.006), brass, c, segs=10, rings=6)
# little rubber feet
for x in (-0.05, 0.05):
    for y in (-0.02, 0.02):
        tk.cyl('foot', x, y, 0.0, 0.012, 0.008, 0.008, rubber, c, segs=12)
# the alarm button on the back top
tk.cyl('alarm_button', 0.0, 0.02, 0.095, 0.105, 0.007, 0.007, brass, c, segs=12)

K.finish()
