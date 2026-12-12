import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_sauerkraut'); packkit.make(tk, 'food_sauerkraut', bits='flakes', colour2='#E07A2A', cap='#8E1F2C'); K.finish()
