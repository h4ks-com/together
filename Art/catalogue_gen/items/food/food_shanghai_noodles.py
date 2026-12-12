import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_shanghai_noodles'); packkit.make(tk, 'food_shanghai_noodles', contents='shanghai'); K.finish()
