import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K
import sinks
tk = K.start('kitchen_sink_unit')
sinks.kitchen_sink_unit(tk)
K.finish()
