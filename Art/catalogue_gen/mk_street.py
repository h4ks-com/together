"""Adds the street's furniture (streetkit.py) to items.json and writes their three-line item scripts. Safe to run again.
Sizes are the longest side in metres; run with sizes= to take them from what was built (final/<cat>/<id>.json)."""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
NEW = [
    ('street_lamp_lantern', 'street lamp: an old lantern on a cast post', 3.56, 14000),
    ('street_lamp_crook', 'street lamp: a crook with a hanging bell shade', 3.7, 14000),
    ('street_lamp_globe', 'street lamp: a frosted globe on a cast post', 3.35, 14000),
    ('street_drain', 'drain grate for the gutter', 0.54, 2000),
    ('street_hedge', 'two metres of clipped hedge', 2.32, 6000),
    ('street_picket', 'two metres of white picket fence', 2.0, 3000),
    ('street_picket_post', 'post for a picket fence', 1.14, 800),
    ('street_gate', 'garden gate under a rose arch', 2.33, 60000),
    ('street_postbox', 'American kerbside mailbox on a post', 1.2, 6000),
    ('street_tree_maple', 'maple tree', 7.5, 40000),
    ('street_tree_cherry', 'cherry tree in blossom', 5.5, 40000),
    ('street_tree_birch', 'silver birch', 8.5, 40000),
    ('street_bush_hydrangea', 'hydrangea bush in flower', 1.3, 30000),
    ('street_bush_box', 'box bush clipped into a ball', 1.0, 12000),
    ('street_flowerbed', 'flower bed of tulips, edged with stones', 2.35, 60000),
    ('street_bench', 'park bench, wooden slats on cast-iron ends', 1.62, 12000),
]
p = os.path.join(HERE, 'items.json')
j = json.load(open(p, encoding='utf-8'))
by = {i['id']: i for i in j['items']}
sync = 'sizes' in sys.argv
for iid, text, size, faces in NEW:
    if iid not in by:
        by[iid] = dict(id=iid, cat='street', p=text, size=size, faces=faces)
        j['items'].append(by[iid])
    if sync:
        m = os.path.join(HERE, '..', 'catalogue', 'final', 'street', iid + '.json')
        if os.path.exists(m):
            by[iid]['size'] = round(max(json.load(open(m, encoding='utf-8'))['size']), 3)
    d = os.path.join(HERE, 'items', 'street')
    os.makedirs(d, exist_ok=True)
    with open(os.path.join(d, iid + '.py'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('import os, sys\nsys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), \'..\', \'..\'))\n'
                'import cat_kit as K\nimport streetkit\ntk = K.start(%r)\nstreetkit.%s(tk)\nK.finish()\n' % (iid, iid))
with open(p, 'w', encoding='utf-8', newline='\n') as f:
    json.dump(j, f, indent=1, ensure_ascii=False)
print('ok', len(j['items']))
