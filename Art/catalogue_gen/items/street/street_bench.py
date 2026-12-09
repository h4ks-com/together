import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import streetkit
tk = K.start('street_bench')
streetkit.street_bench(tk)
K.finish()
