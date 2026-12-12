import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_ramen'); packkit.make(tk, 'food_ramen', contents='ramen', tray='#2A2A2E'); K.finish()
