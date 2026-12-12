import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_plum_sauce'); packkit.make(tk, 'food_plum_sauce', cap='#D8BC78', bits='fruit', colour2='#7A2E3A'); K.finish()
