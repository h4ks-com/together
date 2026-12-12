import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import smkit_cold
tk = K.start('sm_deli_counter')
smkit_cold.sm_deli_counter(tk)
K.finish()
