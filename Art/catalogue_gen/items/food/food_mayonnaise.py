import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_mayonnaise'); packkit.make(tk, 'food_mayonnaise', spout=True, cap='#1E5AA8'); K.finish()
