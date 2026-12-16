import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import flykit
tk = K.start('balloon_pegs')
flykit.balloon_pegs(tk)
K.finish()
