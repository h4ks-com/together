import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import shopkit
tk = K.start('shop_shelf')
shopkit.shop_shelf(tk)
K.finish()
