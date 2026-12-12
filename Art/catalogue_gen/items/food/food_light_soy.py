import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_light_soy'); packkit.make(tk, 'food_light_soy', cap='#C8202F'); K.finish()
