import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_requeijao'); packkit.make(tk, 'food_requeijao', taper=0.94); K.finish()
