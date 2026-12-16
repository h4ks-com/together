import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import flykit
tk = K.start('balloon_envelope_far')
flykit.balloon_envelope_far(tk)
K.finish()
