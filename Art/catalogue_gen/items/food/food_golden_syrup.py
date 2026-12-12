import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_golden_syrup'); packkit.make(tk, 'food_golden_syrup', lid='lever', metal='#D4B050'); K.finish()
