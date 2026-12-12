import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import meatkit
tk = K.start('cook_roasting_tin')
meatkit.cook_roasting_tin(tk)
K.finish()
