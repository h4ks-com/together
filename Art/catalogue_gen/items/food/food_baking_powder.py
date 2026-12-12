import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_baking_powder'); packkit.make(tk, 'food_baking_powder', taper=0.96); K.finish()
