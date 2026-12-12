import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_apple_juice'); packkit.make(tk, 'food_apple_juice', cap='#3C6E47'); K.finish()
