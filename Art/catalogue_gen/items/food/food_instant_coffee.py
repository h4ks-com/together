import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_instant_coffee'); packkit.make(tk, 'food_instant_coffee', cap='#2A1A14', bits='seeds', colour2='#6A4A30'); K.finish()
