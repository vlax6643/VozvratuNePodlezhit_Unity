"""
Векторный арт демо «Возврату не подлежит», нарисованный кодом (PIL).
Координаты фигур — в системе картинки товара 700×500 (как зоны признаков в items.json),
рисуется с суперсэмплингом и уменьшается для сглаживания.

Запуск:  python -I Tools/Art/draw_art.py [имя ...]      (без аргументов — всё)
Результат: Assets/Resources/Art/...
"""
import math
import os
import random
import sys

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
ART = os.path.join(ROOT, "Assets", "Resources", "Art")

# Палитра (theme.uss + тёплые тона стиля)
OUTLINE = (59, 42, 32, 255)       # --dark #3B2A20
CREAM = (251, 244, 234, 255)
LINING = (236, 222, 196, 255)
WHITE = (255, 253, 248, 255)


class Canvas:
    """Холст в «логических» координатах (w×h), внутри — суперсэмплинг ss."""

    def __init__(self, w, h, ss=4):
        self.w, self.h, self.ss = w, h, ss
        self.img = Image.new("RGBA", (w * ss, h * ss), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)

    def P(self, pts):
        return [(x * self.ss, y * self.ss) for x, y in pts]

    def poly(self, pts, fill, outline=OUTLINE, width=3.0):
        self.d.polygon(self.P(pts), fill=fill)
        if outline is not None and width > 0:
            self.line(list(pts) + [pts[0]], outline, width)

    def line(self, pts, color=OUTLINE, width=3.0):
        w = max(1, int(width * self.ss))
        sp = self.P(pts)
        self.d.line(sp, fill=color, width=w, joint="curve")
        r = w / 2
        for x, y in sp:  # скруглённые концы и стыки
            self.d.ellipse((x - r, y - r, x + r, y + r), fill=color)

    def ellipse(self, box, fill, outline=OUTLINE, width=3.0):
        x0, y0, x1, y1 = (v * self.ss for v in box)
        self.d.ellipse((x0, y0, x1, y1), fill=fill,
                       outline=outline if width > 0 else None, width=int(width * self.ss))

    def rrect(self, box, r, fill, outline=OUTLINE, width=3.0):
        x0, y0, x1, y1 = (v * self.ss for v in box)
        self.d.rounded_rectangle((x0, y0, x1, y1), radius=r * self.ss, fill=fill,
                                 outline=outline if width > 0 else None, width=int(width * self.ss))

    def save(self, rel, out_w=None, out_h=None):
        out_w = out_w or self.w * 2
        out_h = out_h or self.h * 2
        img = self.img.resize((out_w, out_h), Image.LANCZOS)
        path = os.path.join(ART, rel + ".png")
        os.makedirs(os.path.dirname(path), exist_ok=True)
        img.save(path)
        print("saved", os.path.relpath(path, ROOT), img.size)


def bezier(p0, p1, p2, n=16):
    return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * p1[0] + t * t * p2[0],
             (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * p1[1] + t * t * p2[1])
            for t in (i / n for i in range(n + 1))]


def mirror(pts, cx=350):
    return [(2 * cx - x, y) for x, y in pts]


def soft_shadow(cv, box, alpha=60):
    """Мягкая тень под предметом на стойке."""
    sh = Image.new("RGBA", cv.img.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(sh)
    x0, y0, x1, y1 = (v * cv.ss for v in box)
    d.ellipse((x0, y0, x1, y1), fill=(90, 60, 40, alpha))
    sh = sh.filter(ImageFilter.GaussianBlur(8 * cv.ss))
    cv.img.alpha_composite(sh)


# ============================================================
# Куртка демисезонная (I04) — брак: разошедшийся шов на левом рукаве,
# зона признака [70, 170, 150, 170] в координатах 700×500.
# ============================================================
def jacket():
    cv = Canvas(700, 500)
    BASE = (110, 116, 72, 255)    # олива
    SHADE = (90, 95, 58, 255)
    LIGHT = (134, 140, 92, 255)
    TRIM = (74, 78, 48, 255)

    soft_shadow(cv, (150, 440, 550, 490))

    # рукава (рисуются под корпусом)
    left_sleeve = [(276, 96), (196, 112), (146, 150), (118, 210), (100, 300), (92, 372),
                   (150, 380), (162, 300), (186, 222), (226, 190), (256, 196)]
    for sl in (left_sleeve, mirror(left_sleeve)):
        cv.poly(sl, BASE)
    # тени на рукавах (внутренняя сторона)
    cv.poly([(226, 176), (186, 222), (162, 300), (150, 380), (138, 379), (150, 300), (176, 214), (214, 172)], SHADE, None)
    cv.poly(mirror([(226, 176), (186, 222), (162, 300), (150, 380), (138, 379), (150, 300), (176, 214), (214, 172)]), SHADE, None)
    # блик сверху рукава
    cv.poly([(250, 102), (200, 118), (156, 152), (166, 156), (206, 126), (252, 112)], LIGHT, None)
    cv.poly(mirror([(250, 102), (200, 118), (156, 152), (166, 156), (206, 126), (252, 112)]), LIGHT, None)
    # манжеты
    cuff = [(92, 360), (153, 367), (150, 396), (88, 390)]
    for c in (cuff, mirror(cuff)):
        cv.poly(c, TRIM)
        for i in range(1, 4):  # резинка
            t = i / 4
            x0 = 92 + (153 - 92) * t
            x1 = 88 + (150 - 88) * t
            cv.line([(x0, 363 + 4 * t), (x1, 391 + 3 * t)], (60, 64, 38, 255), 1.5)

    # ---- брак: разошедшийся шов по внешней стороне левого рукава ----
    # узкая щель с подкладкой и рваными нитками (заметно, но не кричит)
    gap = [(128, 232), (121, 262), (115, 298), (121, 300), (127, 264), (134, 234)]
    cv.poly(gap, LINING, OUTLINE, 1.6)
    rnd = random.Random(4)
    for y in range(238, 298, 9):
        x = 128 - (y - 232) * 0.22
        cv.line([(x - 5, y), (x + 1 + rnd.uniform(-1, 1), y + 3)], (230, 220, 200, 255), 1.2)
        cv.line([(x + 9, y + 1), (x + 4, y + 4 + rnd.uniform(-1, 1))], (230, 220, 200, 255), 1.2)
    # шов рукава выше и ниже разрыва — пунктир строчки
    for (a, b) in (((146, 152), (130, 226)), ((114, 306), (100, 360))):
        n = 7
        for i in range(n):
            t0, t1 = i / n, (i + 0.55) / n
            cv.line([(a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0),
                     (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)], SHADE, 1.4)

    # корпус
    body = [(262, 92), (438, 92), (462, 180), (470, 300), (474, 440), (226, 440), (230, 300), (238, 180)]
    cv.poly(body, BASE)
    cv.poly([(350, 120), (438, 92), (462, 180), (470, 300), (474, 440), (350, 440)], SHADE, None)  # правая половина в тени
    cv.line(body + [body[0]], OUTLINE, 3)
    # подол
    cv.poly([(226, 416), (474, 416), (474, 446), (226, 446)], TRIM)
    # молния
    cv.line([(350, 128), (350, 446)], (60, 50, 40, 255), 3.2)
    for y in range(140, 440, 9):
        cv.line([(346, y), (354, y)], (150, 140, 120, 255), 1.2)
    cv.rrect((343, 150, 357, 176), 3, (200, 190, 170, 255), OUTLINE, 1.5)
    # карманы с клапанами
    for pts in ([(262, 300), (322, 290), (326, 316), (266, 326)],):
        cv.poly(pts, TRIM)
        cv.poly(mirror(pts), TRIM)
        cv.line([(270, 308), (318, 300)], (60, 64, 38, 255), 1.2)
        cv.line(mirror([(270, 308), (318, 300)]), (60, 64, 38, 255), 1.2)
    # воротник-стойка
    collar = [(276, 74), (350, 92), (424, 74), (438, 100), (414, 124), (350, 136), (286, 124), (262, 100)]
    cv.poly(collar, BASE)
    cv.poly([(350, 92), (424, 74), (438, 100), (414, 124), (350, 136)], SHADE, None)
    cv.line(collar + [collar[0]], OUTLINE, 3)
    cv.poly([(296, 92), (350, 106), (404, 92), (412, 104), (350, 120), (288, 104)], LINING, OUTLINE, 2)
    # бирка-петелька на воротнике (целая)
    cv.rrect((341, 100, 359, 114), 2, WHITE, OUTLINE, 1.2)

    cv.save("Items/jacket", 1400, 1000)


# ============================================================
# Пакеты в ячейке склада (свои и чужие выглядят почти одинаково)
# ============================================================
def qr_label(cv, x, y, s, seed):
    cv.rrect((x, y, x + s, y + s * 0.78), 4, WHITE, (200, 190, 175, 255), 1.5)
    q = s * 0.5
    qx, qy = x + s * 0.08, y + s * 0.12
    cell = q / 9
    rnd = random.Random(seed)
    dark = (43, 33, 27, 255)
    for i in range(9):
        for j in range(9):
            finder = (i < 3 and j < 3) or (i > 5 and j < 3) or (i < 3 and j > 5)
            if finder:
                continue
            if rnd.random() < 0.45:
                cv.d.rectangle(((qx + i * cell) * cv.ss, (qy + j * cell) * cv.ss,
                                (qx + (i + 1) * cell) * cv.ss - 1, (qy + (j + 1) * cell) * cv.ss - 1), fill=dark)
    for (fi, fj) in ((0, 0), (6, 0), (0, 6)):
        fx, fy = qx + fi * cell, qy + fj * cell
        cv.d.rectangle((fx * cv.ss, fy * cv.ss, (fx + 3 * cell) * cv.ss, (fy + 3 * cell) * cv.ss), fill=dark)
        cv.d.rectangle(((fx + cell * 0.6) * cv.ss, (fy + cell * 0.6) * cv.ss,
                        (fx + cell * 2.4) * cv.ss, (fy + cell * 2.4) * cv.ss), fill=WHITE)
        cv.d.rectangle(((fx + cell * 1.1) * cv.ss, (fy + cell * 1.1) * cv.ss,
                        (fx + cell * 1.9) * cv.ss, (fy + cell * 1.9) * cv.ss), fill=dark)
    # строки «текста» справа от кода
    for k in range(4):
        ly = y + s * 0.16 + k * s * 0.12
        cv.line([(x + s * 0.64, ly), (x + s * (0.9 - 0.06 * (k % 2)), ly)], (170, 160, 150, 255), 1.6)


def mailer(name, base, shade, light, seed):
    cv = Canvas(400, 250)
    soft_shadow(cv, (40, 205, 360, 245), 50)
    # корпус пакета: чуть неровный край
    body = [(46, 52), (120, 46), (210, 50), (300, 45), (356, 52), (362, 140), (358, 214), (250, 220), (150, 216), (42, 220), (38, 140)]
    cv.poly(body, base)
    # заломы
    cv.poly([(250, 52), (300, 45), (356, 52), (360, 110), (320, 90), (276, 70)], light, None)
    cv.poly([(42, 160), (110, 190), (160, 216), (42, 220)], shade, None)
    cv.line([(70, 120), (120, 150), (150, 200)], shade, 1.6)
    cv.line([(300, 150), (330, 190)], shade, 1.6)
    cv.line(body + [body[0]], OUTLINE, 3)
    # клеевой клапан сверху
    cv.poly([(46, 52), (356, 52), (352, 74), (50, 74)], shade, OUTLINE, 2)
    cv.line([(60, 63), (340, 63)], light, 1.2)
    qr_label(cv, 196, 100, 120, seed)
    cv.save(name, 800, 500)


def bags():
    mailer("Items/bag_grey", (179, 176, 172, 255), (152, 149, 145, 255), (204, 201, 197, 255), 11)
    mailer("Items/bag_beige", (216, 195, 160, 255), (190, 168, 132, 255), (232, 214, 184, 255), 23)


JOBS = {"jacket": jacket, "bags": bags}

if __name__ == "__main__":
    names = sys.argv[1:] or list(JOBS)
    for n in names:
        JOBS[n]()
