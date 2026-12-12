import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import meatkit
tk = K.start('food_rye_bread')
meatkit.food_rye_bread(tk)
K.finish()
