"""Adds the corner shop's fittings (shopkit.py) to items.json and writes their item scripts. Safe to run again;
run with sizes to take the sizes from what was built."""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
NEW = [('shop_shelf', 'shop shelving, four shelves', 1.72, 4000), ('shop_counter', 'shop counter, panelled, oak top', 2.08, 3000),
       ('shop_till', 'old brass cash register', 0.47, 9000), ('shop_selfcheckout', 'self-checkout with a screen and a bagging shelf', 1.84, 8000),
       ('shop_basket', 'wicker shopping basket', 0.45, 9000), ('shop_sign', 'shop name board, raised letters', 3.06, 22000),
       ('shop_awning', 'striped shop awning, scalloped', 3.6, 6000)]
p = os.path.join(HERE, 'items.json')
j = json.load(open(p, encoding='utf-8'))
by = {i['id']: i for i in j['items']}
for iid, text, size, faces in NEW:
    if iid not in by:
        by[iid] = dict(id=iid, cat='street', p=text, size=size, faces=faces)
        j['items'].append(by[iid])
    if 'sizes' in sys.argv:
        m = os.path.join(HERE, '..', 'catalogue', 'final', 'street', iid + '.json')
        if os.path.exists(m):
            by[iid]['size'] = round(max(json.load(open(m, encoding='utf-8'))['size']), 3)
    with open(os.path.join(HERE, 'items', 'street', iid + '.py'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('import os, sys\nsys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), \'..\', \'..\'))\n'
                'import cat_kit as K\nimport shopkit\ntk = K.start(%r)\nshopkit.%s(tk)\nK.finish()\n' % (iid, iid))
with open(p, 'w', encoding='utf-8', newline='\n') as f:
    json.dump(j, f, indent=1, ensure_ascii=False)
print('ok', len(j['items']))
