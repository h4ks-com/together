import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_black_vinegar'); packkit.make(tk, 'food_black_vinegar', cap='#C8202F'); K.finish()
