import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_goose_fat'); packkit.make(tk, 'food_goose_fat', cap='#D8BC78'); K.finish()
