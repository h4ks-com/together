"""Prints the measured table of built citykit parts (markdown):  blender -b --factory-startup -P citykit_table.py"""
import json, os
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'catalogue', 'final', 'citykit')
print('| id | size x, y, z (m) | tris | materials |\n|---|---|---|---|')
for f in sorted(os.listdir(D)):
    if f.endswith('.json'):
        m = json.load(open(os.path.join(D, f), encoding='utf-8'))
        print('| %s | %s | %d | %s |' % (m['id'], ', '.join('%.2f' % s for s in m['size']), m['tris'], ' '.join(sorted(m['materials']))))
