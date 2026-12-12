import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_beansprouts'); packkit.make(tk, 'food_beansprouts', contents='sprouts', colour2='#D8CC72'); K.finish()
