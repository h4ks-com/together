import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_pickled_cucumbers'); packkit.make(tk, 'food_pickled_cucumbers', bits='flakes', colour2='#3E5A22', fill=0.95); K.finish()
