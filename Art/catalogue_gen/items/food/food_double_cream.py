import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_double_cream'); packkit.make(tk, 'food_double_cream', cap='#E2B84C'); K.finish()
