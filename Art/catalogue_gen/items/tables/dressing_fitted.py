import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import fitted
tk = K.start('dressing_fitted')
fitted.dressing_fitted(tk)
K.finish()
