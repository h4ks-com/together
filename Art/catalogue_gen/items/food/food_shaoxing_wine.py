import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_shaoxing_wine'); packkit.make(tk, 'food_shaoxing_wine', cap='#D4AF5A', shoulder=0.6); K.finish()
