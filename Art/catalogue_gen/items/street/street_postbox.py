import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import streetkit
tk = K.start('street_postbox')
streetkit.street_postbox(tk)
K.finish()
