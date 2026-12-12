import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_dried_chillies'); packkit.make(tk, 'food_dried_chillies', contents='chillies', colour2='#7A7A3A'); K.finish()
