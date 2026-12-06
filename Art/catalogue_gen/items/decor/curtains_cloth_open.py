import os, sys
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
import curtain_kit
curtain_kit.make('curtains_cloth_open', rod=2.2, drop=2.3, closed=False)
