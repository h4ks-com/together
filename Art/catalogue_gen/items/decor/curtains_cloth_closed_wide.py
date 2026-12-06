import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import curtain_kit
curtain_kit.make('curtains_cloth_closed_wide', rod=3.2, drop=2.4, closed=True)
