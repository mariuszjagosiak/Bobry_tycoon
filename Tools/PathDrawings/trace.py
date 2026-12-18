"""Reads the green tracks of a drawing (Unity Game-window screenshot) and turns them into a path graph in fractions of the game screen.

Usage: python trace.py drawing.png --rect x0 y0 width height [--canvas-aspect 1.7778] [--out graph.json] [--debug debug.png]
  rect   = the part of the drawing that is the game picture (python align.py finds it).
  The canvas of the Great Lodge screen is 16:9 and centred in that picture; fractions are of that canvas (x from the left, y from the TOP).
Steps: mask of the green pixels (colour tolerance) -> thin line (skeleton) -> nodes at crossings and ends -> pieces traced between nodes
-> simplified polylines (Douglas-Peucker) -> graph {nodes, edges, polylines}.
"""
import argparse, json, math
import numpy as np
from PIL import Image
from scipy import ndimage
from skimage.morphology import skeletonize
from skimage.measure import approximate_polygon

GREEN = np.array([130, 220, 60])

def green_mask(rgb, tol):
    d = np.abs(rgb.astype(int) - GREEN).sum(axis=2)
    m = d < tol
    # keep only the parts that are thin lines in size and big enough (the moss of the background is not a long line)
    lab, n = ndimage.label(m, structure=np.ones((3, 3)))
    sizes = ndimage.sum(m, lab, range(1, n + 1))
    keep = np.zeros(n + 1, bool)
    keep[1:] = sizes >= 60
    return keep[lab]

NB = [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)]

def neighbours(sk, y, x):
    h, w = sk.shape
    return [(y + dy, x + dx) for dy, dx in NB if 0 <= y + dy < h and 0 <= x + dx < w and sk[y + dy, x + dx]]

def trace(sk, merge_radius):
    ys, xs = np.nonzero(sk)
    deg = {}
    for y, x in zip(ys, xs): deg[(y, x)] = len(neighbours(sk, y, x))
    special = {p for p, d in deg.items() if d != 2}
    # junction pixels next to each other are one node
    sp = np.zeros_like(sk)
    for y, x in special: sp[y, x] = True
    sp = ndimage.binary_dilation(sp, iterations=max(1, int(merge_radius)))
    lab, n = ndimage.label(sp & sk | ndimage.binary_dilation(sp) & sk & False, structure=np.ones((3, 3)))
    lab, n = ndimage.label(sp, structure=np.ones((3, 3)))
    nodes = []
    for i in range(1, n + 1):
        yy, xx = np.nonzero((lab == i) & sk)
        if len(yy) == 0: continue
        nodes.append((float(xx.mean()), float(yy.mean())))
    nodeof = {}
    for y, x in zip(*np.nonzero(sk)):
        if sp[y, x]: nodeof[(y, x)] = lab[y, x] - 1
    # numbering must follow `nodes` (labels without skeleton pixels were skipped)
    remap, k = {}, 0
    for i in range(1, n + 1):
        if ((lab == i) & sk).any(): remap[i - 1] = k; k += 1
    nodeof = {p: remap[v] for p, v in nodeof.items() if v in remap}
    seen = set()
    pieces = []
    for p, a in list(nodeof.items()):
        for q in neighbours(sk, *p):
            if q in nodeof or (p, q) in seen: continue
            path = [p, q]; seen.add((p, q))
            prev, cur = p, q
            while cur not in nodeof:
                nxt = [r for r in neighbours(sk, *cur) if r != prev and r not in path[-3:]]
                if not nxt: break
                prev, cur = cur, nxt[0]
                path.append(cur)
            if cur in nodeof:
                seen.add((cur, prev))
                pieces.append((a, nodeof[cur], [(c[1], c[0]) for c in path]))
    return nodes, pieces

def dist(a, b): return math.hypot(a[0] - b[0], a[1] - b[1])

def project(p, a, b):
    """Nearest point of the piece a-b to p: (point, distance, t)."""
    dx, dy = b[0] - a[0], b[1] - a[1]
    l2 = dx * dx + dy * dy
    t = 0.0 if l2 == 0 else max(0.0, min(1.0, ((p[0] - a[0]) * dx + (p[1] - a[1]) * dy) / l2))
    q = (a[0] + dx * t, a[1] + dy * t)
    return q, dist(p, q), t

class G:
    """Graph in pixels of the drawing: nodes id -> (x, y), edges set of frozenset pairs."""
    def __init__(self): self.pos = {}; self.edges = set(); self.n = 0
    def add(self, p, name=None):
        name = name or 'p%d' % self.n; self.n += 1; self.pos[name] = tuple(p); return name
    def link(self, a, b):
        if a != b: self.edges.add(frozenset((a, b)))
    def deg(self, a): return sum(1 for e in self.edges if a in e)
    def merge(self, keep, drop):
        """The node `drop` becomes `keep` (the position of keep stays)."""
        new = set()
        for e in self.edges:
            e2 = frozenset(keep if x == drop else x for x in e)
            if len(e2) == 2: new.add(e2)
        self.edges = new; del self.pos[drop]
    def split(self, a, b, point, name=None):
        """Insert a node in the piece a-b."""
        self.edges.discard(frozenset((a, b)))
        m = self.add(point, name); self.link(a, m); self.link(m, b); return m

def build(nodes, pieces, simplify):
    g = G(); ids = {}
    for i, p in enumerate(nodes): ids[i] = g.add(p)
    for u, v, pts in pieces:
        if u == v: continue
        poly = approximate_polygon(np.array(pts, float), simplify)
        chain = [ids[u]] + [g.add(q) for q in poly[1:-1]] + [ids[v]]
        for a, b in zip(chain, chain[1:]): g.link(a, b)
    # the same two nodes joined twice by a piece (a double trace of the skeleton) once
    return g

def near_track(g, a, px):
    """True if another node (not joined to a) or a piece (not touching a) is within px of node a."""
    for b in g.pos:
        if b != a and g.deg(b) > 0 and frozenset((a, b)) not in g.edges and dist(g.pos[a], g.pos[b]) <= px: return True
    for e in g.edges:
        if a in e: continue
        u, v = tuple(e)
        if project(g.pos[a], g.pos[u], g.pos[v])[1] <= px: return True
    return False

def snap_targets(g, targets, radius, report):
    """Ends of the tracks go to the nearest door/work point within radius (px); a target that a track passes goes onto the track."""
    used = set()
    for a in sorted(g.pos, key=lambda k: k):
        if a not in g.pos or g.deg(a) != 1: continue
        best = min(targets.items(), key=lambda kv: dist(kv[1], g.pos[a]))
        # An end next to another track is a pencil lift, not the end at a building: a work point does not take it (a door does).
        if best[0].startswith('work:') and near_track(g, a, 15.0):
            report.append('end %s (%.0f,%.0f) is next to another track: left to the gap closing' % (a, g.pos[a][0], g.pos[a][1]))
            continue
        if dist(best[1], g.pos[a]) <= radius:
            tid = best[0]
            report.append('end %s (%.0f,%.0f) -> %s %.1f px' % (a, g.pos[a][0], g.pos[a][1], tid, dist(best[1], g.pos[a])))
            if tid in g.pos: g.merge(tid, a)
            else:
                g.pos[tid] = best[1]; g.merge(tid, a)
            used.add(tid)
        else:
            report.append('end %s (%.0f,%.0f) not near any door or work point (nearest %s %.0f px)' % (a, g.pos[a][0], g.pos[a][1], best[0], dist(best[1], g.pos[a])))
    # a target that a track passes close by (not an end): the track goes through it
    for tid, tp in targets.items():
        if tid in used or tid in g.pos and g.deg(tid) > 0: continue
        best = None
        for e in g.edges:
            a, b = tuple(e)
            q, d, t = project(tp, g.pos[a], g.pos[b])
            if best is None or d < best[0]: best = (d, a, b)
        if best and best[0] <= radius * 0.35:
            g.pos[tid] = tp
            g.edges.discard(frozenset((best[1], best[2]))); g.link(best[1], tid); g.link(tid, best[2])
            report.append('track passes %s at %.1f px: made a node there' % (tid, best[0]))
            used.add(tid)
    return used

def close_gaps(g, gap, report):
    """Ends of tracks that stop just short of another track (the pencil lifted): joined to the nearest node or piece within gap px."""
    again = True
    while again:
        again = False
        for a in sorted(g.pos):
            if a not in g.pos or g.deg(a) != 1 or ':' in a: continue
            others = [(dist(g.pos[a], g.pos[b]), b) for b in g.pos if b != a and (g.deg(b) > 0)]
            nb = [o for o in others if o[0] <= gap]
            nb.sort()
            if nb and (a, nb[0][1]) and frozenset((a, nb[0][1])) not in g.edges:
                # not the other end of the same short spur
                b = nb[0][1]
                report.append('gap: %s (%.0f,%.0f) joined to node %s %.1f px' % (a, g.pos[a][0], g.pos[a][1], b, nb[0][0]))
                g.merge(b, a); again = True; break
            best = None
            for e in g.edges:
                u, v = tuple(e)
                if a in e: continue
                q, d, t = project(g.pos[a], g.pos[u], g.pos[v])
                if 0.02 < t < 0.98 and (best is None or d < best[0]): best = (d, u, v, q)
            if best and best[0] <= gap:
                report.append('gap: %s (%.0f,%.0f) joined to the piece %s-%s %.1f px' % (a, g.pos[a][0], g.pos[a][1], best[1], best[2], best[0]))
                m = g.split(best[1], best[2], best[3]); g.merge(m, a); again = True; break

def merge_close(g, dist_px, report):
    """Junction nodes that are very close are one node."""
    again = True
    while again:
        again = False
        names = sorted(g.pos)
        for i, a in enumerate(names):
            for b in names[i + 1:]:
                if ':' in a and ':' in b: continue
                if dist(g.pos[a], g.pos[b]) < dist_px and (g.deg(a) != 2 or g.deg(b) != 2 or frozenset((a, b)) in g.edges):
                    keep, drop = (a, b) if ':' in a or ':' not in b else (b, a)
                    report.append('merged %s into %s (%.1f px)' % (drop, keep, dist(g.pos[a], g.pos[b])))
                    g.merge(keep, drop); again = True; break
            if again: break

def straighten(g, tol, report):
    """A node that joins exactly two pieces and lies within tol px of the straight line between its neighbours is dropped (a wobble of the hand)."""
    again = True
    while again:
        again = False
        for a in sorted(g.pos):
            if ':' in a or g.deg(a) != 2: continue
            u, v = [x for e in g.edges if a in e for x in e if x != a]
            if u == v or frozenset((u, v)) in g.edges: continue
            d = project(g.pos[a], g.pos[u], g.pos[v])[1]
            if d <= tol:
                report.append('straightened: dropped %s (%.1f px from the line %s-%s)' % (a, d, u, v))
                g.edges.discard(frozenset((a, u))); g.edges.discard(frozenset((a, v))); del g.pos[a]; g.link(u, v); again = True; break

def components(g):
    seen, comps = set(), []
    for a in g.pos:
        if a in seen: continue
        comp, stack = set(), [a]
        while stack:
            x = stack.pop()
            if x in comp: continue
            comp.add(x)
            for e in g.edges:
                if x in e: stack.extend(y for y in e if y not in comp)
        seen |= comp; comps.append(comp)
    return comps

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('drawing'); ap.add_argument('--rect', nargs=4, type=float, required=True)
    ap.add_argument('--aspect', type=float, default=16 / 9)
    ap.add_argument('--tol', type=int, default=90); ap.add_argument('--simplify', type=float, default=3.0)
    ap.add_argument('--merge', type=float, default=6.0, help='crossings closer than this many pixels are one node')
    ap.add_argument('--straight', type=float, default=8.0, help='a node on a straight run within this many px of the line is dropped')
    ap.add_argument('--targets', help='json {"door:x": [fx, fy], "work:x": [fx, fy]} in fractions of the canvas')
    ap.add_argument('--snap', type=float, default=70.0, help='radius for the doors and work points, in canvas units (1920 x 1080)')
    ap.add_argument('--gap', type=float, default=22.0, help='tracks that stop this many drawing pixels short of another track are joined')
    ap.add_argument('--out', default='graph.json'); ap.add_argument('--debug'); ap.add_argument('--report')
    a = ap.parse_args()
    rgb = np.asarray(Image.open(a.drawing).convert('RGB'))
    x0, y0, w, h = a.rect
    cw = h * a.aspect; cx0 = x0 + (w - cw) / 2
    k = cw / 1920.0  # drawing pixels per canvas unit
    mask = green_mask(rgb, a.tol)
    mask[:int(y0)] = False; mask[int(y0 + h):] = False; mask[:, :int(cx0)] = False; mask[:, int(cx0 + cw):] = False
    sk = skeletonize(ndimage.binary_closing(mask, iterations=1))
    nodes, pieces = trace(sk, a.merge / 2)
    g = build(nodes, pieces, a.simplify)
    report = ['green pixels %d, skeleton %d, traced nodes %d, pieces %d' % (mask.sum(), sk.sum(), len(nodes), len(pieces))]
    targets = {}
    if a.targets:
        for tid, (fx, fy) in json.load(open(a.targets)).items(): targets[tid] = (cx0 + fx * cw, y0 + fy * h)
    used = snap_targets(g, targets, a.snap * k, report) if targets else set()
    close_gaps(g, a.gap, report)
    merge_close(g, a.merge, report)
    straighten(g, a.straight, report)
    for tid in sorted(targets):
        if tid not in g.pos or g.deg(tid) == 0:
            if tid.startswith('work:') and 'door:' + tid[5:] in g.pos and g.deg('door:' + tid[5:]) > 0: continue
            report.append('MISSING: %s has no track' % tid)
    # How well the graph follows the drawn line: the distance of every pixel of the skeleton to the nearest piece of the graph (px of the drawing).
    segs = [(g.pos[x], g.pos[y]) for x, y in (tuple(e) for e in g.edges)]
    ys, xs = np.nonzero(sk)
    ds = np.array([min(project((float(x), float(y)), p, q)[1] for p, q in segs) for x, y in zip(xs, ys)]) if segs else np.array([0.0])
    report.append('fit to the drawing: mean %.1f px, 95%% %.1f px, worst %.1f px (drawing pixels; 1 drawing px = %.2f canvas units)' % (ds.mean(), np.percentile(ds, 95), ds.max(), 1 / k))
    comps = components(g)
    report.append('components: %d (sizes %s)' % (len(comps), ', '.join(str(len(c)) for c in comps)))
    names = {}
    for i, name in enumerate(sorted((n for n in g.pos if ':' not in n and g.deg(n) > 0), key=lambda n: (g.pos[n][1], g.pos[n][0]))): names[name] = 'p%d' % (i + 1)
    ren = lambda n: names.get(n, n)
    frac = lambda p: [round((p[0] - cx0) / cw, 4), round((p[1] - y0) / h, 4)]
    nodes_out = [{'id': ren(n), 'frac': frac(g.pos[n])} for n in sorted(g.pos, key=lambda n: ren(n)) if g.deg(n) > 0]
    edges_out = sorted([sorted(ren(x) for x in e) for e in g.edges])
    json.dump({'drawing': a.drawing, 'rect': a.rect, 'canvas': [cx0, y0, cw, h], 'nodes': nodes_out, 'edges': edges_out}, open(a.out, 'w'), indent=1)
    report.append('result: %d nodes, %d edges' % (len(nodes_out), len(edges_out)))
    print('\n'.join(report))
    if a.report: open(a.report, 'w', encoding='utf-8').write('\n'.join(report) + '\n')
    if a.debug:
        im = Image.fromarray(rgb).convert('RGB'); px = im.load(); W, H = im.size
        for e in g.edges:
            (ax, ay), (bx, by) = [g.pos[x] for x in e]
            for t in np.linspace(0, 1, int(max(abs(bx - ax), abs(by - ay)) + 2)):
                xx, yy = int(ax + (bx - ax) * t), int(ay + (by - ay) * t)
                if 0 <= xx < W and 0 <= yy < H: px[xx, yy] = (255, 0, 255)
        for n, p in g.pos.items():
            if g.deg(n) == 0: continue
            col = (0, 255, 255) if n.startswith('work:') else (60, 255, 60) if n.startswith('door:') else (255, 255, 0)
            for dx in range(-3, 4):
                for dy in range(-3, 4):
                    if 0 <= int(p[0]) + dx < W and 0 <= int(p[1]) + dy < H: px[int(p[0]) + dx, int(p[1]) + dy] = col
        im.save(a.debug)

if __name__ == '__main__':
    main()
