import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_bread_sauce'); packkit.make(tk, 'food_bread_sauce', sachets=1, d=0.008); K.finish()
