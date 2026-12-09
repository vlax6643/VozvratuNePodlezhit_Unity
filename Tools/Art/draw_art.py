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
    # строчка шва по внешней стороне рукава (сам разрыв — отдельный слой jacket_seam)
    for (a, b) in (((146, 152), (100, 360)),):
        n = 18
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


# ============================================================
# Общие помощники для остального арта
# ============================================================
from PIL import ImageChops, ImageFont

ACCENT = (238, 125, 43, 255)
ACCENT_D = (185, 85, 26, 255)
KRAFT = (205, 166, 116, 255)
KRAFT_D = (178, 138, 92, 255)
KRAFT_L = (224, 190, 142, 255)
FONT_BOLD = os.path.join(ROOT, "Assets", "Resources", "Fonts", "Rubik-Bold.ttf")


def rot(pts, ang, cx=0, cy=0, tx=0, ty=0):
    a = math.radians(ang)
    ca, sa = math.cos(a), math.sin(a)
    return [((x - cx) * ca - (y - cy) * sa + cx + tx, (x - cx) * sa + (y - cy) * ca + cy + ty) for x, y in pts]


def text(cv, xy, s, size, color, anchor="mm"):
    f = ImageFont.truetype(FONT_BOLD, int(size * cv.ss))
    cv.d.text((xy[0] * cv.ss, xy[1] * cv.ss), s, font=f, fill=color, anchor=anchor)


def clipped(cv, pts, draw_fn):
    """Рисует draw_fn(canvas) только внутри многоугольника pts (узор на ткани и т.п.)."""
    layer = Canvas(cv.w, cv.h, cv.ss)
    draw_fn(layer)
    mask = Image.new("L", cv.img.size, 0)
    ImageDraw.Draw(mask).polygon(cv.P(pts), fill=255)
    layer.img.putalpha(ImageChops.multiply(layer.img.getchannel("A"), mask))
    cv.img.alpha_composite(layer.img)


def ellipse_pts(cx, cy, rx, ry, n=48, a0=0, a1=360):
    return [(cx + rx * math.cos(math.radians(a)), cy + ry * math.sin(math.radians(a)))
            for a in (a0 + (a1 - a0) * i / n for i in range(n + 1))]


# ------------------------------------------------------------
# Слой брака куртки: разошедшийся шов (зона 70..220 × 170..340)
# ------------------------------------------------------------
def jacket_seam():
    cv = Canvas(700, 500)
    gap = [(130, 228), (122, 262), (114, 302), (122, 304), (129, 264), (137, 230)]
    cv.poly(gap, LINING, OUTLINE, 1.8)
    rnd = random.Random(4)
    for y in range(236, 300, 8):
        x = 130 - (y - 228) * 0.22
        cv.line([(x - 6, y), (x + 1 + rnd.uniform(-1, 1), y + 3)], (240, 232, 214, 255), 1.3)
        cv.line([(x + 10, y + 1), (x + 4, y + 4 + rnd.uniform(-1, 1))], (240, 232, 214, 255), 1.3)
    cv.save("Items/jacket_seam", 1400, 1000)


# ------------------------------------------------------------
# Термокружка (I01; ею же нарисованы чужие пакеты «дом»)
# ------------------------------------------------------------
def mug():
    cv = Canvas(700, 500)
    TEAL, TEAL_D, TEAL_L = (64, 128, 138, 255), (48, 104, 114, 255), (110, 168, 174, 255)
    STEEL, STEEL_D = (204, 206, 208, 255), (168, 171, 174, 255)
    soft_shadow(cv, (230, 418, 470, 466))
    cv.rrect((284, 128, 416, 430), 22, TEAL_D, None, 0)
    cv.rrect((284, 128, 396, 430), 22, TEAL, None, 0)
    cv.rrect((300, 150, 314, 388), 7, TEAL_L, None, 0)
    # стальное дно
    cv.rrect((284, 392, 416, 430), 18, STEEL, None, 0)
    cv.rrect((380, 392, 416, 430), 18, STEEL_D, None, 0)
    cv.line([(284, 394), (416, 394)], OUTLINE, 2)
    cv.rrect((284, 128, 416, 430), 22, None, OUTLINE, 3)
    # волна-принт и логотип
    wave = [(286 + i * 4, 262 + 7 * math.sin(i / 3.0)) for i in range(33)]
    cv.line(wave, CREAM, 4)
    cv.ellipse((334, 196, 366, 228), CREAM, OUTLINE, 2)
    cv.line([(342, 214), (350, 204), (358, 214)], TEAL_D, 2.5)
    # крышка
    cv.rrect((274, 96, 426, 140), 14, (74, 72, 74, 255), OUTLINE, 3)
    cv.rrect((392, 98, 424, 138), 12, (58, 56, 58, 255), None, 0)
    cv.rrect((274, 96, 426, 140), 14, None, OUTLINE, 3)
    cv.rrect((296, 76, 404, 104), 10, (98, 96, 100, 255), OUTLINE, 2.5)
    cv.rrect((326, 82, 374, 92), 4, (40, 38, 40, 255), None, 0)
    cv.line([(290, 112), (410, 112)], (110, 108, 112, 255), 2)
    cv.save("Items/mug", 1400, 1000)


# ------------------------------------------------------------
# Верх одежды: рукава + корпус (общая форма худи)
# ------------------------------------------------------------
def sleeves(cv, BASE, SHADE, LIGHT, TRIM):
    left = [(276, 100), (196, 116), (146, 154), (118, 214), (100, 304), (92, 372),
            (150, 380), (162, 304), (186, 226), (226, 194), (256, 200)]
    inner = [(226, 194), (186, 226), (162, 304), (150, 380), (138, 379), (150, 304), (176, 218), (214, 190)]
    top = [(250, 106), (200, 122), (156, 156), (166, 160), (206, 130), (252, 116)]
    for m in (lambda p: p, mirror):
        cv.poly(m(left), BASE)
        cv.poly(m(inner), SHADE, None)
        cv.poly(m(top), LIGHT, None)
        cv.poly(m([(92, 360), (153, 367), (150, 396), (88, 390)]), TRIM)


def hoodie():
    cv = Canvas(700, 500)
    BASE, SHADE, LIGHT, TRIM = (104, 124, 158, 255), (86, 104, 136, 255), (132, 152, 184, 255), (78, 95, 126, 255)
    soft_shadow(cv, (150, 440, 550, 490))
    # капюшон за спиной
    hood = [(262, 112), (276, 54), (350, 30), (424, 54), (438, 112), (350, 140)]
    cv.poly(hood, SHADE)
    sleeves(cv, BASE, SHADE, LIGHT, TRIM)
    body = [(258, 96), (442, 96), (462, 182), (468, 300), (472, 440), (228, 440), (232, 300), (238, 182)]
    cv.poly(body, BASE)
    cv.poly([(350, 120), (442, 96), (462, 182), (468, 300), (472, 440), (350, 440)], SHADE, None)
    cv.line(body + [body[0]], OUTLINE, 3)
    cv.poly([(228, 412), (472, 412), (472, 446), (228, 446)], TRIM)
    # карман-кенгуру
    pocket = [(276, 300), (424, 300), (446, 392), (254, 392)]
    cv.poly(pocket, LIGHT[:3] + (255,))
    cv.poly([(350, 300), (424, 300), (446, 392), (350, 392)], BASE, None)
    cv.line(pocket + [pocket[0]], OUTLINE, 2.5)
    cv.line([(276, 300), (262, 392)], OUTLINE, 2)
    cv.line([(424, 300), (438, 392)], OUTLINE, 2)
    # вырез капюшона и шнурки
    cv.poly([(296, 92), (350, 70), (404, 92), (396, 122), (350, 140), (304, 122)], (60, 72, 96, 255))
    for x in (330, 370):
        cv.line([(x, 132), (x - 4, 216)], CREAM, 3.5)
        cv.rrect((x - 9, 214, x + 1, 232), 3, (210, 200, 180, 255), OUTLINE, 1.5)
    cv.save("Items/hoodie", 1400, 1000)


# ------------------------------------------------------------
# Носки, 3 пары
# ------------------------------------------------------------
SOCK = [(-36, 0), (36, 0), (36, 150), (40, 166), (110, 176), (132, 196), (128, 222), (104, 234),
        (4, 236), (-24, 226), (-36, 204)]


def sock(cv, cx, cy, ang, base, cuff, stripe):
    T = lambda p: rot(p, ang, 0, 0, cx, cy)
    cv.poly(T(SOCK), base)
    cv.poly(T([(-36, 0), (36, 0), (36, 30), (-36, 30)]), cuff, None)
    for y in range(6, 28, 6):
        cv.line(T([(-30, y), (30, y)]), (0, 0, 0, 40), 1)
    for y in (58, 78):
        cv.poly(T([(-36, y), (36, y), (36, y + 10), (-36, y + 10)]), stripe, None)
    cv.poly(T([(104, 178), (110, 176), (132, 196), (128, 222), (104, 234), (96, 234)]), stripe, None)
    cv.line(T(SOCK + [SOCK[0]]), OUTLINE, 3)


def socks():
    cv = Canvas(700, 500)
    soft_shadow(cv, (170, 340, 560, 392))
    sock(cv, 250, 120, -10, (240, 232, 214, 255), (220, 210, 190, 255), ACCENT)
    sock(cv, 340, 108, -2, (216, 172, 70, 255), (196, 152, 54, 255), (150, 104, 40, 255))
    sock(cv, 430, 118, 7, (150, 156, 164, 255), (128, 134, 142, 255), (90, 96, 104, 255))
    # бумажная бандероль
    band = [(196, 206), (500, 196), (504, 248), (200, 258)]
    cv.poly(band, CREAM)
    cv.poly([(196, 206), (280, 203), (284, 255), (200, 258)], ACCENT, None)
    cv.line(band + [band[0]], OUTLINE, 2.5)
    text(cv, (240, 230), "3", 26, WHITE)
    for k, y in enumerate((218, 232)):
        cv.line([(300, y), (470 - 50 * k, y - 3)], (170, 160, 150, 255), 2.5)
    cv.save("Items/socks", 1400, 1000)


# ------------------------------------------------------------
# Футболка (I06, чужие «одежда»); слой брака — срезанная бирка
# ------------------------------------------------------------
def tshirt():
    cv = Canvas(700, 500)
    BASE, SHADE, INNER = (236, 232, 224, 255), (216, 210, 198, 255), (196, 188, 174, 255)
    soft_shadow(cv, (170, 440, 530, 488))
    back_neck = bezier((300, 72), (350, 60), (400, 72))
    front_neck = bezier((400, 72), (350, 124), (300, 72))
    shirt = [(300, 72), (248, 86), (160, 120), (118, 206), (186, 238), (236, 202), (238, 452), (462, 452),
             (464, 202), (514, 238), (582, 206), (540, 120), (452, 86), (400, 72)] + front_neck[1:]
    cv.poly(back_neck[::-1][:-1] + [(300, 72)] + shirt[1:], BASE, None)
    cv.poly([(350, 116), (452, 86), (540, 120), (582, 206), (514, 238), (464, 202), (462, 452), (350, 452)], SHADE, None)
    # видна внутренняя сторона спинки у горловины
    cv.poly(back_neck + front_neck[1:-1], INNER, None)
    cv.line(back_neck[::-1] + shirt[1:] + [shirt[0]], OUTLINE, 3)
    cv.line(front_neck, (200, 192, 180, 255), 9)
    cv.line(front_neck, OUTLINE, 2.5)
    cv.line(back_neck, OUTLINE, 2.5)
    # подгибки рукавов и низа, складки
    cv.line([(126, 192), (190, 224)], (190, 182, 170, 255), 2)
    cv.line(mirror([(126, 192), (190, 224)]), (190, 182, 170, 255), 2)
    cv.line([(240, 436), (460, 436)], (190, 182, 170, 255), 2)
    cv.line([(290, 300), (300, 380)], (214, 208, 196, 255), 2)
    cv.save("Items/tshirt", 1400, 1000)


def tshirt_tagcut():
    cv = Canvas(700, 500)
    # обрезок бирки и торчащая нитка на внутренней стороне спинки (зона 290..410 × 40..130)
    stub = [(338, 68), (362, 68), (362, 76), (357, 79), (352, 75), (347, 80), (342, 76), (338, 78)]
    cv.poly(stub, (255, 255, 255, 255), OUTLINE, 1.4)
    cv.line([(342, 71), (358, 71)], (200, 60, 50, 255), 1.6)
    for pts in ([(352, 78), (356, 90), (350, 100), (357, 110)], [(346, 79), (341, 92), (345, 102)]):
        cv.line(pts, (60, 50, 44, 255), 1.3)
    cv.save("Items/tshirt_tagcut", 1400, 1000)


# ------------------------------------------------------------
# Тушь (I05); слой — вскрытая защитная плёнка (зона 300..440 × 120..230)
# ------------------------------------------------------------
def mascara():
    cv = Canvas(700, 500)
    soft_shadow(cv, (130, 400, 590, 450))
    # коробочка
    cv.poly([(190, 300), (520, 300), (550, 280), (220, 280)], (246, 222, 230, 255))
    cv.poly([(520, 300), (550, 280), (550, 400), (520, 420)], (214, 176, 190, 255))
    cv.poly([(190, 300), (520, 300), (520, 420), (190, 420)], (238, 206, 218, 255))
    for p in ([(190, 300), (520, 300), (550, 280), (220, 280)], [(520, 300), (550, 280), (550, 400), (520, 420)],
              [(190, 300), (520, 300), (520, 420), (190, 420)]):
        cv.line(p + [p[0]], OUTLINE, 2.5)
    text(cv, (300, 360), "VOLUME", 30, (150, 60, 96, 255))
    cv.line([(220, 392), (380, 392)], (190, 140, 160, 255), 3)
    # тюбик
    cv.rrect((322, 138, 604, 222), 42, (176, 70, 110, 255), OUTLINE, 3)
    cv.rrect((340, 150, 590, 160), 5, (206, 110, 146, 255), None, 0)
    text(cv, (470, 190), "LASH", 26, (250, 226, 236, 255))
    cv.rrect((302, 136, 330, 224), 4, (214, 182, 96, 255), OUTLINE, 2.5)
    cv.rrect((116, 134, 306, 226), 22, (44, 40, 44, 255), OUTLINE, 3)
    cv.rrect((134, 146, 290, 156), 5, (96, 92, 100, 255), None, 0)
    cv.save("Items/mascara", 1400, 1000)


def mascara_seal():
    cv = Canvas(700, 500)
    FILM = (255, 255, 255, 150)
    EDGE = (120, 110, 130, 220)
    left = [(292, 128), (318, 128), (322, 146), (314, 162), (324, 180), (316, 200), (322, 232), (292, 232)]
    right = [(334, 128), (370, 128), (370, 232), (338, 232), (332, 212), (340, 192), (330, 172), (338, 152)]
    for p in (left, right):
        cv.poly(p, FILM, EDGE, 1.6)
    # отогнутый язычок плёнки и красная ленточка вскрытия
    flap = [(370, 200), (424, 222), (430, 246), (396, 240), (370, 232)]
    cv.poly(flap, (255, 255, 255, 190), EDGE, 1.6)
    cv.poly([(330, 226), (346, 226), (352, 268), (338, 270)], (210, 52, 48, 255), OUTLINE, 1.6)
    for x in (300, 352):
        cv.line([(x, 138), (x + 8, 132)], (255, 255, 255, 230), 2)
    cv.save("Items/mascara_seal", 1400, 1000)


# ------------------------------------------------------------
# Наушники «Звук+ Pro» (I07, D03)
# ------------------------------------------------------------
def headphones():
    cv = Canvas(700, 500)
    W, WS, WD = (246, 245, 241, 255), (222, 220, 214, 255), (196, 194, 188, 255)
    soft_shadow(cv, (230, 400, 560, 456))
    # открытая крышка
    cv.rrect((262, 104, 438, 212), 52, WS, OUTLINE, 3)
    cv.rrect((282, 120, 418, 196), 40, (70, 70, 76, 255), None, 0)
    # корпус
    cv.rrect((256, 186, 444, 410), 62, W, None, 0)
    cv.rrect((380, 186, 444, 410), 62, WS, None, 0)
    cv.rrect((256, 186, 444, 410), 62, None, OUTLINE, 3)
    cv.line([(262, 214), (438, 214)], WD, 2)
    cv.ellipse((288, 196, 412, 236), (64, 64, 70, 255), OUTLINE, 2)
    # вкладыши лежат в гнёздах «ножками» вниз: видны только белые головки
    for x in (304, 354):
        cv.rrect((x, 186, x + 42, 214), 14, W, OUTLINE, 2.5)
        cv.line([(x + 10, 194), (x + 30, 194)], WD, 2)
    cv.ellipse((346, 296, 354, 304), (90, 200, 120, 255), None, 0)
    text(cv, (350, 360), "Звук+", 22, (170, 168, 162, 255))
    # один наушник рядом
    cv.rrect((498, 356, 516, 444), 9, W, OUTLINE, 2.5)
    cv.ellipse((482, 318, 534, 370), W, OUTLINE, 2.5)
    cv.ellipse((496, 332, 516, 352), (60, 60, 66, 255), None, 0)
    cv.save("Items/headphones", 1400, 1000)


# ------------------------------------------------------------
# Платье миди (I08)
# ------------------------------------------------------------
def dress():
    cv = Canvas(700, 500)
    BASE, SHADE = (192, 100, 82, 255), (166, 82, 68, 255)
    soft_shadow(cv, (180, 448, 520, 494))
    skirt = [(292, 206), (408, 206), (506, 452), (468, 464), (420, 456), (370, 466), (320, 456), (272, 466), (232, 456), (194, 452)]
    bodice = [(282, 56), (318, 52), (332, 100), (350, 120), (368, 100), (382, 52), (418, 56), (424, 120), (410, 210), (290, 210), (276, 120)]

    def dots(layer):
        rnd = random.Random(8)
        for j, y in enumerate(range(50, 480, 30)):
            for x in range(170 + (j % 2) * 18, 540, 36):
                r = 5
                layer.ellipse((x - r, y - r, x + r, y + r), (250, 236, 214, 255), None, 0)

    cv.poly(skirt, BASE)
    cv.poly([(350, 206), (408, 206), (506, 452), (468, 464), (420, 456), (370, 466), (350, 462)], SHADE, None)
    clipped(cv, skirt, dots)
    for x0, x1 in ((320, 290), (350, 350), (380, 410)):
        cv.line([(x0, 220), (x1, 452)], SHADE, 2)
    cv.line(skirt + [skirt[0]], OUTLINE, 3)
    cv.poly(bodice, BASE)
    cv.poly([(350, 120), (368, 100), (382, 52), (418, 56), (424, 120), (410, 210), (350, 210)], SHADE, None)
    clipped(cv, bodice, dots)
    cv.line(bodice + [bodice[0]], OUTLINE, 3)
    cv.poly([(288, 198), (412, 198), (414, 220), (286, 220)], (110, 64, 54, 255))
    cv.rrect((340, 194, 360, 224), 3, (226, 196, 120, 255), OUTLINE, 2)
    cv.save("Items/dress", 1400, 1000)


# ------------------------------------------------------------
# Смартфон (I09), задняя крышка; слой — переклеенная наклейка (зона 420..560 × 120..210)
# ------------------------------------------------------------
def phone():
    cv = Canvas(700, 500)
    soft_shadow(cv, (150, 380, 570, 430))
    cv.rrect((150, 110, 562, 392), 42, (52, 64, 86, 255), OUTLINE, 3)
    cv.poly([(330, 114), (400, 114), (240, 388), (170, 388)], (64, 78, 102, 255), None)
    cv.rrect((150, 110, 562, 392), 42, None, OUTLINE, 3)
    cv.rrect((380, 103, 440, 111), 3, (40, 48, 64, 255), OUTLINE, 1.5)
    cv.rrect((176, 136, 290, 250), 24, (40, 48, 66, 255), OUTLINE, 2.5)
    for box in ((188, 148, 230, 190), (236, 148, 278, 190), (188, 196, 230, 238)):
        cv.ellipse(box, (92, 100, 116, 255), OUTLINE, 2)
        x0, y0, x1, y1 = box
        cv.ellipse((x0 + 8, y0 + 8, x1 - 8, y1 - 8), (20, 22, 30, 255), None, 0)
        cv.ellipse((x0 + 13, y0 + 12, x0 + 19, y0 + 18), (160, 170, 200, 255), None, 0)
    cv.ellipse((248, 206, 266, 224), (244, 232, 196, 255), OUTLINE, 1.5)
    text(cv, (356, 300), "ПОЛКА", 22, (110, 124, 150, 255))
    cv.save("Items/phone", 1400, 1000)


def phone_sticker():
    cv = Canvas(700, 500)
    # след клея на старом месте
    cv.rrect((436, 136, 540, 190), 4, (74, 86, 108, 255), None, 0)
    for i in range(10):
        x0 = 436 + i * 10.4
        cv.line([(x0, 136), (x0 + 5, 136)], (130, 140, 160, 255), 1.4)
        cv.line([(x0, 190), (x0 + 5, 190)], (130, 140, 160, 255), 1.4)
    # сама наклейка — криво, со складкой и пузырями
    st = rot([(-50, -24), (50, -24), (50, 24), (-50, 24)], 8, 0, 0, 496, 170)
    cv.poly(st, (250, 250, 246, 255), OUTLINE, 1.6)
    for i in range(16):
        x = -42 + i * 4.4
        w = 1.8 if i % 3 else 3
        cv.line(rot([(x, -16), (x, 4)], 8, 0, 0, 496, 170), (30, 30, 34, 255), w)
    cv.line(rot([(-42, 12), (30, 12)], 8, 0, 0, 496, 170), (150, 150, 156, 255), 1.6)
    cv.poly(rot([(34, 24), (50, 8), (50, 24)], 8, 0, 0, 496, 170), (200, 200, 196, 255), OUTLINE, 1.2)
    for bx, by in ((470, 158), (512, 178)):
        cv.ellipse((bx - 4, by - 4, bx + 4, by + 4), (255, 255, 255, 120), (170, 170, 176, 255), 1)
    cv.save("Items/phone_sticker", 1400, 1000)


# ------------------------------------------------------------
# Маленькая коробка в ячейке (наушники, тушь, смартфон)
# ------------------------------------------------------------
def box_small():
    cv = Canvas(400, 250)
    soft_shadow(cv, (50, 200, 370, 245), 50)
    front = [(70, 96), (290, 96), (290, 218), (70, 218)]
    top = [(70, 96), (122, 52), (342, 52), (290, 96)]
    side = [(290, 96), (342, 52), (342, 176), (290, 218)]
    cv.poly(top, KRAFT_L)
    cv.poly(side, KRAFT_D)
    cv.poly(front, KRAFT)
    cv.poly([(170, 96), (222, 52), (246, 52), (194, 96)], (226, 214, 190, 255), None)
    cv.poly([(170, 96), (194, 96), (194, 126), (170, 126)], (226, 214, 190, 255), None)
    for p in (top, side, front):
        cv.line(p + [p[0]], OUTLINE, 3)
    qr_label(cv, 202, 132, 76, 37)
    cv.save("Items/box_small", 800, 500)


# ============================================================
# Иконки инструментов 256×256
# ============================================================
def icon(name, fn):
    cv = Canvas(128, 128)
    fn(cv)
    cv.save("UI/icons/" + name, 256, 256)


def ic_scanner(cv):
    for i, y in enumerate((36, 44, 52)):
        cv.line([(4, y + i), (18, 44)], (220, 60, 50, 200), 2)
    cv.poly([(20, 34), (96, 24), (106, 48), (30, 60)], ACCENT, OUTLINE, 4)
    cv.poly([(50, 54), (74, 50), (84, 108), (62, 112)], (92, 72, 60, 255), OUTLINE, 4)
    cv.line([(46, 64), (52, 76)], OUTLINE, 4)
    cv.rrect((40, 36, 64, 44), 3, (255, 236, 210, 255), None, 0)


def ic_warehouse(cv):
    cv.rrect((14, 14, 114, 116), 6, CREAM, OUTLINE, 4)
    for y in (48, 82):
        cv.line([(14, y), (114, y)], OUTLINE, 4)
    for x0, y0, w, c in ((22, 26, 26, KRAFT), (54, 30, 22, ACCENT), (28, 58, 34, (180, 176, 172, 255)),
                         (70, 60, 30, KRAFT), (22, 92, 30, ACCENT), (60, 94, 40, KRAFT)):
        h = 48 if y0 < 48 else (82 if y0 < 82 else 116)
        cv.rrect((x0, y0, x0 + w, h - 2), 3, c, OUTLINE, 2.5)


def ic_loupe(cv):
    cv.line([(78, 78), (112, 112)], OUTLINE, 18)
    cv.line([(80, 80), (110, 110)], ACCENT, 11)
    cv.ellipse((14, 12, 86, 84), (214, 234, 242, 255), OUTLINE, 6)
    cv.line(bezier((30, 46), (32, 30), (48, 26)), WHITE, 5)


def ic_scales(cv):
    cv.rrect((34, 30, 94, 70), 4, KRAFT, OUTLINE, 4)
    cv.line([(34, 44), (94, 44)], KRAFT_D, 3)
    cv.rrect((10, 68, 118, 82), 6, (92, 72, 60, 255), OUTLINE, 4)
    cv.rrect((20, 80, 108, 116), 8, ACCENT, OUTLINE, 4)
    cv.rrect((40, 88, 88, 106), 4, (196, 230, 186, 255), OUTLINE, 2.5)
    cv.line([(48, 97), (78, 97)], (60, 110, 60, 255), 3)


def ic_camera(cv):
    cv.line([(96, 56), (112, 56), (112, 104)], OUTLINE, 6)
    cv.rrect((104, 98, 120, 114), 3, (92, 72, 60, 255), OUTLINE, 3)
    body = rot([(-44, -18), (40, -18), (40, 18), (-44, 18)], -12, 0, 0, 58, 56)
    cv.poly(body, (226, 222, 214, 255), OUTLINE, 4)
    cv.ellipse((8, 46, 34, 72), (60, 60, 66, 255), OUTLINE, 3)
    cv.ellipse((15, 53, 23, 61), (150, 170, 200, 255), None, 0)
    cv.ellipse((70, 44, 82, 56), (220, 60, 50, 255), None, 0)


def ic_compare(cv):
    for (x0, y0) in ((10, 18), (68, 30)):
        cv.rrect((x0, y0, x0 + 50, y0 + 74), 6, CREAM, OUTLINE, 4)
        for k in range(3):
            cv.line([(x0 + 10, y0 + 18 + k * 16), (x0 + 40 - 8 * (k % 2), y0 + 18 + k * 16)], (170, 160, 150, 255), 3)
    cv.line([(44, 106), (84, 106)], ACCENT, 6)
    cv.poly([(84, 98), (96, 106), (84, 114)], ACCENT, None)
    cv.line([(84, 120), (44, 120)], ACCENT_D, 6)
    cv.poly([(44, 112), (32, 120), (44, 128)], ACCENT_D, None)


def ic_rulebook(cv):
    cv.rrect((26, 12, 108, 116), 6, CREAM, OUTLINE, 4)
    cv.rrect((20, 10, 98, 112), 6, ACCENT, OUTLINE, 4)
    cv.line([(32, 12), (32, 110)], ACCENT_D, 4)
    text(cv, (64, 60), "§", 60, WHITE)


def icons():
    for n, f in (("scanner", ic_scanner), ("warehouse", ic_warehouse), ("loupe", ic_loupe), ("scales", ic_scales),
                 ("camera", ic_camera), ("compare", ic_compare), ("rulebook", ic_rulebook)):
        icon(n, f)


# ============================================================
# Фоны 1920×1080 (спокойные, под интерфейсом)
# ============================================================
def fade(cv, color, k):
    over = Image.new("RGBA", cv.img.size, color[:3] + (int(255 * k),))
    cv.img.alpha_composite(over)


def parcel(cv, x, y, w, h, c, cs):
    cv.rrect((x, y, x + w, y + h), 3, c, OUTLINE, 2)
    cv.line([(x + w * 0.45, y), (x + w * 0.45, y + h)], cs, 3)


def counter_bg():
    cv = Canvas(960, 540, 3)
    cv.d.rectangle((0, 0, cv.img.width, cv.img.height), fill=(242, 228, 208, 255))
    for x in range(0, 960, 48):
        cv.d.rectangle((x * cv.ss, 0, (x + 20) * cv.ss, 380 * cv.ss), fill=(237, 222, 200, 255))
    # стеллаж с посылками за стойкой
    rack_c, rack_d = (168, 124, 88, 255), (140, 100, 70, 255)
    cv.rrect((250, 70, 710, 400), 4, (226, 206, 178, 255), OUTLINE, 3)
    for y in (160, 250, 340):
        cv.rrect((250, y, 710, y + 10), 2, rack_c, OUTLINE, 2)
    for x in (250, 474, 700):
        cv.rrect((x, 70, x + 10, 400), 2, rack_d, OUTLINE, 2)
    rnd = random.Random(5)
    for shelf in (70, 160, 250):
        x = 266
        while x < 690:
            w = rnd.randint(40, 80)
            h = rnd.randint(40, 80)
            if x + w > 470 and x < 484:
                x = 486
                continue
            if x + w > 696:
                break
            kind = rnd.random()
            c, cs = ((KRAFT, (226, 214, 190, 255)) if kind < 0.5 else
                     ((182, 178, 174, 255), (206, 202, 198, 255)) if kind < 0.8 else
                     ((216, 195, 160, 255), (236, 222, 196, 255)))
            parcel(cv, x, shelf + 90 - h, w, h, c, cs)
            x += w + rnd.randint(4, 12)
    # растение
    cv.poly([(800, 300), (860, 300), (852, 380), (808, 380)], (184, 110, 80, 255))
    for ang, ln in ((-60, 90), (-35, 110), (-10, 120), (15, 110), (40, 96), (70, 80)):
        cx, cy = 830, 300
        tip = (cx + ln * math.sin(math.radians(ang)), cy - ln * math.cos(math.radians(ang)))
        mid = ((cx + tip[0]) / 2 + 12, (cy + tip[1]) / 2)
        leaf = bezier((cx, cy), (mid[0] + 20, mid[1]), tip) + bezier(tip, (mid[0] - 24, mid[1]), (cx, cy))[1:]
        cv.poly(leaf, (96, 140, 92, 255), OUTLINE, 2)
    # стенная панель снизу
    cv.d.rectangle((0, 380 * cv.ss, cv.img.width, cv.img.height), fill=(214, 186, 152, 255))
    cv.line([(0, 380), (960, 380)], OUTLINE, 3)
    for x in range(0, 960, 120):
        cv.rrect((x + 12, 400, x + 108, 520), 6, None, (196, 166, 132, 255), 3)
    fade(cv, (251, 244, 234), 0.4)
    cv.save("Backgrounds/counter_bg", 1920, 1080)


def warehouse_bg():
    cv = Canvas(960, 540, 3)
    cv.d.rectangle((0, 0, cv.img.width, cv.img.height), fill=(132, 124, 116, 255))
    cv.d.rectangle((0, 400 * cv.ss, cv.img.width, cv.img.height), fill=(108, 102, 96, 255))
    for x in range(0, 960, 80):
        cv.line([(x, 400), (x - 40, 540)], (98, 92, 86, 255), 2)
    # лампы и световые пятна
    for x in (200, 480, 760):
        glow = Image.new("RGBA", cv.img.size, (0, 0, 0, 0))
        ImageDraw.Draw(glow).polygon(cv.P([(x - 20, 20), (x + 20, 20), (x + 130, 400), (x - 130, 400)]), fill=(255, 240, 200, 40))
        cv.img.alpha_composite(glow.filter(ImageFilter.GaussianBlur(10 * cv.ss)))
        cv.rrect((x - 40, 12, x + 40, 24), 4, (240, 236, 220, 255), OUTLINE, 2)
    # стеллажи
    rnd = random.Random(9)
    for rx in (20, 340, 660):
        for y in (110, 210, 310):
            cv.rrect((rx, y + 80, rx + 280, y + 88), 2, (78, 96, 126, 255), OUTLINE, 2)
            x = rx + 12
            while x < rx + 250:
                w, h = rnd.randint(40, 70), rnd.randint(40, 74)
                c = KRAFT if rnd.random() < 0.6 else (172, 168, 164, 255)
                parcel(cv, x, y + 80 - h, w, h, c, (220, 210, 190, 255))
                x += w + rnd.randint(6, 14)
        for x in (rx, rx + 272):
            cv.rrect((x, 90, x + 8, 410), 2, (70, 88, 118, 255), OUTLINE, 2)
    fade(cv, (60, 50, 44), 0.12)
    cv.save("Backgrounds/warehouse_bg", 1920, 1080)


JOBS.update({
    "jacket_seam": jacket_seam, "mug": mug, "hoodie": hoodie, "socks": socks, "tshirt": tshirt,
    "tshirt_tagcut": tshirt_tagcut, "mascara": mascara, "mascara_seal": mascara_seal, "headphones": headphones,
    "dress": dress, "phone": phone, "phone_sticker": phone_sticker, "box_small": box_small, "icons": icons,
    "counter_bg": counter_bg, "warehouse_bg": warehouse_bg,
})

if __name__ == "__main__":
    names = sys.argv[1:] or list(JOBS)
    for n in names:
        JOBS[n]()
