import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_prawn_crackers'); packkit.make(tk, 'food_prawn_crackers', contents='crackers', colour2='#F4C9C2'); K.finish()
