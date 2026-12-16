"""Adds the flying things and pool fittings (flykit.py) to items.json and writes their item scripts. Only the ones flykit
already has a function for are added. Run it with Blender's python (it needs cat_kit); safe to run again.
Sizes are the longest side in metres; after a build run with `sizes` to take them from final/<cat>/<id>.json."""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import flykit
NEW = [
    ('fly', 'drone_body', 'camera drone body with folding arms and four motors, no propellers', 0.33, 6500),
    ('fly', 'drone_prop', 'one two-bladed drone propeller about its axis', 0.23, 1500),
    ('fly', 'drone_gimbal', 'drone camera ball, origin at its pivot', 0.05, 2000),
    ('fly', 'balloon_basket', 'hot-air balloon wicker basket with leather rim, gas bottles and uprights', 2.2, 14000),
    ('fly', 'balloon_burner', 'hot-air balloon burner frame with a double burner', 2.1, 6000),
    ('fly', 'balloon_envelope', 'hot-air balloon envelope with gores, mouth and ropes', 20.0, 9000),
    ('fly', 'balloon_envelope_far', 'far version of the balloon envelope', 20.0, 400),
    ('fly', 'balloon_pegs', 'balloon launch pad: round mat, pegs and coiled ropes', 5.0, 4000),
    ('pool', 'pool_ladder', 'chrome pool ladder that hooks over the edge', 1.9, 4000),
    ('pool', 'pool_board', 'springboard on its stand', 3.0, 4000),
    ('pool', 'pool_slide', 'curved pool slide with ladder', 4.0, 4000),
    ('pool', 'pool_light', 'underwater pool light, flat to a wall', 0.25, 2000),
    ('pool', 'pool_lounger', 'pool lounger with adjustable back', 2.0, 4000),
    ('pool', 'pool_ring', 'inflatable swim ring', 0.8, 3000),
    ('pool', 'pool_lilo', 'inflatable air mattress', 1.9, 3000),
    ('pool', 'pool_ball', 'beach ball', 0.4, 2000),
    ('pool', 'pool_steps', 'a flight of four broad pool steps going down', 2.0, 4000),
    ('pool', 'pool_shower', 'outdoor pool shower', 2.4, 4000),
    ('pool', 'pool_parasol', 'pool parasol on a weighted base', 2.6, 4000),
]
p = os.path.join(HERE, 'items.json')
j = json.load(open(p, encoding='utf-8'))
by = {i['id']: i for i in j['items']}
sync = 'sizes' in sys.argv
for cat, iid, text, size, faces in NEW:
    if not hasattr(flykit, iid):
        continue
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
                'import cat_kit as K\nimport flykit\ntk = K.start(%r)\nflykit.%s(tk)\nK.finish()\n' % (iid, iid))
with open(p, 'w', encoding='utf-8', newline='\n') as f:
    json.dump(j, f, indent=1, ensure_ascii=False)
print('ok', len(j['items']))
