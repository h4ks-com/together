import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_mixed_dried_fruit'); packkit.make(tk, 'food_mixed_dried_fruit', contents='pieces'); K.finish()
