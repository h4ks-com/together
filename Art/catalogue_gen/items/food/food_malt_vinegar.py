import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_malt_vinegar'); packkit.make(tk, 'food_malt_vinegar', cap='#2A2A2E'); K.finish()
