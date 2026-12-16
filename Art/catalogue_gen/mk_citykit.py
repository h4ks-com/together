"""Adds the city building kit (citykit.py) to items.json (category citykit) and writes the item scripts. Safe to run again.
  python mk_citykit.py [sizes]      sizes: take each longest side from what was built (final/citykit/<id>.json)."""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
STYLES = {'old': 'old town', 'deco': 'art deco beach hotel', 'canal': 'canal house', 'port': 'harbour warehouse', 'tall': 'centre tower'}
PARTS = [('g_door', 'ground floor wall with the front door', 2500, 4.0),
         ('g_shop', 'ground floor wall with a shopfront', 2500, 4.0),
         ('g_window', 'ground floor wall with a window', 1200, 4.0),
         ('u_window', 'upper floor wall with a window', 1200, 3.2),
         ('u_window2', 'upper floor wall, second window pattern', 1200, 3.2),
         ('u_balcony', 'upper floor wall with a balcony', 2500, 3.2),
         ('g_corner', 'outside corner, ground floor', 300, 4.0),
         ('u_corner', 'outside corner, upper floor', 300, 3.2),
         ('top', 'cornice, parapet or eaves (3 m)', 800, 3.0),
         ('top_corner', 'cornice, parapet or eaves round the corner', 800, 1.0),
         ('roof_a', 'on the roof (first)', 3000, 2.0),
         ('roof_b', 'on the roof (second)', 3000, 2.0)]


def ids(style=None):
    out = []
    for st in STYLES:
        if style and st != style:
            continue
        for part, text, faces, size in PARTS:
            iid = 'city_%s_%s' % (st, part)
            out.append((iid, '%s: %s' % (STYLES[st], text), faces, size))
            if not part.startswith('roof'):
                out.append((iid + '_far', '%s: %s (far)' % (STYLES[st], text), 60, size))
    return out


if __name__ == '__main__':
    p = os.path.join(HERE, 'items.json')
    j = json.load(open(p, encoding='utf-8'))
    by = {i['id']: i for i in j['items']}
    sync = 'sizes' in sys.argv
    d = os.path.join(HERE, 'items', 'citykit')
    os.makedirs(d, exist_ok=True)
    for iid, text, faces, size in ids():
        if iid not in by:
            by[iid] = dict(id=iid, cat='citykit', p=text, size=size, faces=faces)
            j['items'].append(by[iid])
        if sync:
            m = os.path.join(HERE, '..', 'catalogue', 'final', 'citykit', iid + '.json')
            if os.path.exists(m):
                by[iid]['size'] = round(max(json.load(open(m, encoding='utf-8'))['size']), 3)
        with open(os.path.join(d, iid + '.py'), 'w', encoding='utf-8', newline='\n') as f:
            f.write('import os, sys\nsys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), \'..\', \'..\'))\n'
                    'os.environ[\'KIT_NOSCALE\'] = \'1\'\nimport cat_kit as K\nimport citykit\ntk = K.start(%r)\ncitykit.build(%r)\nK.finish()\n' % (iid, iid))
    with open(p, 'w', encoding='utf-8', newline='\n') as f:
        json.dump(j, f, indent=1, ensure_ascii=False)
    print('ok', len(j['items']))
