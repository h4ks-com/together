import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_doce_de_leite'); packkit.make(tk, 'food_doce_de_leite', lid_style='gingham', colour2='#3A6AB0'); K.finish()
