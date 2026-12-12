import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_desiccated_coconut'); packkit.make(tk, 'food_desiccated_coconut'); K.finish()
