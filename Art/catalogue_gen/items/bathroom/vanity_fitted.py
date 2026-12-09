import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import fitted
tk = K.start('vanity_fitted')
fitted.vanity_fitted(tk)
K.finish()
