import os, sys, math, random
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import worldkit as W
tk = K.start('chimarrao')
M = tk.mat
c = tk.col('item')
random.seed(2)

# Chimarrão from the south: a cuia (a gourd, polished brown, with a silver-rimmed mouth and a little engraved
# band) packed with bright green erva-mate heaped to one side, the silver bomba (straw) standing in it, its
# mouthpiece gold; on a small leather-ringed stand; beside it a tall steel thermos with a pour spout, and the
# erva pack.
gourd = M('wood_cuia_gourd', '#6E4024', rough=0.4, paint=0.06, scale=4)
gourd_lt = M('wood_cuia_light', '#9A6236', rough=0.4, paint=0.05)
silver = M('metal_silver', '#C9CCCF', rough=0.2, paint=0.03, scale=5)
gold = M('metal_gold', '#D4AA45', rough=0.25, paint=0.03)
erva = M('plant_erva_mate', '#6E9B32', rough=0.85, paint=0.08, scale=8)
erva_dk = M('plant_erva_wet', '#4A6E24', rough=0.6, paint=0.06)
leather = M('fabric_leather_brown', '#5A3620', rough=0.6, paint=0.06, scale=5)
steel = M('metal_steel_brushed', '#A9ADB0', rough=0.3, paint=0.04, scale=5)
black = M('plastic_black', '#1E1E1E', rough=0.4, paint=0.03)
pack = M('paper_erva_pack', '#E9D9A0', rough=0.8, paint=0.04)
pack_g = M('paint_pack_green', '#2E7A3A', rough=0.6, paint=0.02)

parts = [tk.lathe('stand', [(0.03, 0.0), (0.05, 0.0), (0.052, 0.02), (0.045, 0.025), (0.035, 0.022), (0.03, 0.0)], (0, 0, 0), leather, c, segs=28, resample=0, closed=True)]
gp = [(0.0, 0.0), (0.025, 0.002), (0.05, 0.03), (0.058, 0.07), (0.052, 0.1), (0.042, 0.115), (0.04, 0.122)]
cu = [tk.lathe('cuia', gp + [(0.036, 0.12), (0.0, 0.09)], (0, 0, 0.012), gourd, c, segs=32, resample=4)]
gr = W.radius_fn([(r, z + 0.012) for r, z in gp])
for k in range(20):
    cu.append(W.on_turned('cuia_mottle', gr, (0, 0, 0), random.uniform(0, 6.28), random.uniform(0.03, 0.1), [('disc', 0, 0, random.uniform(0.006, 0.015), random.uniform(0.004, 0.01), gourd_lt)]))
cu.append(tk.arc('rim', (0, 0, 0.134), 0.04, 0, 360, 0.004, silver, c, plane='xy', steps=32, segs=5))
for k in range(16):
    a = 2 * math.pi * k / 16
    cu.append(W.on_turned('band', gr, (0, 0, 0), a, 0.118, [('rect', 0, 0, 0.012, 0.008, silver), ('disc', 0, 0, 0.003, 0.003, gourd)]))
# erva heaped to one side, a wet hollow on the other
ev = [tk.blob('erva', (0.01, 0.0, 0.13), (0.035, 0.036, 0.014), erva, c, segs=14, rings=8)]
ev.append(W.flat('erva_wet', (-0.016, 0.0, 0.1335), (1, 0, 0), (0, 1, 0), [('disc', 0, 0, 0.017, 0.022, erva_dk)], c))
cu += ev
# bomba
cu.append(tk.rod('bomba', (-0.018, 0.0, 0.08), (-0.04, 0.0, 0.25), 0.0035, silver, c, segs=8))
cu.append(tk.lathe('bomba_filter', [(0.0, 0.0), (0.009, 0.004), (0.01, 0.02), (0.004, 0.03), (0.0, 0.03)], (-0.018, 0.0, 0.07), silver, c, segs=12, resample=2))
cu.append(tk.tube_path('bomba_tip', [(-0.04, 0.0, 0.25), (-0.043, 0.0, 0.26), (-0.05, 0.0, 0.265)], 0.0035, gold, c, segs=8))
K.piece('cuia', cu)
# thermos
TX = 0.13
th = [tk.lathe('thermos', [(0.0, 0.0), (0.045, 0.0), (0.045, 0.24), (0.04, 0.25), (0.0, 0.25)], (TX, 0.02, 0.0), steel, c, segs=28, resample=0)]
th.append(tk.lathe('thermos_cap', [(0.0, 0.0), (0.035, 0.0), (0.036, 0.03), (0.02, 0.045), (0.0, 0.046)], (TX, 0.02, 0.25), black, c, segs=24, resample=2))
th.append(K.sweep('thermos_spout', [(TX - 0.03, 0.02, 0.275), (TX - 0.055, 0.02, 0.28)], [0.012, 0.009], [0.008, 0.006], black, c, n=8, resample=1))
th.append(tk.tube_path('thermos_handle', [(TX + 0.045, 0.02, 0.2), (TX + 0.075, 0.02, 0.19), (TX + 0.075, 0.02, 0.11), (TX + 0.045, 0.02, 0.1)], 0.007, black, c, segs=8))
K.piece('thermos', th)
# the erva pack
pk = [W.bevbox('erva_pack', -0.16, -0.03, 0.0, -0.08, 0.03, 0.17, pack, bevel=0.004, segs=1)]
pk.append(W.flat('pack_label', (-0.12, -0.0305, 0.09), (1, 0, 0), (0, 0, 1), [('rect', 0, 0, 0.07, 0.06, pack_g), ('disc', 0, 0.01, 0.018, 0.012, pack)], c))
pk.append(W.glyphs('pack_txt', 'ERVA MATE', (-0.12, -0.031, 0.065), (1, 0, 0), (0, 0, 1), 0.009, pack, depth=0.0, font='sans'))
K.piece('erva_pack', pk)
tk.join(parts, 'chimarrao')
K.finish()
