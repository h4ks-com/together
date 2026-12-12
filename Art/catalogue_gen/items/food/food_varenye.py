import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_varenye'); packkit.make(tk, 'food_varenye', lid_style='gingham', colour2='#B0202E'); K.finish()
