"""Adds the food and cookware (foodkit.py) to items.json and writes their three-line item scripts. Safe to run again.
Sizes are the longest side in metres; run with sizes= to take them from what was built (final/<cat>/<id>.json)."""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
FOOD = [('tomato', 'a ripe tomato', 0.075), ('onion', 'a brown onion', 0.11), ('carrot', 'a carrot with its tops', 0.25), ('pepper', 'a yellow pepper', 0.115),
        ('mushroom', 'chestnut mushrooms', 0.11), ('potato', 'a potato', 0.105), ('broccoli', 'a head of broccoli', 0.135), ('egg', 'an egg', 0.057),
        ('chicken', 'a chicken breast', 0.155), ('bacon', 'rashers of streaky bacon', 0.21), ('fish', 'a fillet of salmon', 0.2), ('sausage', 'three sausages', 0.145),
        ('steak', 'a steak', 0.175), ('cheese', 'a wedge of cheese', 0.12), ('butter', 'a block of butter in its wrapper', 0.17), ('milk', 'a bottle of milk', 0.232),
        ('pasta', 'a bundle of spaghetti', 0.26), ('rice', 'a sack of rice', 0.142), ('bread', 'a loaf of bread', 0.242), ('flour', 'a bag of flour', 0.16),
        ('sugar', 'a jar of sugar', 0.134), ('chocolate', 'a bar of chocolate', 0.16), ('strawberry', 'a punnet of strawberries', 0.135), ('banana', 'a banana', 0.19),
        ('apple', 'an apple', 0.09)]
NEW = [('food_' + i, 'food', p, s, 6000) for i, p, s in FOOD] + [
    ('food_bits', 'food', 'chopped food (takes the colour of what was chopped)', 0.1, 3000),
    ('cook_pan', 'kitchen', 'frying pan, peach enamel, wooden handle', 0.46, 6000),
    ('cook_pot', 'kitchen', 'saucepan, mint enamel, wooden handle', 0.38, 6000),
    ('cook_dish', 'kitchen', 'round oven dish, fluted, pink', 0.316, 8000),
    ('cook_plate', 'kitchen', 'dinner plate, cream with a pink band', 0.255, 4000),
    ('cook_bowl', 'kitchen', 'bowl, mint and cream', 0.153, 4000),
    ('cook_board', 'kitchen', 'beech chopping board with a cook\'s knife', 0.4, 6000),
    ('cook_kit', 'kitchen', 'the shapes cooked food is shown with (not a thing to place)', 2.2, 30000),
    ('delivery_crate', 'kitchen', 'wooden crate that shopping is delivered in', 0.56, 8000),
]
p = os.path.join(HERE, 'items.json')
j = json.load(open(p, encoding='utf-8'))
by = {i['id']: i for i in j['items']}
sync = 'sizes' in sys.argv
for iid, cat, text, size, faces in NEW:
    if iid not in by:
        by[iid] = dict(id=iid, cat=cat, p=text, size=size, faces=faces)
        j['items'].append(by[iid])
    if sync:
        m = os.path.join(HERE, '..', 'catalogue', 'final', cat, iid + '.json')
        if os.path.exists(m):
            by[iid]['size'] = round(max(json.load(open(m, encoding='utf-8'))['size']), 3)
    d = os.path.join(HERE, 'items', cat)
    os.makedirs(d, exist_ok=True)
    with open(os.path.join(d, iid + '.py'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('import os, sys\nsys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), \'..\', \'..\'))\n'
                'import cat_kit as K\nimport foodkit\ntk = K.start(%r)\nfoodkit.%s(tk)\nK.finish()\n' % (iid, iid))
with open(p, 'w', encoding='utf-8', newline='\n') as f:
    json.dump(j, f, indent=1, ensure_ascii=False)
print('ok', len(j['items']))
