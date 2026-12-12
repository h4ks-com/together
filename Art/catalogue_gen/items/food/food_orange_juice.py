import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_orange_juice'); packkit.make(tk, 'food_orange_juice', cap='#F28A1E'); K.finish()
