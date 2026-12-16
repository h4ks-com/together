import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import citythings
tk = K.start('city_parasol_beach_far')
citythings.city_parasol_beach_far(tk)
K.finish()
