import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import cat_kit as K; import packkit
tk = K.start('food_green_beans'); packkit.make(tk, 'food_green_beans', contents='green_beans', tray='#2A2A2E'); K.finish()
