"""Smoke machine (a party fogger) for the floor or a shelf. A soft-cornered mint housing on four rubber feet, with
slotted vents down both sides. At the front is a steel nozzle in a round bezel, with a dark throat the fog pours out
of, and a small control panel with two knobs, a READY lamp and a heat lamp. On top are a carry handle with a rubber grip
and, at the back, a clear fluid tank with pink fog juice inside, a level line and a screw cap. The power lead leaves
the back and curls on the floor beside it, ending at a timer remote with a big button. The nozzle's mouth is marked
'nozzle', which is where the game pours the fog from."""
import os, sys, math
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
tk = K.start('smoke_machine')
M = tk.mat
c = tk.col('item')

body = M('plastic_mint', '#A9E5CF', paint=0.05, rough=0.42)
trim = M('plastic_ivory', '#F3EEE2', rough=0.4)
dark = M('paint_vent_dark', '#2A2B31', paint=0.02, rough=0.85)
steel = M('metal_steel', '#A9B0BA', rough=0.28)
rubber = M('plastic_rubber', '#3A3940', paint=0.03, rough=0.95)
glass = M('glass_tank', '#EAF3F4', rough=0.06, paint=0.0)
juice = M('plastic_fog_juice', '#F6A8C8', paint=0.02, rough=0.2)
lilac = M('plastic_lilac', '#B9A6E8', paint=0.04, rough=0.45)
led_red = M('paint_led_red', '#FF7A8A', rough=0.3, paint=0, emit='#FF7A8A', emit_strength=1.6)
led_green = M('paint_led_mint', '#A8F0D0', rough=0.3, paint=0, emit='#A8F0D0', emit_strength=1.5)

# the housing (front at -y)
X, Y0, Y1, Z0, Z1 = 0.13, -0.12, 0.14, 0.025, 0.2
tk.box('housing', -X, Y0, Z0, X, Y1, Z1, body, c, bevel=0.018, segs=4)
# an ivory band round the bottom edge
tk.box('band', -X - 0.002, Y0 - 0.002, Z0 + 0.008, X + 0.002, Y1 + 0.002, Z0 + 0.022, trim, c, bevel=0.006, segs=2)
# vents down both sides: rows of rounded slots
for sx in (-1, 1):
    for i in range(7):
        y = -0.075 + i * 0.03
        tk.box('vent', sx * (X + 0.0005) - 0.003, y - 0.006, 0.075, sx * (X + 0.0005) + 0.003, y + 0.006, 0.165, dark, c, bevel=0.004, segs=2)
# feet
for fx in (-1, 1):
    for fy in (-1, 1):
        tk.lathe('foot', [(0.0, 0.0), (0.016, 0.0), (0.019, 0.006), (0.017, 0.02), (0.0, 0.026)], (fx * 0.095, fy * 0.09 + 0.01, 0), rubber, c, segs=20)

# the nozzle: a round bezel on the front face, a stepped steel nozzle and its dark throat
NZ = 0.115                    # the nozzle's height
tk.lathe('bezel', [(0.0, 0.0), (0.05, 0.0), (0.054, -0.006), (0.05, -0.012), (0.0, -0.012)], (-0.035, Y0 + 0.001, NZ), trim, c, segs=40, axis='y', resample=0)
tk.lathe('nozzle', [(0.036, -0.01), (0.036, -0.03), (0.031, -0.036), (0.028, -0.06), (0.03, -0.072), (0.03, -0.08)], (-0.035, Y0, NZ), steel, c, segs=36, axis='y')
tk.lathe('throat', [(0.0, -0.05), (0.022, -0.05), (0.024, -0.079), (0.0, -0.079)], (-0.035, Y0, NZ), dark, c, segs=28, axis='y', resample=0)
for i in range(3):                     # grooves round the nozzle
    tk.lathe('ring', [(0.0373, -0.016 - i * 0.006), (0.0373, -0.019 - i * 0.006)], (-0.035, Y0, NZ), dark, c, segs=36, axis='y', resample=0)
K.mark('nozzle', (-0.035, Y0 - 0.08, NZ))

# the control panel, right of the nozzle
tk.box('panel', 0.03, Y0 - 0.004, 0.06, 0.115, Y0 + 0.01, 0.175, trim, c, bevel=0.006, segs=3)
for i, z in enumerate((0.145, 0.095)):
    tk.lathe('knob', [(0.0, 0.0), (0.016, 0.0), (0.016, -0.012), (0.013, -0.018), (0.0, -0.019)], (0.055, Y0 - 0.003, z), lilac, c, segs=24, axis='y', resample=0)
    tk.box('pointer', 0.0535, Y0 - 0.0235, z + 0.004, 0.0565, Y0 - 0.02, z + 0.013, dark, c)
tk.blob('lamp_ready', (0.096, Y0 - 0.005, 0.15), (0.007, 0.004, 0.007), led_green, c, segs=12, rings=8)
tk.blob('lamp_heat', (0.096, Y0 - 0.005, 0.1), (0.007, 0.004, 0.007), led_red, c, segs=12, rings=8)
tk.lathe('lamp_rim', [(0.0, 0.0), (0.0095, 0.0), (0.0095, -0.003), (0.0, -0.003)], (0.096, Y0 - 0.003, 0.15), steel, c, segs=16, axis='y', resample=0)
tk.lathe('lamp_rim', [(0.0, 0.0), (0.0095, 0.0), (0.0095, -0.003), (0.0, -0.003)], (0.096, Y0 - 0.003, 0.1), steel, c, segs=16, axis='y', resample=0)

# the carry handle on top, front half
for hx in (-0.075, 0.075):
    tk.box('handle_post', hx - 0.012, -0.065, Z1 - 0.004, hx + 0.012, -0.035, Z1 + 0.02, trim, c, bevel=0.006, segs=2)
pts = [(-0.075, -0.05, Z1 + 0.015), (-0.07, -0.05, Z1 + 0.045), (-0.045, -0.05, Z1 + 0.058), (0.0, -0.05, Z1 + 0.061),
       (0.045, -0.05, Z1 + 0.058), (0.07, -0.05, Z1 + 0.045), (0.075, -0.05, Z1 + 0.015)]
tk.tube_path('handle', tk.densify(pts, 6) if hasattr(tk, 'densify') else pts, 0.009, steel, c, segs=12)
tk.lathe('grip', [(0.0, -0.05), (0.013, -0.05), (0.0145, -0.04), (0.0145, 0.04), (0.013, 0.05), (0.0, 0.05)], (0, -0.05, Z1 + 0.06), rubber, c, segs=20, axis='x')
for i in range(-4, 5):                 # ridges on the grip
    tk.lathe('ridge', [(0.0, 0.0), (0.0152, 0.0), (0.0152, 0.003), (0.0, 0.003)], (i * 0.009, -0.05, Z1 + 0.06), rubber, c, segs=20, axis='x', resample=0)

# the fluid tank at the back of the top: clear, with pink juice to a level, a level line and a cap
T0, T1 = 0.02, 0.125
tk.box('tank_seat', -0.105, T0 - 0.01, Z1 - 0.004, 0.105, T1 + 0.01, Z1 + 0.006, trim, c, bevel=0.005, segs=2)
tk.box('tank', -0.095, T0, Z1 + 0.004, 0.095, T1, Z1 + 0.085, glass, c, bevel=0.012, segs=3)
tk.box('juice', -0.0962, T0 - 0.0012, Z1 + 0.0035, 0.0962, T1 + 0.0012, Z1 + 0.052, juice, c, bevel=0.0125, segs=3)      # (the game paints glass solid: the juice shows as the tank's lower half)
for k in range(5):                     # the level scale on its front
    z = Z1 + 0.02 + k * 0.012
    tk.box('mark', 0.06, T0 - 0.0015, z, 0.06 + (0.018 if k % 2 == 0 else 0.01), T0 + 0.0005, z + 0.0018, dark, c)
tk.lathe('cap', [(0.0, Z1 + 0.084), (0.022, Z1 + 0.084), (0.024, Z1 + 0.09), (0.024, Z1 + 0.104), (0.02, Z1 + 0.108), (0.0, Z1 + 0.109)],
         (0.05, (T0 + T1) / 2, 0), lilac, c, segs=28, resample=0)
for i in range(16):                    # its grip ridges
    a = 2 * math.pi * i / 16
    b = tk.box('cap_rib', -0.002, -0.0015, Z1 + 0.088, 0.002, 0.0015, Z1 + 0.104, lilac, c)
    tk.rot(b, rz=math.degrees(a), pivot=(0, 0, 0))
    for v in b.data.vertices:
        v.co.x += 0.05 + math.cos(a) * 0.0245
        v.co.y += (T0 + T1) / 2 + math.sin(a) * 0.0245

# the power lead out of the back, curling on the floor, and the timer remote at its end
lead = [(0.08, Y1 + 0.0, 0.05), (0.08, Y1 + 0.03, 0.04), (0.09, Y1 + 0.06, 0.008), (0.13, Y1 + 0.06, 0.006),
        (0.17, Y1 + 0.02, 0.006), (0.19, -0.03, 0.006), (0.2, -0.07, 0.006), (0.205, -0.1, 0.012)]
tk.tube_path('lead', tk.densify(lead, 6), 0.0035, rubber, c, segs=8)
tk.lathe('strain', [(0.0, 0.0), (0.008, 0.0), (0.006, 0.025), (0.004, 0.035), (0.0, 0.035)], (0.08, Y1 - 0.002, 0.05), rubber, c, segs=12, axis='y', resample=0)
RX, RY = 0.205, -0.135
tk.box('remote', RX - 0.032, RY - 0.05, 0.0, RX + 0.032, RY + 0.035, 0.024, lilac, c, bevel=0.008, segs=3)
tk.lathe('remote_button', [(0.0, 0.0), (0.017, 0.0), (0.018, 0.006), (0.015, 0.011), (0.0, 0.012)], (RX, RY - 0.005, 0.023), led_red, c, segs=24, resample=0)
tk.lathe('remote_ring', [(0.019, 0.0), (0.022, 0.0), (0.022, 0.004), (0.019, 0.004)], (RX, RY - 0.005, 0.022), trim, c, segs=24, resample=0)
tk.box('remote_timer', RX - 0.02, RY + 0.017, 0.022, RX + 0.02, RY + 0.03, 0.027, dark, c, bevel=0.002, segs=1)
tk.blob('remote_led', (RX + 0.022, RY - 0.038, 0.024), (0.003, 0.003, 0.002), led_green, c, segs=8, rings=6)

K.finish()
