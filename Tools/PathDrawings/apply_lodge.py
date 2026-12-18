"""Writes the graph that trace.py made into the defaults of LodgePathDefaults (BeaverPaths.cs) and into Assets/_Game/Data/GameBalance.asset (lodgePaths).
Usage: python apply_lodge.py graph.json
The doors and work points of the places are not nodes of the data (the game builds them); the pieces door:X - work:X of the burrows are added here (a beaver steps out of its own door)."""
import json, re, sys
g = json.load(open(sys.argv[1]))
# The node where a builder of burrow 1 itself starts ("gate" of the data): the busiest crossing near this place (fractions of the screen).
GATE_AT = (0.4757, 0.8253)
plain = [n for n in g['nodes'] if ':' not in n['id']]
gate = min(plain, key=lambda n: (n['frac'][0] - GATE_AT[0]) ** 2 + (n['frac'][1] - GATE_AT[1]) ** 2)['id']
for n in g['nodes']:
    if n['id'] == gate: n['id'] = 'gate'
g['edges'] = [['gate' if x == gate else x for x in e] for e in g['edges']]
nodes = [n for n in g['nodes'] if ':' not in n['id']]
edges = [list(e) for e in g['edges']]
have = {tuple(sorted(e)) for e in edges}
for i in range(1, 6):
    e = tuple(sorted(('door:burrow%d' % i, 'work:burrow%d' % i)))
    if e not in have: edges.append(list(e))
edges.sort()
def cs_nodes():
    parts = ['new PathNode("%s", %sf, %sf)' % (n['id'], '%g' % n['frac'][0], '%g' % n['frac'][1]) for n in nodes]
    rows = [', '.join(parts[i:i + 3]) for i in range(0, len(parts), 3)]
    return 'public static PathNode[] Nodes() => new[]\n        {\n            ' + ',\n            '.join(rows) + '\n        };'
def cs_edges():
    parts = ['new PathEdge("%s", "%s")' % (e[0], e[1]) for e in edges]
    rows = [', '.join(parts[i:i + 3]) for i in range(0, len(parts), 3)]
    return 'public static PathEdge[] Edges() => new[]\n        {\n            ' + ',\n            '.join(rows) + '\n        };'
p = 'Assets/_Game/Scripts/BeaverPaths.cs'
s = open(p, encoding='utf-8', newline='').read()
a = s.index('class LodgePathDefaults')
na = s.index('public static PathNode[] Nodes() => new[]', a); nb = s.index('};', na) + 2
s = s[:na] + cs_nodes() + s[nb:]
ea = s.index('public static PathEdge[] Edges() => new[]', na); eb = s.index('};', ea) + 2
s = s[:ea] + cs_edges() + s[eb:]
open(p, 'w', encoding='utf-8', newline='\n').write(s)
print(len(nodes), 'nodes', len(edges), 'edges')
