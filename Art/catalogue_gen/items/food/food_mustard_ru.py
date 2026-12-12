import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_mustard_ru'); packkit.make(tk, 'food_mustard_ru', cap='#8E1F2C'); K.finish()
