import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import tablekit
tk = K.start('glass_tumbler')
tablekit.glass_tumbler(tk)
K.finish()
