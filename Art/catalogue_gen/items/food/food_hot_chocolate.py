import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_hot_chocolate'); packkit.make(tk, 'food_hot_chocolate', taper=0.95); K.finish()
