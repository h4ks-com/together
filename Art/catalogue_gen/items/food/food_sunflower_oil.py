import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_sunflower_oil'); packkit.make(tk, 'food_sunflower_oil', cap='#2E7D4F'); K.finish()
