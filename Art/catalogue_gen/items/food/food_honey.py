import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_honey'); packkit.make(tk, 'food_honey', lid_style='cloth', colour2='#D8C49A'); K.finish()
