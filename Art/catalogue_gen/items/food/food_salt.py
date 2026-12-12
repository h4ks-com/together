import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_salt'); packkit.make(tk, 'food_salt', taper=1.0); K.finish()
