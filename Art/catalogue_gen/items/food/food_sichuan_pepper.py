import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_sichuan_pepper'); packkit.make(tk, 'food_sichuan_pepper', contents='peppercorns', colour2='#2A2420'); K.finish()
