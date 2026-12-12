import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_ground_almonds'); packkit.make(tk, 'food_ground_almonds', contents='powder'); K.finish()
