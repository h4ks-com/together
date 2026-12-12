import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_dende_oil'); packkit.make(tk, 'food_dende_oil', cap='#8E1F2C'); K.finish()
