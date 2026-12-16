"""Adds the city's things (citythings.py) to items.json and writes their three-line item scripts. Safe to run again.
Sizes are the longest side in metres; run with `sizes` to take them from what was built (final/city/<id>.json).
Only ids given as arguments (or all, if none) are written; items.json is re-read just before it is written."""
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
# id, text, size, faces, far (needs a _far item: taller than 2.5 m)
NEW = [
    ('city_tram', 'vintage-modern two-car tram, hollow, with benches, poles, doorways and a driver\'s stand at each end', 14.3, 12000, 1),
    ('city_canalboat', 'long open canal passenger launch with awning and benches', 9.2, 14000, 0),
    ('city_rowboat', 'wooden rowing boat with thwarts', 3.4, 8000, 0),
    ('city_oar', 'wooden oar', 2.9, 1500, 0),
    ('city_cablecar', 'hanging cable car cabin with benches, big windows and doorways', 3.9, 14000, 1),
    ('city_pylon', 'cable car pylon with pulley arms', 12.0, 8000, 1),
    ('city_cable_station', 'cable car station with a vaulted roof, bullwheel, platform and benches', 12.8, 24000, 1),
    ('city_tram_stop', 'tram stop shelter with seats and a lamp', 4.0, 6000, 1),
    ('city_landing', 'wooden boat landing', 6.0, 8000, 0),
    ('city_lighthouse', 'striped lighthouse with lantern gallery', 24.0, 18000, 1),
    ('city_palm_a', 'tall coconut palm', 9.0, 2500, 1),
    ('city_palm_b', 'fan palm', 6.0, 3000, 1),
    ('city_pine', 'umbrella pine', 9.0, 3000, 1),
    ('city_cypress', 'tall slim cypress', 10.0, 3000, 1),
    ('city_lamp_prom', 'promenade lamp', 4.2, 3000, 1),
    ('city_lamp_old', 'old lantern on a short post', 2.4, 3000, 0),
    ('city_railing', 'three metres of promenade balustrade', 3.0, 3000, 0),
    ('city_fountain', 'tiered stone fountain', 3.2, 6000, 1),
    ('city_kiosk', 'small round kiosk', 3.0, 8000, 1),
    ('city_stall', 'market stall with striped awning', 2.6, 6000, 0),
    ('city_cafe_set', 'cafe table, two chairs and a parasol', 2.6, 5000, 1),
    ('city_parasol_beach', 'beach parasol with two loungers', 2.8, 5000, 1),
    ('city_lifeguard', 'pastel beach lifeguard hut on stilts', 3.6, 8000, 1),
    ('city_bench_prom', 'promenade bench', 1.9, 3000, 0),
    ('city_planter', 'stone planter with flowers', 1.2, 3000, 0),
    ('city_crane', 'old harbour crane', 9.0, 12000, 1),
    ('city_crates', 'stack of harbour crates', 1.8, 4000, 0),
    ('city_bollard', 'mooring bollard', 0.6, 1500, 0),
    ('city_statue', 'statue on a stone plinth', 4.5, 8000, 1),
    ('city_footbridge_span', 'six metres of white footbridge deck with railings', 6.0, 8000, 0),
    ('city_bridge_arch', 'stone arch bridge over an eight metre canal', 10.0, 15000, 1),
    ('city_ferris', 'ferris wheel stand', 30.0, 15000, 1),
    ('city_ferris_wheel', 'ferris wheel rim and spokes', 28.0, 15000, 1),
    ('city_ferris_cabin', 'ferris wheel hanging cabin', 2.2, 4000, 0),
]
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
only = [a for a in ARGS if a != 'sizes']
sync = 'sizes' in ARGS
p = os.path.join(HERE, 'items.json')
j = json.load(open(p, encoding='utf-8'))
by = {i['id']: i for i in j['items']}
d = os.path.join(HERE, 'items', 'city')
os.makedirs(d, exist_ok=True)
for iid, text, size, faces, far in NEW:
    if only and iid not in only:
        continue
    for k, t, f in ((iid, text, faces), (iid + '_far', text + ' (far version)', 150)) if far else ((iid, text, faces),):
        if k not in by:
            by[k] = dict(id=k, cat='city', p=t, size=size, faces=f)
            j['items'].append(by[k])
        if sync:
            m = os.path.join(HERE, '..', 'catalogue', 'final', 'city', k + '.json')
            if os.path.exists(m):
                by[k]['size'] = round(max(json.load(open(m, encoding='utf-8'))['size']), 3)
        fn = k if not k.endswith('_far') else k
        with open(os.path.join(d, k + '.py'), 'w', encoding='utf-8', newline='\n') as f:
            f.write('import os, sys\nsys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), \'..\', \'..\'))\n'
                    'import cat_kit as K\nimport citythings\ntk = K.start(%r)\ncitythings.%s(tk)\nK.finish()\n' % (k, k))
with open(p, 'w', encoding='utf-8', newline='\n') as f:
    json.dump(j, f, indent=1, ensure_ascii=False)
print('ok', len(j['items']))
