import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import freshkit
tk = K.start('food_sweet_potato')
freshkit.food_sweet_potato(tk)
K.finish()
