import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import fitted
tk = K.start('kitchen_wall_double')
fitted.kitchen_wall_double(tk)
K.finish()
