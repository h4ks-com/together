# -*- coding: utf-8 -*-
"""Adds the supermarket's goods (goods.py), its fittings and the new kitchen things to items.json, and writes the game's
list of goods (Game/Assets/Resources/Food/goods.json). Safe to run again; sizes already in items.json are kept unless
run with sizes= (then taken from what was built, final/<cat>/<id>.json).

  python mk_goods.py [sizes]
"""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import goods as G

# packs made from the packaging kit (packkit.py); everything else is modelled one by one
KIT = {'bag_block', 'bag_crimp', 'pouch', 'box', 'tin', 'tin_flat', 'jar', 'bottle', 'bottle_oil', 'bottle_pet', 'can', 'carton',
       'brick', 'tub', 'vacuum', 'tube', 'shaker', 'wrapper', 'packet', 'sleeve', 'pudding'}

FACES = dict(loose=6000, bunch=8000, net=8000, punnet=8000, whole=12000, bakery=8000, tray=6000)

# the shop's fittings (cat 'street', like the corner shop's)
FITTINGS = [
    ('sm_chiller', 'open-fronted multideck chiller for the back wall: four lit shelves and a well, price strips, night blind', 2.1, 30000),
    ('sm_freezer_upright', 'upright freezer with three glass doors that open, five wire shelves behind each', 2.3, 30000),
    ('sm_freezer_chest', 'chest freezer with two sliding glass lids and a well with a wire divider', 1.9, 20000),
    ('sm_deli_counter', 'serve-over counter with curved front glass, chilled display deck, a back work shelf with scales', 2.5, 30000),
    ('sm_drinks_fridge', 'single glass-door drinks fridge with a lit header, five shelves', 2.05, 16000),
    ('sm_checkout', 'checkout desk: conveyor belt, divider bars, scanner, till screen, card machine, bagging well, cashier stool', 2.8, 30000),
    ('sm_sliding_doors', 'automatic sliding glass entrance doors in an aluminium frame, two leaves, sensor box over them', 2.6, 16000),
    ('sm_swing_doors', 'stock room double swing doors with round porthole windows and kick plates', 2.1, 12000),
    ('sm_gondola', 'double-sided shelving bay: four shelves and a base deck each side, price-strip edges, kick plates', 1.65, 16000),
    ('sm_gondola_end', 'end-of-aisle display: deep shelves and a header board', 1.9, 12000),
    ('sm_wall_bay', 'single-sided wall shelving bay: five shelves and a base deck, price-strip edges', 2.1, 12000),
    ('sm_produce_stand', 'stepped stand of tilted wooden crates for fruit and veg, three tiers of three', 1.8, 24000),
    ('sm_bread_rack', 'wooden bakery rack with slanted slatted shelves and wicker baskets', 1.9, 24000),
    ('sm_trolley', 'push trolley: wire basket, folding child seat, handle bar, four swivel castors', 1.05, 30000),
    ('sm_trolley_bay', 'trolley shelter: curved roof on posts, two guide rails, a sign panel', 3.2, 20000),
    ('sm_aisle_sign', 'hanging aisle sign board on two chains, blank faces both sides for the aisle name', 1.6, 4000),
    ('sm_roll_cage', 'roll cage on castors for restocking, mesh sides, cardboard cases inside', 1.8, 20000),
    ('sm_stock_box', 'cardboard outer case, open top, flaps folded back', 0.45, 2000),
    ('sm_fascia', 'shop-front name board with a lit trough over it, blank face for the name', 9.0, 8000),
    ('sm_light_linear', 'long linear ceiling light on two hanging wires', 2.4, 3000),
    ('sm_basket_stand', 'stand for a stack of shop baskets with a little sign', 0.7, 6000),
    ('paper_bag', 'paper carrier bag with twisted paper handles (shopping is carried home in it)', 0.42, 4000),
]

# kitchen things for the new cooking (cat 'kitchen')
KITCHEN = [
    ('cook_roasting_tin', 'deep enamel roasting tin with folding handles and a rack', 0.46, 8000),
    ('cook_gravy_boat', 'gravy boat on its saucer, cream china', 0.22, 6000),
    ('cook_platter', 'large oval serving platter, cream with a holly-green rim', 0.48, 6000),
    ('cook_carving_set', 'carving knife and fork on a rest', 0.34, 6000),
    ('cook_baster', 'turkey baster: glass tube, red rubber bulb', 0.3, 3000),
    ('cook_jug', 'measuring jug, glass', 0.18, 4000),
    ('cracker', 'a Christmas cracker, red and gold, ready to pull', 0.32, 5000),
    ('paper_crown', 'tissue-paper crown from a cracker, worn on the head', 0.2, 2000),
    ('cracker_half', 'one torn half of a pulled cracker', 0.18, 3000),
]


def main():
    p = os.path.join(HERE, 'items.json')
    j = json.load(open(p, encoding='utf-8'))
    by = {i['id']: i for i in j['items']}
    sync = 'sizes' in sys.argv

    def add(iid, cat, text, size, faces, **extra):
        if iid not in by:
            by[iid] = dict(id=iid, cat=cat, p=text, size=size, faces=faces)
            j['items'].append(by[iid])
        by[iid].update(extra)
        if sync:
            m = os.path.join(HERE, '..', 'catalogue', 'final', cat, iid + '.json')
            if os.path.exists(m):
                by[iid]['size'] = round(max(json.load(open(m, encoding='utf-8'))['size']), 3)

    for g in G.GOODS:
        if g['pack'] == 'existing':
            continue
        faces = 3000 if g['pack'] in KIT else FACES.get(g['pack'], 6000)
        add('food_' + g['id'], 'food', g['p'], g['size'], faces)
    for iid, text, size, faces in FITTINGS:
        add(iid, 'street', text, size, faces)
    for iid, text, size, faces in KITCHEN:
        add(iid, 'kitchen', text, size, faces)
    with open(p, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(j, f, indent=1, ensure_ascii=False)

    # the game's list
    out = os.path.normpath(os.path.join(HERE, '..', '..', 'Game', 'Assets', 'Resources', 'Food'))
    os.makedirs(out, exist_ok=True)
    rows = []
    for g in G.GOODS:
        r = {k: g[k] for k in ('id', 'name', 'aisle', 'origin', 'kind', 'form', 'pack', 'price', 'uses', 'raw', 'cooked', 'seconds', 'flags')}
        if g['label']:
            r['native'] = g['label']['native']
            r['brand'] = g['label']['brand']
        rows.append(r)
    with open(os.path.join(out, 'goods.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump({'aisles': [{'id': a, 'name': n} for a, n in G.AISLES], 'goods': rows}, f, indent=1, ensure_ascii=False)
    print('ok', len(j['items']), 'items;', len(rows), 'goods')


if __name__ == '__main__':
    main()
