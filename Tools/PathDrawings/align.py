"""Finds where the game picture sits inside a Unity Game-window screenshot (drawing) by matching a reference screenshot of the game.
Usage: python align.py drawing.png reference_screenshot.png
Prints x0 y0 width height of the game picture in the drawing and the matching error."""
import sys
import numpy as np
from PIL import Image
from skimage.feature import match_template

def gray(im): return np.asarray(im.convert('L'), dtype=np.float32)

def align(drawing, ref):
    d = Image.open(drawing).convert('RGB')
    r = Image.open(ref).convert('RGB')
    dg = gray(d)
    best = None
    for w in range(1398, 1414):
        h = round(w * r.size[1] / r.size[0])
        rs = r.resize((w, h), Image.LANCZOS)
        # the middle part of the reference (no UI at the edges) is matched in the drawing
        crop = gray(rs)[h // 6:h * 5 // 6, w // 6:w * 5 // 6]
        res = match_template(dg, crop)
        y, x = np.unravel_index(np.argmax(res), res.shape)
        score = res[y, x]
        if best is None or score > best[0]:
            best = (score, w, h, x - w // 6, y - h // 6)
    return best

if __name__ == '__main__':
    score, w, h, x0, y0 = align(sys.argv[1], sys.argv[2])
    print('score %.4f' % score, 'x0', x0, 'y0', y0, 'width', w, 'height', h)
