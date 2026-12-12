import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_red_bean_paste'); packkit.make(tk, 'food_red_bean_paste', lid='ring'); K.finish()
