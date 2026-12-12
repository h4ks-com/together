import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_milk_candy'); packkit.make(tk, 'food_milk_candy', contents='candy', colour='#F6F4EE', colour2='#2F5DA8'); K.finish()
