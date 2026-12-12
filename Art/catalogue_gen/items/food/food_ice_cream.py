import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_ice_cream'); packkit.make(tk, 'food_ice_cream', h=0.1, taper=0.88, cap='#2F5DA8'); K.finish()
