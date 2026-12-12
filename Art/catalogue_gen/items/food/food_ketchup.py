import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_ketchup'); packkit.make(tk, 'food_ketchup', cap_style='flip', cap='#F2F2EE', shoulder=0.7, neck=0.55); K.finish()
