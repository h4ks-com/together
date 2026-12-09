import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import foodkit
tk = K.start('delivery_crate')
foodkit.delivery_crate(tk)
K.finish()
