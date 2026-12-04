"""Rebuild the whole apartment from scratch and export it to Unity."""
import bpy, importlib, runpy, os, sys

P = os.path.dirname(os.path.abspath(__file__))
if P not in sys.path:
    sys.path.append(P)
import tk
importlib.reload(tk)

bpy.context.window.scene = bpy.data.scenes["Together_Apartment"]
for n in ('Shell', 'Furniture'):
    tk.clear(n)
tk.reset_materials()
for s in ('b01_shell_rig', 'b10_sofa', 'b11_living', 'b12_kitchen', 'b13_bedroom', 'b14_hall_bath_balcony', 'b20_props', 'b21_round2', 'b22_round3', 's02_hall_hard', 's03_hall_assemble', 's04_living_soft', 's05_rest_soft', 's06_living_hard', 's07_kitchen_hard'):
    f = os.path.join(P, s + '.py')
    if os.path.exists(f):
        runpy.run_path(f)
bpy.ops.wm.save_mainfile()
runpy.run_path(os.path.join(P, 'export_unity.py'))
