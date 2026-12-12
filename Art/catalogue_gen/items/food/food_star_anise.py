import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_star_anise'); packkit.make(tk, 'food_star_anise', contents='stars', colour2='#A8743A'); K.finish()
