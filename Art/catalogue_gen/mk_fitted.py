"""Adds the fitted pieces (fitted.py) to items.json and writes their three-line item scripts. Safe to run again."""
import json, os
HERE = os.path.dirname(os.path.abspath(__file__))
NEW = [
    ('kitchen_run_long', 'kitchen', 'fitted kitchen cupboards, long run: three drawers and five cupboards under a wooden worktop', 3.3, 16000),
    ('kitchen_base_single', 'kitchen', 'fitted kitchen cupboard, one door, wooden worktop', 0.94, 6000),
    ('kitchen_run_low', 'kitchen', 'fitted kitchen cupboards, low run of four under a wooden worktop', 2.5, 12000),
    ('kitchen_run_bar', 'kitchen', 'fitted cupboards for under a bar, four doors, no top', 2.56, 12000),
    ('kitchen_wall_double', 'kitchen', 'kitchen wall cupboard, two doors', 1.2, 8000),
    ('kitchen_wall_single', 'kitchen', 'kitchen wall cupboard, one door', 0.75, 6000),
    ('pantry_tall', 'kitchen', 'tall pantry cupboard, two doors, six shelves', 2.25, 10000),
    ('cooker_house', 'kitchen', 'white cooker: four rings, peach dials, an oven with a drop-down door', 0.955, 8000),
    ('wardrobe_fitted', 'storage', 'tall white wardrobe: two doors, hanging rail, shelves', 2.66, 12000),
    ('chest_fitted', 'storage', 'white chest of three drawers on turned legs', 1.21, 9000),
    ('desk_fitted', 'tables', 'long white desk with three drawers', 1.8, 8000),
    ('dressing_fitted', 'tables', 'white dressing table with two drawers', 1.3, 8000),
    ('record_cabinet_fitted', 'storage', 'record cabinet: a shelf of records and a drawer', 0.72, 8000),
    ('tv_unit_fitted', 'storage', 'long TV unit: two cupboards and an open middle with a games console', 2.68, 10000),
    ('shoe_cabinet_fitted', 'storage', 'shoe cabinet with two louvred doors', 1.26, 14000),
    ('vanity_fitted', 'bathroom', 'bathroom vanity cupboard, two doors (the basin stands on it)', 1.16, 8000),
]
p = os.path.join(HERE, 'items.json')
j = json.load(open(p, encoding='utf-8'))
have = {i['id'] for i in j['items']}
for iid, cat, text, size, faces in NEW:
    if iid not in have:
        j['items'].append(dict(id=iid, cat=cat, p=text, size=size, faces=faces))
    d = os.path.join(HERE, 'items', cat)
    with open(os.path.join(d, iid + '.py'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('import os, sys\nsys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), \'..\', \'..\'))\n'
                'import cat_kit as K\nimport fitted\ntk = K.start(%r)\nfitted.%s(tk)\nK.finish()\n' % (iid, iid))
with open(p, 'w', encoding='utf-8', newline='\n') as f:
    json.dump(j, f, indent=1, ensure_ascii=False)
print('ok', len(j['items']))
