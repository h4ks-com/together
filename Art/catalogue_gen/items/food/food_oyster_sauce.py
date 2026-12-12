import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_oyster_sauce'); packkit.make(tk, 'food_oyster_sauce', cap='#C8202F', shoulder=0.62, neck=0.5); K.finish()
