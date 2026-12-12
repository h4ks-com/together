import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_olive_oil'); packkit.make(tk, 'food_olive_oil', pack='bottle', glass='#2E4A2E', cap='#C9A54A', shoulder=0.62, neck=0.3); K.finish()
