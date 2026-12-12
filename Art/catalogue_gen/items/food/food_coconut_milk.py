import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_coconut_milk'); packkit.make(tk, 'food_coconut_milk', cap='#F4F4F0', shoulder=0.64, neck=0.42); K.finish()
