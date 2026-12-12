import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_vanilla'); packkit.make(tk, 'food_vanilla', glass='#5A3418', cap='#1C1C1C'); K.finish()
