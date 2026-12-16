import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import citythings
tk = K.start('city_ferris_cabin')
citythings.city_ferris_cabin(tk)
K.finish()
