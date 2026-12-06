import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import curtain_kit
curtain_kit.make('curtains_cloth_closed_small', rod=1.5, drop=1.5, closed=True)
