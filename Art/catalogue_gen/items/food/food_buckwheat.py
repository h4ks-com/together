import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_buckwheat'); packkit.make(tk, 'food_buckwheat', contents='grains'); K.finish()
