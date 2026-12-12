import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_queijo_coalho'); packkit.make(tk, 'food_queijo_coalho', contents='sticks'); K.finish()
