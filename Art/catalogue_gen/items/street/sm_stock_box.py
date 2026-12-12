import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import smkit_dry
tk = K.start('sm_stock_box')
smkit_dry.sm_stock_box(tk)
K.finish()
