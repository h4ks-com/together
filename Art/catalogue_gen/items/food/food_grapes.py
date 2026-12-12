import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import freshkit
tk = K.start('food_grapes')
freshkit.food_grapes(tk)
K.finish()
