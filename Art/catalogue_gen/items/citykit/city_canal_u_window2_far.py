import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
os.environ['KIT_NOSCALE'] = '1'
import cat_kit as K
import citykit
tk = K.start('city_canal_u_window2_far')
citykit.build('city_canal_u_window2_far')
K.finish()
