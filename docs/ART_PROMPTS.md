# Арт для демо «Возврату не подлежит»: что сгенерировать

Стиль везде как на кадре Галины и концепте стойки (`Assets/Art/Reference/style_galina.png`, `counter_concept.png`):
плоская мультяшная иллюстрация, мягкие контуры, тёплая палитра (бежевый, кремовый, оранжевый акцент #EE7D2E, тёмно-коричневый).

**Как присылать.** Пришлите файлы с именами из таблиц ниже, в PNG. Раскладывать по папкам `Assets/Resources/Art/...` буду я.
Персонажей, товары и пакеты лучше сразу делать **на прозрачном фоне**. Если генератор так не умеет, берите
однотонный фон (чистый белый или #00FF00), фон вырежу я.

**Общий префикс стиля.** Вставляйте его в начало каждого промпта:

> Flat 2D cartoon illustration, clean soft outlines, simple cel shading, warm muted palette (cream, beige, warm grey, soft orange accents), friendly slightly stylized proportions, modern Russian parcel pickup point setting, no text, no watermark.

---

## 1. Персонажи: 24 портрета (минимум 9 нейтральных)

**Формат.** 1024×1280 (3:4), поясной портрет: голова и плечи до середины груди, анфас или 3/4.
Персонаж смотрит на зрителя, как будто стоит по ту сторону стойки. Фон прозрачный.
**Один и тот же персонаж во всех эмоциях:** генерируйте эмоции от нейтрального варианта (image-to-image, reference image или seed).

Шаблон промпта:
> [префикс]. Waist-up portrait of {описание}, facing the viewer across a counter, {эмоция}, transparent background, character only.

Эмоции (подставьте в `{эмоция}`):
- `neutral`: calm neutral expression, relaxed
- `happy`: warm genuine smile, relieved
- `angry`: frowning, annoyed, arms slightly raised in protest
- `pressure`: impatient, glancing at wristwatch or phone, slight sweat drop, tapping fingers

| Файл | Кто | `{описание}` для промпта | Эмоции |
|---|---|---|---|
| `galina_*.png` | Галина Петровна, наставница | the same woman as in the reference image: elderly woman about 60, short grey hair, round glasses, beige shirt, dark grey vest with name badge, holding a barcode scanner | neutral, happy |
| `olga_*.png` | Ольга, первая клиентка | friendly woman about 30, brown hair in a ponytail, light trench coat, holding a smartphone with a QR code | neutral, happy |
| `kirill_*.png` | Кирилл, студент с двумя пакетами | young man about 21, messy dark hair, oversized grey hoodie, backpack strap on shoulder, headphones around neck | neutral, pressure |
| `marina_*.png` | Марина, куртка с браком | stylish woman about 35, auburn bob haircut, knit sweater, tote bag, confident look | neutral, happy, angry, pressure |
| `nina_*.png` | Нина Сергеевна, тушь | polite elderly woman about 65, neat grey bun, soft cardigan, small handbag, gentle face | neutral |
| `denis_*.png` | Денис, футболка со срезанной биркой | man about 27, short haircut, sporty windbreaker, baseball cap, slightly smug half-smile | neutral, angry, pressure |
| `artem_*.png` | Артём, торопится, дорогие наушники | man about 32, business casual, loosened tie, car keys in hand, tired eyes | neutral, happy, angry, pressure |
| `valentina_*.png` | Валентина Петровна, платье | kind woman about 55, curly chestnut hair, floral blouse, reading glasses on a chain | neutral, happy |
| `master_*.png` | «Мастер подмены», смартфон | man about 40, slick combed-back hair, leather jacket, overly friendly wide smile, shifty eyes | neutral, happy, angry, pressure |

Имена файлов: `{id}_{эмоция}.png`, например `marina_angry.png`.
Если какой-то эмоции нет, игра показывает `neutral`. Поэтому **начните с 9 нейтральных**.

---

## 2. Фоны: 2 шт.

**Формат.** 1920×1080. Без людей, без интерфейса и без текста. Центр спокойный и малоконтрастный: поверх него будет UI.

| Файл | Промпт после префикса |
|---|---|
| `counter_bg.png` | Interior of a small cozy parcel pickup point seen from behind the clerk's counter: wooden counter top across the bottom third, back wall with an orange brand panel with a simple box logo, metal shelves with cardboard boxes, a potted plant, a door to a fitting room with a curtain, soft warm daylight, empty, no people. |
| `warehouse_bg.png` | Back storage room of a parcel pickup point: tall grey metal racks with numbered cells, cardboard boxes and grey and beige plastic parcel bags, fluorescent light, concrete floor, calm and slightly dim, empty, no people. |

---

## 3. Товары: 9 шт. (+4 по желанию)

**Формат.** 1400×1000 (пропорции 7:5), товар крупно, вид спереди или под небольшим углом сверху, прозрачный фон.
Для товаров с браком **дефект должен быть заметен, но не бросаться в глаза**: игрок ищет его лупой.
Где именно дефект на картинке, неважно: координаты зон я перенастрою по присланной картинке.

| Файл | Товар | Промпт после префикса |
|---|---|---|
| `mug.png` | Термокружка 0,45 л | A matte steel travel mug with an orange lid, product shot, transparent background. |
| `hoodie.png` | Худи оверсайз | A folded-out oversized hoodie in heather grey, front view, laid flat, transparent background. |
| `socks.png` | Носки, 3 пары | Three pairs of cotton socks (white, grey, mustard) bundled with a paper band, transparent background. |
| `jacket.png` | Куртка демисезонная (**брак**) | A dark olive light spring jacket laid flat, front view; on the left sleeve the side seam has come apart for a few centimetres, showing loose threads (subtle defect), transparent background. |
| `mascara.png` | Тушь для ресниц (**вскрыта**) | A mascara tube in a small cardboard box; the clear protective film on the box is torn open on one side, transparent background. |
| `tshirt.png` | Футболка хлопковая (**бирка срезана**) | A white cotton t-shirt laid flat, front view; at the back collar the brand tag has been cut off, only a tiny stub of thread sticks out (subtle), transparent background. |
| `headphones.png` | Наушники «Звук+ Pro» (дорогие) | Premium over-ear wireless headphones in black with an orange accent, next to a sleek closed box, transparent background. |
| `dress.png` | Платье миди | A midi dress in dusty rose with a small floral print, on an invisible mannequin, price tags still attached, transparent background. |
| `phone.png` | Смартфон «Полка Фон 8» (**подмена**) | A modern smartphone lying face-down on its opened box; on the back a small white serial-number sticker is slightly crooked and wrinkled, as if peeled and re-glued (subtle), transparent background. |

По желанию: отдельные слои дефектов того же размера (1400×1000, прозрачные, только сам дефект на своём месте).
Если их не будет, при находке дефекта игра рисует простую векторную пометку.
`jacket_seam.png`, `mascara_seal.png`, `tshirt_tagcut.png`, `phone_sticker.png`.

---

## 4. Пакеты на складе: 3 шт.

**Формат.** 800×500, вид чуть сверху, прозрачный фон. **Пакеты должны выглядеть почти одинаково**: свой отличается от чужого только сканом.
На каждом белая наклейка с QR-кодом (QR абстрактный, нечитаемый).

| Файл | Промпт после префикса |
|---|---|
| `bag_grey.png` | A sealed grey plastic courier mailer bag lying flat, slightly wrinkled, with a white label sticker showing an abstract QR code pattern, top-down view, transparent background. |
| `bag_beige.png` | The same courier mailer bag but in beige kraft colour, white label with abstract QR code, top-down view, transparent background. |
| `box_small.png` | A small closed brown cardboard shipping box with tape and a white label with abstract QR code, three-quarter top view, transparent background. |

---

## 5. Иконки инструментов: 7 шт. (по желанию)

Сейчас вместо них символы. **Формат:** 256×256, прозрачный фон, единый набор.
Префикс: *Flat cartoon game UI icon, thick soft outline, warm palette with orange accent, centered, transparent background, no text.*

`scanner.png` (ручной сканер штрихкодов), `warehouse.png` (склад или стеллаж), `loupe.png` (лупа), `scales.png` (электронные весы),
`camera.png` (купольная камера наблюдения), `compare.png` (два документа со стрелками), `rulebook.png` (книга регламента).

---

## Порядок, если делать не всё сразу
1. 9 нейтральных портретов и `counter_bg`: игра сразу перестанет выглядеть заглушкой.
2. 9 товаров, особенно куртка, футболка, тушь и смартфон с дефектами.
3. 3 пакета и `warehouse_bg`.
4. Остальные эмоции.
5. Иконки и слои дефектов.
