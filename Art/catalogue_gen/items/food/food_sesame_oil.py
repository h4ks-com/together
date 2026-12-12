import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_sesame_oil'); packkit.make(tk, 'food_sesame_oil', cap='#E2B23C'); K.finish()
