import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_chilli_bean_paste'); packkit.make(tk, 'food_chilli_bean_paste', cap='#C8202F', bits='chilli', colour2='#7A1A10'); K.finish()
