import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import meatkit
tk = K.start('food_christmas_cake')
meatkit.food_christmas_cake(tk)
K.finish()
