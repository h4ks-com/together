import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_rice_vermicelli'); packkit.make(tk, 'food_rice_vermicelli', contents='skeins'); K.finish()
