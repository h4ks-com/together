import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_hearts_of_palm'); packkit.make(tk, 'food_hearts_of_palm', cap='#D8BC78', fill=0.95); K.finish()
