import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import meatkit
tk = K.start('food_turkey_crown')
meatkit.food_turkey_crown(tk)
K.finish()
