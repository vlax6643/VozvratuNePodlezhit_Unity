"""Вырезка персонажа по его тёмному контуру (мультяшный стиль с обводкой).
Фон = всё, что связано с краем кадра, не пересекая тёмную обводку. Затем берётся кусок, где лицо.
python -I Tools/Art/cutout_outline.py <вход> <выход.png> face_x face_y cut_y [dark=70] [gap=2] [bg:x0,y0,x1,y1 ...]
"""
import sys
import cv2
import numpy as np
from PIL import Image

src, dst = sys.argv[1], sys.argv[2]
fx, fy, cut_y = int(sys.argv[3]), int(sys.argv[4]), int(sys.argv[5])
rest = sys.argv[6:]
nums = [a for a in rest if ":" not in a]
dark_thr = int(nums[0]) if len(nums) > 0 else 70
gap = int(nums[1]) if len(nums) > 1 else 2
bg_rects = [tuple(map(int, a.split(":")[1].split(","))) for a in rest if a.startswith("bg:")]
# open:x0,y0,x1,y1 — в этой полосе сильнее срезать тонкие линии чужих предметов (полки, края коробок)
seeds = [tuple(map(int, a.split(":")[1].split(","))) for a in rest if a.startswith("seed:")]  # seed:x,y — замкнутый кусок фона
open_rects = [tuple(map(int, a.split(":")[1].split(","))) for a in rest if a.startswith("open:")]

rgb = np.array(Image.open(src).convert("RGB"))
h, w = rgb.shape[:2]
gray = cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY)
dark = (gray < dark_thr).astype(np.uint8)
dark[cut_y:cut_y + 3, :] = 1                      # линия стойки — тоже стенка
walls = cv2.dilate(dark, np.ones((2 * gap + 1, 2 * gap + 1), np.uint8))  # закрыть мелкие разрывы обводки
free = (walls == 0).astype(np.uint8)
for x0, y0, x1, y1 in bg_rects:
    free[y0:y1, x0:x1] = 1                        # подсказка: здесь точно фон (пробиваем «стенки»)

n, lab = cv2.connectedComponents(free, connectivity=4)
border = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
for x0, y0, x1, y1 in bg_rects:
    border |= set(np.unique(lab[y0:y1, x0:x1])) - {0}
for sx, sy in seeds:
    if lab[sy, sx] > 0: border.add(lab[sy, sx])
bg = np.isin(lab, list(border))
bg[cut_y:, :] = True
fg = (~bg).astype(np.uint8)

# кусок, в котором лицо
n2, lab2 = cv2.connectedComponents(fg, connectivity=8)
fg = (lab2 == lab2[fy, fx]).astype(np.uint8)
# убрать тонкие хвосты чужой обводки и вернуть толщину стенок
fg = cv2.morphologyEx(fg, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
for x0, y0, x1, y1 in open_rects:
    fg[y0:y1, x0:x1] = cv2.morphologyEx(np.ascontiguousarray(fg[y0:y1, x0:x1]), cv2.MORPH_OPEN, np.ones((13, 13), np.uint8))
n3, lab3 = cv2.connectedComponents(fg, connectivity=8)
fg = (lab3 == lab3[fy, fx]).astype(np.uint8)
fg = cv2.erode(fg, np.ones((3, 3), np.uint8))     # срезать светлую кайму фона по краю обводки
alpha = (fg * 255).astype(np.uint8)
alpha = cv2.GaussianBlur(alpha, (3, 3), 0)
alpha[cut_y:, :] = 0
for x0, y0, x1, y1 in bg_rects:
    alpha[y0:y1, x0:x1] = 0                       # остатки чужой обводки внутри подсказок

rgba = np.dstack([rgb, alpha])
ys, xs = np.where(alpha > 0)
rgba = rgba[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
Image.fromarray(rgba).save(dst)
print("saved", dst, rgba.shape[1], "x", rgba.shape[0])
