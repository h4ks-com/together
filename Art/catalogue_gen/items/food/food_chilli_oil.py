import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_chilli_oil'); packkit.make(tk, 'food_chilli_oil', cap='#C8202F', bits='flakes', colour2='#6E1A12'); K.finish()
