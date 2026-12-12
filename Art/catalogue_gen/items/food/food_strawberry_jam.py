import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_strawberry_jam'); packkit.make(tk, 'food_strawberry_jam', lid_style='gingham'); K.finish()
