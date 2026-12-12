import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_cassava_flour'); packkit.make(tk, 'food_cassava_flour', contents='powder'); K.finish()
