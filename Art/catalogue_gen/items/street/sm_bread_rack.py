import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import smkit_dry
tk = K.start('sm_bread_rack')
smkit_dry.sm_bread_rack(tk)
K.finish()
