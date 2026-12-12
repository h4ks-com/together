import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import smkit_cold
tk = K.start('sm_freezer_chest')
smkit_cold.sm_freezer_chest(tk)
K.finish()
