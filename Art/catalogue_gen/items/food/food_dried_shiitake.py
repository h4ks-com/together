import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_dried_shiitake'); packkit.make(tk, 'food_dried_shiitake', contents='shiitake', colour2='#D9C9A8'); K.finish()
