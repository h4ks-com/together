import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import flykit
tk = K.start('drone_gimbal')
flykit.drone_gimbal(tk)
K.finish()
