import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_mozzarella'); packkit.make(tk, 'food_mozzarella', d=0.06, window=(0.12, 0.14, 0.88, 0.8), contents='powder'); K.finish()
