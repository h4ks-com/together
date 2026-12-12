import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_black_bean_sauce'); packkit.make(tk, 'food_black_bean_sauce', cap='#2A2A2E', bits='beans', colour2='#141010'); K.finish()
