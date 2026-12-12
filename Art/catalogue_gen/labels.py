# -*- coding: utf-8 -*-
"""Printed packaging for the supermarket: one picture per packed good, Art/catalogue_gen/labels/food_<id>.png.

Run with Python 3.12 and PIL (not Blender):
    C:\\Users\\Valerie\\AppData\\Local\\Programs\\Python\\Python312\\python.exe labels.py              every labelled good
    ... labels.py jasmine_rice tofu                                                               only these

Every row of goods.py with a label gets a picture: its brand, its name in its own language (Chinese for origin china,
Portuguese for brazil, Russian for russia, English otherwise) large, the English name smaller under it, the weight or
volume, colour bands in the row's bg/ink colours, a drawn picture of what is inside, and on the back or sides the small
print, a nutrition block and a barcode. Nothing here needs Blender, and nothing at the top needs PIL: packkit.py
imports this module for the layout functions (pack_dims, layout, wrap_band) so the model and the picture always agree.

THE LAYOUT OF THE PICTURE (which part of it goes on which face)
UV coordinates as in Blender: u 0..1 left to right across the picture, v 0..1 bottom to top. Regions are (u0, v0, u1, v1).
The model's front faces -y, x runs to the right as you look at the front, z is up. layout(good) returns
dict(kind, size=(W, H) pixels, regions={face: (u0, v0, u1, v1)}, dims=(w, d, h) metres, main=face, window=...).

  'wrap'    tin, can, bottle, bottle_oil, bottle_pet, jar, shaker, tube, pudding (its sleeve), wrapper that is a roll.
            One long strip that goes once round the pack: regions {'strip': (0, 0, 1, 1)}. u = 0 and u = 1 meet at the
            back (+y), u = 0.25 is the left side (-x), u = 0.5 the middle of the front (-y), u = 0.75 the right (+x):
            the point at u is (r sin a, -r cos a) with a = 2 pi (u - 0.5). v runs up the label band from its bottom
            edge to its top. The band's place on the pack is wrap_band(good): radius r and z0..z1 (for a tube or a roll
            lying along x, a..b along x instead, and v runs from the crimp/far end... see wrap_band). The picture's
            aspect is the band's circumference over its height, so it isn't stretched. The front is the middle half
            (u 0.25..0.75); the back quarters carry the nutrition (left) and the barcode and small print (right).
            A bottle's neck collar, where there is one, shows the strip's top 14% (the brand band).
  'net'     box, brick, wrapper (a block). The flattened carton: a row of four faces [left | front | right | back]
            (widths d, w, d, w; height h), the top (w x d) above the front and the bottom (w x d) below it; the four
            corners are unused. Face directions: front u along +x, v along +z; right (+x face) u along +y; back u
            along -x; left u along -y; top u along +x, v along +y (its bottom edge meets the front's top edge); bottom
            u along +x, v along -y (its top edge meets the front's bottom edge). main is 'front' for a standing box,
            'top' for one that lies flat (a pizza, a block of halva): the big design is drawn on that face.
  'strip4'  bag_block (block-bottom bag): the four sides only, [left | front | right | back], widths d, w, d, w, height
            the bag's height. The bag's base is plain (its own plain material).
  'twoface' bag_crimp, pouch, packet: [front | back], each w wide and h tall (the bag as it stands; a packet that lies
            down is built standing and laid on its back, so its front faces up). front: u along +x; back: u along -x
            (as you see it from behind). The crimped seals at the ends are printed too (the panels' top and bottom).
  'gable'   carton (gable-top): the four sides [left | front | right | back] (d, w, d, w wide) up to where the roof
            starts (hb), and above them the roof: the front slope over the front, the back slope over the back, and
            the folded-in triangles over the sides. dims h includes the roof and the 12 mm sealed fin.
  'drum'    tub, tin_flat: the side band along the bottom (regions 'side', u round the pack as in 'wrap', its height
            set by the band's aspect), and above it two squares: 'lid' (left; the lid's disc is the circle inscribed
            in it, u along +x, v along +y) and 'base' (right; the underside, seen from below: u along +x, v along -y).
  'sticker' tray, vacuum, sleeve: one 2:1 printed sticker, regions {'sticker': (0, 0, 1, 1)}; lying on top of the
            film, u along +x, v along +y (its top edge to the back).

A window (clear film or a cut-out showing what is inside) is SHAPE[id]['window'] = (fu0, fv0, fu1, fv1), fractions of
the main face (or of the front panel, for bags), v up. The picture keeps that part free of print and draws a frame
round it; packkit makes the faces there glass_clear and puts the contents behind them.

PROPORTIONS: PROPS gives each pack kind its (w, d, h) proportions (w across, d front to back, h up; for round packs w =
d = the diameter); SHAPE[id] can give 'props' (and 'main', 'window', 'band', 'layout', 'texture', 'motif', 'weight')
for one good. pack_dims scales them so the longest side is the good's size. packkit builds the pack to those sizes, so
to change a good's proportions change them HERE (then run this for that id) and both agree.

OTHER HELPERS' PICTURES: if labels_b.py or labels_c.py sit next to this file, their MOTIFS = {id: draw_function} are
used for those goods' illustrations instead of the built-in one. draw_function(draw, box) or draw_function(draw, box,
good): draw is a PIL ImageDraw.Draw on an RGB picture (drawn at twice the final size, then halved, so shapes come out
smooth), box = (x0, y0, x1, y1) pixels to draw inside, good = the goods.py row (colours: good['raw'], good['label']).
They may also give SHAPES = {id: {...}} entries merged over SHAPE here (keep PIL imports inside functions, as packkit
imports this module in Blender, where there is no PIL).
"""
import os, sys, math, re, hashlib, importlib, inspect

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import goods as _goods  # noqa: E402

OUT = os.path.join(HERE, 'labels')
MAXPX = 1024
SS = 2                      # drawn at twice the size, then halved (smooth edges)
FONTDIR = r'C:\Windows\Fonts'

# ------------------------------------------------------------------------------------------------ shapes (shared)

LAYOUT = {'bag_block': 'strip4', 'bag_crimp': 'twoface', 'pouch': 'twoface', 'packet': 'twoface',
          'box': 'net', 'brick': 'net', 'wrapper': 'net', 'carton': 'gable',
          'tin': 'wrap', 'can': 'wrap', 'bottle': 'wrap', 'bottle_oil': 'wrap', 'bottle_pet': 'wrap', 'jar': 'wrap',
          'shaker': 'wrap', 'tube': 'wrap', 'pudding': 'wrap',
          'tub': 'drum', 'tin_flat': 'drum',
          'tray': 'sticker', 'vacuum': 'sticker', 'sleeve': 'sticker'}

# (w, d, h): across, front-to-back, up. Round packs: w = d = diameter. Scaled so the longest is the good's size.
PROPS = {'bag_block': (0.58, 0.32, 1.0), 'bag_crimp': (0.7, 0.2, 1.0), 'pouch': (0.72, 0.34, 1.0),
         'packet': (0.78, 0.2, 1.0), 'box': (0.68, 0.28, 1.0), 'brick': (1.0, 0.62, 0.34), 'wrapper': (1.0, 0.6, 0.3),
         'carton': (0.36, 0.36, 1.0), 'tin': (0.68, 0.68, 1.0), 'can': (0.57, 0.57, 1.0), 'bottle': (0.3, 0.3, 1.0),
         'bottle_oil': (0.3, 0.3, 1.0), 'bottle_pet': (0.3, 0.3, 1.0), 'jar': (0.72, 0.72, 1.0), 'shaker': (0.46, 0.46, 1.0),
         'tube': (1.0, 0.24, 0.24), 'pudding': (1.0, 1.0, 0.78), 'tub': (1.0, 1.0, 0.78), 'tin_flat': (1.0, 1.0, 0.32),
         'tray': (1.0, 0.7, 0.25), 'vacuum': (1.0, 0.66, 0.16), 'sleeve': (1.0, 1.0, 0.32)}

# label band of a wrap: fractions of the height (of the length, for a tube or roll lying along x)
BAND = {'tin': (0.085, 0.915), 'can': (0.1, 0.84), 'bottle': (0.07, 0.5), 'bottle_oil': (0.07, 0.46),
        'bottle_pet': (0.3, 0.62), 'jar': (0.13, 0.7), 'shaker': (0.1, 0.72), 'tube': (0.14, 0.84),
        'pudding': (0.06, 0.86), 'wrapper': (0.0, 1.0)}
DRUM = {'tub': (0.1, 0.86), 'tin_flat': (0.14, 0.86)}

# per-good shape and picture settings (see the docstring); other helpers' SHAPES are merged over these
SHAPE = {
    'jasmine_rice': dict(texture='woven'),
    'sticky_rice': dict(window=(0.16, 0.1, 0.84, 0.5)),
    'short_rice': dict(texture='paper'),
    'basmati_rice': dict(texture='woven'),
    'couscous': dict(props=(0.7, 0.3, 1.0)),
    'egg_noodles': dict(props=(1.0, 0.3, 0.62), window=(0.36, 0.12, 0.94, 0.7)),
    'rice_vermicelli': dict(window=(0.08, 0.06, 0.92, 0.64)),
    'soba': dict(props=(1.0, 0.36, 0.11), main='top', window=(0.22, 0.14, 0.97, 0.86)),
    'glass_noodles': dict(window=(0.08, 0.06, 0.92, 0.62)),
    'instant_noodles': dict(props=(0.8, 0.24, 1.0)),
    'spaghetti_wholewheat': dict(window=(0.2, 0.08, 0.8, 0.42)),
    'fresh_egg_noodles': dict(props=(1.0, 0.7, 0.3)),
    'udon': dict(props=(1.0, 0.68, 0.18)),
    'ho_fun': dict(props=(1.0, 0.7, 0.26)),
    'ramen': dict(props=(1.0, 0.68, 0.3)),
    'shanghai_noodles': dict(props=(1.0, 0.7, 0.28)),
    'tofu': dict(props=(1.0, 0.72, 0.34)),
    'dumpling_wrappers': dict(props=(1.0, 1.0, 0.3)),
    'wonton_wrappers': dict(props=(1.0, 1.0, 0.34)),
    'light_soy': dict(props=(0.28, 0.28, 1.0)),
    'dark_soy': dict(props=(0.28, 0.28, 1.0)),
    'oyster_sauce': dict(props=(0.4, 0.4, 1.0), band=(0.08, 0.56)),
    'sesame_oil': dict(props=(0.32, 0.32, 1.0), band=(0.06, 0.46)),
    'rice_vinegar': dict(props=(0.28, 0.28, 1.0)),
    'black_vinegar': dict(props=(0.28, 0.28, 1.0)),
    'shaoxing_wine': dict(props=(0.27, 0.27, 1.0), band=(0.08, 0.48)),
    'five_spice': dict(props=(0.7, 0.32, 1.0)),
    'star_anise': dict(props=(0.72, 0.34, 1.0), window=(0.1, 0.08, 0.9, 0.56)),
    'sichuan_pepper': dict(props=(0.72, 0.34, 1.0), window=(0.12, 0.08, 0.88, 0.5)),
    'dried_chillies': dict(props=(0.72, 0.34, 1.0), window=(0.1, 0.08, 0.9, 0.58)),
    'white_pepper': dict(props=(0.46, 0.46, 1.0)),
    'chilli_bean_paste': dict(props=(0.76, 0.76, 1.0)),
    'black_bean_sauce': dict(props=(0.76, 0.76, 1.0)),
    'chilli_oil': dict(props=(0.7, 0.7, 1.0), band=(0.2, 0.62)),
    'hoisin': dict(props=(0.66, 0.66, 1.0)),
    'plum_sauce': dict(props=(0.66, 0.66, 1.0)),
    'red_bean_paste': dict(props=(0.7, 0.7, 1.0)),
    'bamboo_shoots': dict(props=(0.68, 0.68, 1.0)),
    'water_chestnuts': dict(props=(0.68, 0.68, 1.0)),
    'jasmine_tea': dict(props=(0.72, 0.72, 1.0), band=(0.04, 0.74)),
    'glutinous_rice_flour': dict(props=(0.66, 0.2, 1.0)),
    'dried_shiitake': dict(props=(0.74, 0.36, 1.0), window=(0.1, 0.08, 0.9, 0.58)),
    'soy_milk': dict(props=(0.36, 0.36, 1.0)),
    'beansprouts': dict(props=(0.68, 0.22, 1.0), window=(0.06, 0.05, 0.94, 0.7)),
    'green_beans': dict(props=(1.0, 0.68, 0.3)),
    'dumplings_frozen': dict(props=(0.72, 0.2, 1.0), window=(0.22, 0.08, 0.78, 0.3)),
    'bao_buns': dict(props=(0.72, 0.22, 1.0), window=(0.22, 0.08, 0.78, 0.3)),
    'spring_rolls': dict(props=(1.0, 0.6, 0.2), main='top'),
    'prawn_crackers': dict(props=(0.7, 0.2, 1.0), window=(0.25, 0.08, 0.75, 0.3)),
    'milk_candy': dict(props=(0.72, 0.22, 1.0), window=(0.26, 0.08, 0.74, 0.3)),
}

_EXTRA = None


def _extras():
    """MOTIFS and SHAPES from labels_b.py / labels_c.py, if they are there."""
    global _EXTRA
    if _EXTRA is None:
        _EXTRA = dict(motifs={}, shapes={})
        for name in ('labels_b', 'labels_c'):
            if os.path.exists(os.path.join(HERE, name + '.py')):
                try:
                    mod = importlib.import_module(name)
                except Exception as e:          # (in Blender, without PIL, or broken: carry on without it)
                    print('[labels] could not use %s: %s' % (name, e))
                    continue
                _EXTRA['motifs'].update(getattr(mod, 'MOTIFS', {}) or {})
                _EXTRA['shapes'].update(getattr(mod, 'SHAPES', {}) or {})
    return _EXTRA


def goods():
    return _goods.by_id()


def good(item_id):
    gid = item_id[5:] if item_id.startswith('food_') else item_id
    return goods()[gid]


def shape(g):
    s = dict(SHAPE.get(g['id'], {}))
    s.update(_extras()['shapes'].get(g['id'], {}))
    return s


def is_roll(g):
    return g['pack'] == 'wrapper' and ' roll' in (' ' + g['p'])


def layout_kind(g):
    s = shape(g)
    if s.get('layout'):
        return s['layout']
    if is_roll(g):
        return 'wrap'
    return LAYOUT.get(g['pack'], 'sticker')


def pack_dims(g, w=None, d=None, h=None):
    """(w, d, h) metres of the pack: across, front to back, up (round: w = d = diameter; a tube or roll lies along x,
    w its length and d = h its thickness)."""
    s = shape(g)
    p = s.get('props') or ((1.0, 0.33, 0.33) if is_roll(g) else PROPS.get(g['pack'], (1.0, 0.7, 0.3)))
    k = g['size'] / max(p)
    out = [p[0] * k, p[1] * k, p[2] * k]
    for i, v in enumerate((w, d, h)):
        if v:
            out[i] = v
    return tuple(out)


def main_face(g, dims=None):
    s = shape(g)
    if s.get('main'):
        return s['main']
    w, d, h = dims or pack_dims(g)
    kind = layout_kind(g)
    if kind == 'net':
        return 'top' if (h < d * 1.15 and h < w * 0.6) else 'front'
    if kind in ('wrap', 'drum'):
        return 'strip' if kind == 'wrap' else 'lid'
    if kind == 'sticker':
        return 'sticker'
    return 'front'


def wrap_band(g, dims=None):
    """Where a wrap-around label sits: dict(r, z0, z1, perim, aspect) for upright packs; for a tube or a roll lying
    along x: dict(r, x0, x1, perim, aspect) with x measured from the pack's -x end (v runs along +x)."""
    w, d, h = dims or pack_dims(g)
    s = shape(g)
    lo, hi = s.get('band') or BAND.get(g['pack'], (0.1, 0.9))
    if g['pack'] == 'tube' or is_roll(g):
        r = d / 2
        perim = 2 * math.pi * r
        return dict(r=r, x0=lo * w, x1=hi * w, perim=perim, aspect=perim / max(1e-6, (hi - lo) * w))
    r = w / 2 * s.get('band_r', 1.0)
    perim = 2 * math.pi * r
    return dict(r=r, z0=lo * h, z1=hi * h, perim=perim, aspect=perim / max(1e-6, (hi - lo) * h))


def _px(aw, ah):
    k = MAXPX / max(aw, ah)
    return max(64, int(round(aw * k))), max(64, int(round(ah * k)))


def _norm(rects, TW, TH):
    return {k: (a / TW, b / TH, c / TW, e / TH) for k, (a, b, c, e) in rects.items()}


def layout(g, dims=None):
    """The picture's size and which part of it is which face (see the module docstring)."""
    w, d, h = dims or pack_dims(g)
    kind = layout_kind(g)
    s = shape(g)
    out = dict(kind=kind, dims=(w, d, h), main=main_face(g, (w, d, h)), window=s.get('window'))
    if kind == 'wrap':
        A = wrap_band(g, (w, d, h))['aspect']
        out['size'] = _px(A, 1.0)
        out['regions'] = {'strip': (0, 0, 1, 1)}
    elif kind == 'net':
        TW, TH = 2 * w + 2 * d, h + 2 * d
        out['size'] = _px(TW, TH)
        out['regions'] = _norm({'left': (0, d, d, d + h), 'front': (d, d, d + w, d + h), 'right': (d + w, d, 2 * d + w, d + h),
                                'back': (2 * d + w, d, TW, d + h), 'top': (d, d + h, d + w, TH), 'bottom': (d, 0, d + w, d)}, TW, TH)
    elif kind == 'strip4':
        TW = 2 * w + 2 * d
        out['size'] = _px(TW, h)
        out['regions'] = _norm({'left': (0, 0, d, h), 'front': (d, 0, d + w, h), 'right': (d + w, 0, 2 * d + w, h), 'back': (2 * d + w, 0, TW, h)}, TW, h)
    elif kind == 'twoface':
        out['size'] = _px(2 * w, h)
        out['regions'] = {'front': (0, 0, 0.5, 1), 'back': (0.5, 0, 1, 1)}
    elif kind == 'gable':
        S = d / 2 * math.sqrt(2)
        hb = h - d / 2 - 0.012
        TW, TH = 2 * w + 2 * d, hb + S
        out['size'] = _px(TW, TH)
        out['hb'] = hb
        out['regions'] = _norm({'left': (0, 0, d, hb), 'front': (d, 0, d + w, hb), 'right': (d + w, 0, 2 * d + w, hb), 'back': (2 * d + w, 0, TW, hb),
                                'front_slope': (d, hb, d + w, TH), 'back_slope': (2 * d + w, hb, TW, TH), 'left_gable': (0, hb, d, TH),
                                'right_gable': (d + w, hb, 2 * d + w, TH)}, TW, TH)
    elif kind == 'drum':
        lo, hi = s.get('band') or DRUM.get(g['pack'], (0.1, 0.9))
        A = math.pi * w / max(1e-6, (hi - lo) * h)
        Hs = 2.0 / A               # the picture is 2 wide: two unit squares over a side band 2/A tall
        TH = 1.0 + Hs
        out['size'] = _px(2.0, TH)
        f = Hs / TH
        out['regions'] = {'side': (0, 0, 1, f), 'lid': (0, f, 0.5, 1), 'base': (0.5, f, 1, 1)}
        out['band'] = (lo * h, hi * h)
    else:
        out['size'] = (MAXPX, MAXPX // 2)
        out['regions'] = {'sticker': (0, 0, 1, 1)}
    return out


# ------------------------------------------------------------------------------------------------ words

LANG = {'china': 'zh', 'brazil': 'pt', 'russia': 'ru', '': 'en'}

TXT = {
    'zh': dict(nutr='营养成分表', item='项目', per='每100克', per_l='每100毫升', nrv='NRV%', rows=['能量', '蛋白质', '脂肪', '碳水化合物', '钠'],
               ingr='配料：', store='贮存条件：请置于阴凉干燥处，避免阳光直射。开封后请密封保存。', cold='贮存条件：0–4°C冷藏保存，开封后请尽快食用。',
               frozen='贮存条件：-18°C以下冷冻保存，解冻后请勿再次冷冻。', made='生产商：{b}食品有限公司', addr='地址：广东省佛山市南海区桂城街道',
               licence='食品生产许可证编号：SC{n}', date='生产日期：见封口处', shelf='保质期：18个月', origin='产地：中国', std='产品标准号：GB/T {n}',
               badges=['精选', '优质', '传统工艺', '香浓', '正宗', '新品'], steps=['打开包装', '按需取用', '密封保存'], cook='食用方法',
               use='请于包装所示日期前食用', keep='冷藏', tel='客服热线：400-{n}'),
    'pt': dict(nutr='INFORMAÇÃO NUTRICIONAL', item='Porção de 100 g', per='100 g', per_l='100 ml', nrv='%VD*',
               rows=['Valor energético', 'Proteínas', 'Gorduras totais', 'Carboidratos', 'Sódio'], ingr='INGREDIENTES: ',
               store='Conservar em local seco e fresco. Após aberto, manter bem fechado.', cold='Manter refrigerado entre 0 °C e 5 °C.',
               frozen='Manter congelado a -18 °C ou mais frio.', made='Fabricado por {b} Alimentos Ltda.', addr='Rod. dos Bandeirantes, km 72 – Jundiaí – SP',
               licence='CNPJ 12.{n}/0001-90', date='Fabricação e validade: ver embalagem', shelf='Validade: 12 meses', origin='INDÚSTRIA BRASILEIRA',
               std='SAC 0800 {n}', badges=['Tipo 1', 'Qualidade', 'Tradicional', 'Novo!', 'Sabor de casa'], steps=['Abra a embalagem', 'Use à vontade', 'Feche bem'],
               cook='Modo de preparo', use='Consumir até: ver embalagem', keep='Refrigerado', tel='SAC 0800 {n}', gluten='NÃO CONTÉM GLÚTEN', gluten_yes='CONTÉM GLÚTEN'),
    'ru': dict(nutr='Пищевая ценность в 100 г', item='', per='100 г', per_l='100 мл', nrv='',
               rows=['Энерг. ценность', 'Белки', 'Жиры', 'Углеводы', 'Соль'], ingr='Состав: ',
               store='Хранить в сухом прохладном месте. После вскрытия хранить в холодильнике.', cold='Хранить при температуре от 0 до +6 °С.',
               frozen='Хранить при температуре не выше -18 °С.', made='Изготовитель: ООО «{b}»', addr='Россия, Тульская обл., г. Тула, ул. Садовая, д. 12',
               licence='ТУ 10.{n}-001-2023', date='Дата изготовления: см. на упаковке', shelf='Срок годности: 12 мес.', origin='Сделано в России',
               std='ГОСТ {n}', badges=['ГОСТ', 'Высший сорт', 'Классический', 'Новинка', 'Как у бабушки'], steps=['Вскройте упаковку', 'Используйте', 'Закройте плотно'],
               cook='Способ приготовления', use='Годен до: см. на упаковке', keep='Охлаждённый', tel='Горячая линия 8-800-{n}'),
    'en': dict(nutr='NUTRITION', item='Typical values', per='per 100g', per_l='per 100ml', nrv='%RI',
               rows=['Energy', 'Protein', 'Fat', 'Carbohydrate', 'Salt'], ingr='INGREDIENTS: ',
               store='Store in a cool, dry place. Once opened, keep sealed.', cold='Keep refrigerated below 5°C. Use within 2 days of opening.',
               frozen='Keep frozen at -18°C or colder. Do not refreeze once defrosted.', made='Packed for {b}, Together Lane, Hollybrook HB1 2RB.',
               addr='Product of the EU, packed in the UK.', licence='Batch {n}', date='Best before: see top of pack.', shelf='', origin='Packed in the UK',
               std='Customer care 0800 {n}', badges=['Quality', 'Since 1952', 'Our best', 'New!', 'Value'], steps=['Open', 'Use as needed', 'Reseal'],
               cook='Cooking', use='Use by: see front of pack', keep='Keep chilled', tel='Customer care 0800 {n}'),
}

ZH_INGR = {'carb': '{n}', 'noodle': '小麦粉、水、鸡蛋、食用盐、碳酸钠', 'tofu': '水、非转基因大豆、凝固剂（氯化镁、硫酸钙）',
           'sauce': '水、非转基因大豆、小麦、食用盐、白砂糖、酵母抽提物', 'spice': '{n}', 'herb': '{n}', 'oil': '芝麻',
           'bean': '红小豆、白砂糖、水、植物油', 'veg': '{n}、水、食用盐、柠檬酸', 'drink': '水、非转基因大豆、白砂糖',
           'snack': '木薯淀粉、虾仁、白砂糖、食用盐', 'sweet': '白砂糖、全脂乳粉、麦芽糖浆、奶油', 'meat': '猪肉、白菜、小麦粉、水、酱油、葱、姜'}
PT_INGR = {'carb': '{n}', 'bean': '{n}', 'sweet': 'açúcar, leite, {n}', 'dairy': 'leite pasteurizado, sal, fermento lácteo', 'meat': 'carne bovina, sal',
           'drink': '{n}', 'oil': '{n}', 'veg': '{n}, água e sal', 'snack': 'amendoim, açúcar, sal', 'sauce': 'água, {n}, sal', 'fruit': '{n}'}
RU_INGR = {'carb': '{n}', 'dairy': 'молоко нормализованное, закваска', 'meat': 'свинина, говядина, соль, специи', 'fish': 'рыба, масло подсолнечное, соль',
           'veg': '{n}, вода, соль, уксус, укроп', 'sweet': 'сахар, мука пшеничная, мёд', 'snack': 'мука пшеничная, сахар, мак', 'sauce': 'вода, горчичный порошок, сахар, соль',
           'oil': 'масло подсолнечное нерафинированное', 'drink': 'вода, клюква, сахар'}
EN_INGR = {'carb': '{n}', 'noodle': 'durum wheat semolina, water', 'veg': '{n}', 'bean': '{n}, water', 'sauce': 'tomatoes, sugar, spirit vinegar, salt',
           'spice': '{n}', 'herb': '{n}', 'sweet': 'sugar, glucose syrup, {n}', 'snack': 'potatoes, sunflower oil, salt', 'drink': '{n}',
           'meat': 'British pork (90%), water, rusk, salt, herbs', 'fish': '{n} (fish), water, salt', 'dairy': 'milk, cream', 'oil': '{n}', 'fruit': '{n}', 'nut': '{n}'}

NUTR = {'carb': (350, 7.0, 0.8, 78, 5), 'noodle': (355, 11, 1.6, 72, 300), 'bean': (330, 21, 1.4, 60, 10), 'tofu': (120, 13, 7.0, 2.0, 5),
        'sauce': (70, 6, 0.1, 9, 5600), 'spice': (300, 10, 8, 50, 40), 'herb': (250, 10, 5, 45, 50), 'oil': (899, 0, 99.9, 0, 0),
        'sweet': (390, 3, 10, 72, 80), 'snack': (510, 6, 28, 58, 500), 'drink': (42, 3, 1.6, 3, 20), 'dairy': (210, 8, 16, 4, 90),
        'veg': (28, 2, 0.2, 5, 20), 'fruit': (52, 0.5, 0.2, 12, 1), 'meat': (230, 19, 16, 1.5, 700), 'fish': (190, 21, 11, 0, 500),
        'nut': (600, 22, 50, 12, 5), 'egg': (143, 13, 10, 0.7, 140)}


def lang(g):
    return LANG.get(g['origin'], 'en')


def _h(g, k=''):
    return int(hashlib.md5((g['id'] + k).encode('utf-8')).hexdigest(), 16)


def weight_text(g):
    """'500 g', '1 l' ... from the row (or a fitting default), in the label's language."""
    s = shape(g)
    m = re.search(r'(\d+(?:[.,]\d+)?)\s*(kg|g|ml|l)\b', g['p'])
    if s.get('weight'):
        q, unit = s['weight']
    elif m:
        q, unit = m.group(1), m.group(2)
    else:
        q, unit = _default_weight(g)
    q = str(q)
    lg = lang(g)
    if unit == 'pack':                                   # things sold by the count (crackers), not by weight
        return {'zh': q + '件装', 'pt': q + ' unidades', 'ru': q + ' шт.'}.get(lg, 'Pack of ' + q)
    liquid = unit in ('ml', 'l')
    if lg == 'zh':
        u = {'g': '克', 'kg': '千克', 'ml': '毫升', 'l': '升'}[unit]
        return '净含量：' + q + u
    if lg == 'pt':
        return ('CONTEÚDO ' if liquid else 'PESO LÍQUIDO ') + q.replace('.', ',') + ' ' + ({'l': 'L'}.get(unit, unit))
    if lg == 'ru':
        u = {'g': 'г', 'kg': 'кг', 'ml': 'мл', 'l': 'л'}[unit]
        return ('Объём ' if liquid else 'Масса нетто ') + q.replace('.', ',') + ' ' + u
    return q + {'g': 'g', 'kg': 'kg', 'ml': 'ml', 'l': 'L'}[unit] + ' \u212e'


def _default_weight(g):
    pk, kd, gid = g['pack'], g['kind'], g['id']
    table = {'bamboo_shoots': (227, 'g'), 'water_chestnuts': (227, 'g'), 'jasmine_tea': (100, 'g'), 'red_bean_paste': (500, 'g'),
             'oyster_sauce': (510, 'g'), 'sesame_oil': (150, 'ml'), 'shaoxing_wine': (640, 'ml'), 'rice_vinegar': (500, 'ml'),
             'black_vinegar': (550, 'ml'), 'five_spice': (50, 'g'), 'star_anise': (50, 'g'), 'sichuan_pepper': (50, 'g'),
             'dried_chillies': (100, 'g'), 'dried_shiitake': (100, 'g'), 'white_pepper': (50, 'g'), 'chilli_bean_paste': (300, 'g'),
             'hoisin': (240, 'g'), 'black_bean_sauce': (280, 'g'), 'chilli_oil': (210, 'g'), 'plum_sauce': (240, 'g'),
             'rice_vermicelli': (400, 'g'), 'glass_noodles': (250, 'g'), 'soba': (300, 'g'), 'instant_noodles': (110, 'g'),
             'fresh_egg_noodles': (400, 'g'), 'udon': (200, 'g'), 'ho_fun': (500, 'g'), 'ramen': (300, 'g'), 'shanghai_noodles': (400, 'g'),
             'tofu': (400, 'g'), 'dumpling_wrappers': (300, 'g'), 'wonton_wrappers': (250, 'g'), 'beansprouts': (300, 'g'), 'green_beans': (220, 'g'),
             'dumplings_frozen': (500, 'g'), 'bao_buns': (360, 'g'), 'spring_rolls': (300, 'g'), 'prawn_crackers': (200, 'g'), 'milk_candy': (227, 'g'),
             'soy_milk': (1, 'l')}
    if gid in table:
        return table[gid]
    return {'bag_block': (1, 'kg'), 'bag_crimp': (500, 'g'), 'pouch': (100, 'g'), 'packet': (100, 'g'), 'box': (500, 'g'), 'brick': (250, 'g'),
            'wrapper': (250, 'g'), 'carton': (1, 'l'), 'tin': (400, 'g'), 'tin_flat': (160, 'g'), 'jar': (340, 'g'), 'bottle': (500, 'ml'),
            'bottle_oil': (1, 'l'), 'bottle_pet': (1, 'l'), 'can': (330, 'ml'), 'tub': (500, 'g'), 'tray': (400, 'g'), 'vacuum': (300, 'g'),
            'tube': (200, 'g'), 'shaker': (40, 'g'), 'sleeve': (300, 'g'), 'pudding': (454, 'g')}.get(pk, (250, 'g'))


def ingredients(g):
    lg, L = lang(g), g['label']
    n = L['native'] if lg != 'en' else g['name']
    kd = g['kind']
    if lg == 'zh':
        kd2 = 'meat' if g['form'] == 'dumpling' else kd
        s = ZH_INGR.get(kd2, '{n}').format(n=n)
    elif lg == 'pt':
        s = PT_INGR.get(kd, '{n}').format(n=n.lower())
    elif lg == 'ru':
        s = RU_INGR.get(kd, '{n}').format(n=n.lower())
    else:
        s = EN_INGR.get(kd, '{n}').format(n=n)
    return TXT[lg]['ingr'] + s[:1].upper() + s[1:] + ('。' if lg == 'zh' else '.')


def brand_parts(b):
    """'玉桥 Jade Bridge' -> ('玉桥', 'JADE BRIDGE'); 'Sabiá' -> ('Sabiá', '')."""
    m = re.match(r'^([\u3400-\u9fff]+)\s+(.+)$', b)
    if m:
        return m.group(1), m.group(2).upper()
    return b, ''


# ------------------------------------------------------------------------------------------------ drawing helpers
# (everything below needs PIL, imported when a picture is made)

def _pil():
    from PIL import Image, ImageDraw, ImageFont, ImageFilter
    return Image, ImageDraw, ImageFont, ImageFilter


_FONTS = {}


def font(lg, size, weight='bold', family=None):
    """A font for this language. weight: 'regular', 'bold', 'black'. family: 'sans' (Arial), 'serif' (Georgia), 'ui' (Segoe)."""
    Image, ImageDraw, ImageFont, _ = _pil()
    size = max(6, int(size))
    key = (lg, size, weight, family)
    if key in _FONTS:
        return _FONTS[key]
    if lg == 'zh':
        f = ImageFont.truetype(os.path.join(FONTDIR, 'NotoSerifSC-VF.ttf' if family == 'serif' else 'NotoSansSC-VF.ttf'), size)
        try:
            f.set_variation_by_name({'regular': 'Regular', 'bold': 'Bold', 'black': 'Black' if family != 'serif' else 'Bold'}[weight].encode())
        except Exception:
            try:
                f.set_variation_by_axes([{'regular': 400, 'bold': 700, 'black': 900}[weight]])
            except Exception:
                pass
    else:
        fam = family or 'sans'
        name = {('sans', 'regular'): 'arial.ttf', ('sans', 'bold'): 'arialbd.ttf', ('sans', 'black'): 'arialbd.ttf',
                ('serif', 'regular'): 'georgia.ttf', ('serif', 'bold'): 'georgiab.ttf', ('serif', 'black'): 'georgiab.ttf',
                ('ui', 'regular'): 'segoeui.ttf', ('ui', 'bold'): 'segoeuib.ttf', ('ui', 'black'): 'segoeuib.ttf',
                ('script', 'regular'): 'segoepr.ttf', ('script', 'bold'): 'segoeprb.ttf', ('script', 'black'): 'segoeprb.ttf'}[(fam, weight)]
        f = ImageFont.truetype(os.path.join(FONTDIR, name), size)
    _FONTS[key] = f
    return f


def rgb(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


def mix(a, b, t):
    return tuple(int(round(a[i] + (b[i] - a[i]) * t)) for i in range(3))


def dark(c, t):
    return mix(c, (0, 0, 0), t)


def light(c, t):
    return mix(c, (255, 255, 255), t)


def lum(c):
    return 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]


def contrast(c, a=(30, 26, 24), b=(255, 255, 255)):
    return a if lum(c) > 150 else b


def text_size(d, s, f):
    x0, y0, x1, y1 = d.textbbox((0, 0), s, font=f)
    return x1 - x0, y1 - y0


def fit(d, s, lg, maxw, maxh, weight='bold', family=None, start=None):
    """The biggest font (of this kind) in which s fits maxw x maxh."""
    hi = int(start or maxh * 1.1)
    lo = 6
    best = font(lg, lo, weight, family)
    while lo <= hi:
        mid = (lo + hi) // 2
        f = font(lg, mid, weight, family)
        w, h = text_size(d, s, f)
        if w <= maxw and h <= maxh:
            best, lo = f, mid + 1
        else:
            hi = mid - 1
    return best


def put(d, s, lg, box, fill, weight='bold', family=None, anchor='mm', stroke=0, stroke_fill=None, maxsize=None):
    """Write s as big as fits in box (x0, y0, x1, y1), centred (or anchored: 'lm' left middle...)."""
    x0, y0, x1, y1 = box
    if x1 - x0 < 4 or y1 - y0 < 4 or not s:
        return None
    f = fit(d, s, lg, (x1 - x0) - stroke * 2, (y1 - y0) - stroke * 2, weight, family, start=maxsize)
    if maxsize and f.size > maxsize:
        f = font(lg, maxsize, weight, family)
    ax = {'l': x0 + stroke, 'm': (x0 + x1) / 2, 'r': x1 - stroke}[anchor[0]]
    d.text((ax, (y0 + y1) / 2), s, font=f, fill=fill, anchor=anchor[0] + 'm', stroke_width=stroke, stroke_fill=stroke_fill)
    return f


def wrap_lines(d, s, f, maxw):
    """Break s into lines no wider than maxw (by words, or by characters for Chinese)."""
    cjk = re.search(r'[\u3400-\u9fff]', s) is not None
    units = list(s) if cjk else s.split(' ')
    lines, cur = [], ''
    for u in units:
        t = (cur + u) if cjk else ((cur + ' ' + u) if cur else u)
        if text_size(d, t, f)[0] <= maxw or not cur:
            cur = t
        else:
            lines.append(cur)
            cur = u
    if cur:
        lines.append(cur)
    return lines


def para(d, s, lg, box, fill, size, weight='regular', gap=1.25):
    """A paragraph of small print in box; returns the y it ended at."""
    x0, y0, x1, y1 = box
    f = font(lg, size, weight)
    y = y0
    for line in wrap_lines(d, s, f, x1 - x0):
        if y + size > y1:
            break
        d.text((x0, y), line, font=f, fill=fill)
        y += size * gap
    return y


def vtext(d, s, lg, box, fill, weight='black', stroke=0, stroke_fill=None):
    """Chinese written top to bottom, one character under another, as big as fits."""
    x0, y0, x1, y1 = box
    n = max(1, len(s))
    size = min((x1 - x0) * 0.95, (y1 - y0) / n / 1.04)
    f = font(lg, size, weight)
    for i, ch in enumerate(s):
        cy = y0 + (y1 - y0) * (i + 0.5) / n
        d.text(((x0 + x1) / 2, cy), ch, font=f, fill=fill, anchor='mm', stroke_width=stroke, stroke_fill=stroke_fill)


def ell(d, cx, cy, rx, ry, fill=None, outline=None, width=1, rot=0.0, n=40):
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    pts = []
    for k in range(n):
        a = 2 * math.pi * k / n
        x, y = rx * math.cos(a), ry * math.sin(a)
        pts.append((cx + x * c - y * s, cy + x * s + y * c))
    d.polygon(pts, fill=fill, outline=outline, width=width)
    return pts


def lens(d, cx, cy, L, W, rot, fill, outline=None, width=1, n=16):
    """A pointed leaf / pod shape, length L, width W, turned rot degrees."""
    c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
    pts = []
    for k in range(n + 1):
        t = k / n
        x, y = (t - 0.5) * L, math.sin(math.pi * t) * W / 2
        pts.append((cx + x * c - y * s, cy + x * s + y * c))
    for k in range(n - 1, 0, -1):
        t = k / n
        x, y = (t - 0.5) * L, -math.sin(math.pi * t) * W / 2
        pts.append((cx + x * c - y * s, cy + x * s + y * c))
    d.polygon(pts, fill=fill, outline=outline, width=width)


def curve_band(d, pts, w0, w1, fill, outline=None, width=1):
    """A shape along a centre line, from width w0 to w1 (a chilli, a bean pod, a noodle)."""
    n = len(pts)
    L, R = [], []
    for i, (x, y) in enumerate(pts):
        a = pts[max(i - 1, 0)]
        b = pts[min(i + 1, n - 1)]
        tx, ty = b[0] - a[0], b[1] - a[1]
        l = math.hypot(tx, ty) or 1
        nx, ny = -ty / l, tx / l
        t = i / max(1, n - 1)
        w = (w0 + (w1 - w0) * t) / 2 * (math.sin(math.pi * min(1, t * 1.6 + 0.12)) ** 0.35 if w1 < w0 * 0.3 else 1)
        L.append((x + nx * w, y + ny * w))
        R.append((x - nx * w, y - ny * w))
    d.polygon(L + R[::-1], fill=fill, outline=outline, width=width)


def wave(d, x0, x1, y, amp, period, fill, width, phase=0.0):
    pts = []
    n = max(8, int((x1 - x0) / max(2, period / 8)))
    for k in range(n + 1):
        x = x0 + (x1 - x0) * k / n
        pts.append((x, y + amp * math.sin(2 * math.pi * (x - x0) / period + phase)))
    d.line(pts, fill=fill, width=width, joint='curve')


class Rng:
    def __init__(self, seed):
        self.s = seed & 0x7fffffff or 1

    def r(self):
        self.s = (self.s * 1103515245 + 12345) & 0x7fffffff
        return self.s / 0x7fffffff

    def u(self, a, b):
        return a + (b - a) * self.r()


# ------------------------------------------------------------------------------------------------ pictures of what is inside

def _bx(box):
    x0, y0, x1, y1 = box
    w, h = x1 - x0, y1 - y0
    S = min(w, h)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    return x0, y0, x1, y1, w, h, S, cx, cy


def _bowl(d, cx, cy, S, colour=(250, 248, 242), band=(60, 100, 170), inside=None):
    """A Chinese rice bowl seen a little from above; cy is the rim's middle. Returns the rim's half width."""
    rw, rh = S * 0.4, S * 0.1
    body = [(cx - rw, cy)]
    for k in range(21):
        a = math.pi * k / 20
        body.append((cx - rw * math.cos(a) * (0.98 - 0.25 * math.sin(a) ** 4), cy + S * 0.3 * math.sin(a) ** 0.8))
    d.polygon(body, fill=colour, outline=dark(colour, 0.35), width=max(1, int(S / 90)))
    d.rectangle((cx - S * 0.1, cy + S * 0.28, cx + S * 0.1, cy + S * 0.33), fill=dark(colour, 0.12))
    d.line([(cx - rw * 0.93, cy + S * 0.07), (cx + rw * 0.93, cy + S * 0.07)], fill=band, width=max(2, int(S / 40)))
    for k in range(5):                          # little blue flowers round the bowl
        x = cx - rw * 0.6 + k * rw * 0.3
        ell(d, x, cy + S * 0.15, S * 0.025, S * 0.025, fill=band)
    ell(d, cx, cy, rw, rh, fill=inside or dark(colour, 0.1), outline=dark(colour, 0.35), width=max(1, int(S / 90)))
    return rw


def m_rice_bowl(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    raw = rgb(g['raw'])
    cy += S * 0.06
    rw = _bowl(d, cx, cy, S)
    # the heap of rice above the rim
    ell(d, cx, cy - S * 0.02, rw * 0.97, S * 0.15, fill=light(raw, 0.2), outline=dark(raw, 0.25), width=max(1, int(S / 120)))
    r = Rng(_h(g))
    for k in range(70):
        a = r.u(0, 2 * math.pi)
        rr = math.sqrt(r.r())
        x = cx + math.cos(a) * rr * rw * 0.85
        y = cy - S * 0.03 + math.sin(a) * rr * S * 0.11
        ell(d, x, y, S * 0.022, S * 0.009, fill=light(raw, 0.5), outline=dark(raw, 0.2), width=1, rot=r.u(0, 180), n=12)
    # chopsticks resting across
    for dx in (0, S * 0.05):
        d.line([(cx - S * 0.45 + dx, cy - S * 0.32), (cx + S * 0.25 + dx, cy - S * 0.02)], fill=(150, 40, 40), width=max(3, int(S / 30)))
    # an ear of rice beside it
    _ear(d, x0 + w * 0.12, y1 - h * 0.08, S * 0.55, -30, (214, 170, 70))


def _ear(d, bx, by, L, rot, colour):
    c, s = math.cos(math.radians(rot - 90)), math.sin(math.radians(rot - 90))
    tip = (bx + c * L, by + s * L)
    d.line([(bx, by), tip], fill=dark(colour, 0.3), width=max(2, int(L / 60)))
    for k in range(8):
        t = 0.35 + k * 0.08
        px, py = bx + c * L * t, by + s * L * t
        for side in (-1, 1):
            lens(d, px + side * L * 0.04 * -s, py + side * L * 0.04 * c, L * 0.12, L * 0.055, rot - 90 + side * 30, colour, dark(colour, 0.35))
            d.line([(px + side * L * 0.06 * -s, py + side * L * 0.06 * c), (px + side * L * 0.06 * -s + c * L * 0.12, py + side * L * 0.06 * c + s * L * 0.12)],
                   fill=dark(colour, 0.2), width=1)


def m_wheat(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    for k, rot in enumerate((-18, 0, 18)):
        _ear(d, cx + (k - 1) * S * 0.08, y1 - h * 0.05, S * 0.85, rot, (222, 178, 80))


def m_grains(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    raw = rgb(g['raw'])
    pile = [(cx - S * 0.45, cy + S * 0.3)]
    for k in range(21):
        a = math.pi * k / 20
        pile.append((cx - S * 0.45 * math.cos(a), cy + S * 0.3 - S * 0.38 * math.sin(a) ** 0.9))
    d.polygon(pile, fill=raw, outline=dark(raw, 0.3), width=max(1, int(S / 100)))
    r = Rng(_h(g, 'g'))
    for k in range(90):
        a = r.u(0.05, math.pi - 0.05)
        rr = math.sqrt(r.r())
        x = cx - S * 0.42 * math.cos(a) * rr
        y = cy + S * 0.3 - S * 0.35 * math.sin(a) * rr
        ell(d, x, y, S * 0.025, S * 0.012, fill=light(raw, 0.25), outline=dark(raw, 0.3), rot=r.u(0, 180), n=12)
    _ear(d, cx + S * 0.38, cy + S * 0.36, S * 0.6, 25, (214, 170, 70))


def m_noodle_bowl(d, box, g, topping='beef'):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    raw = rgb(g['raw'])
    cy += S * 0.1
    rw = _bowl(d, cx, cy, S, colour=(250, 246, 236), band=(190, 40, 40), inside=(170, 90, 50) if topping == 'beef' else (238, 214, 170))
    r = Rng(_h(g, 'n'))
    for k in range(9):                              # noodles in the soup
        yy = cy - S * 0.05 + k * S * 0.012
        wave(d, cx - rw * 0.8, cx + rw * 0.8, yy, S * 0.012, S * 0.09, light(raw, 0.1), max(2, int(S / 70)), phase=k)
    if topping == 'beef':
        for k in range(3):
            ell(d, cx - rw * 0.45 + k * rw * 0.42, cy - S * 0.02, S * 0.07, S * 0.035, fill=(120, 60, 35), outline=(80, 40, 25), rot=r.u(-20, 20))
    elif topping == 'ramen':
        ell(d, cx + rw * 0.4, cy - S * 0.01, S * 0.07, S * 0.05, fill=(250, 248, 240), outline=(200, 190, 170))
        ell(d, cx + rw * 0.4, cy - S * 0.01, S * 0.035, S * 0.025, fill=(245, 170, 40))
        ell(d, cx - rw * 0.35, cy - S * 0.02, S * 0.06, S * 0.04, fill=(250, 245, 245), outline=(220, 120, 150))
        d.arc((cx - rw * 0.35 - S * 0.03, cy - S * 0.04, cx - rw * 0.35 + S * 0.03, cy), 0, 300, fill=(230, 100, 140), width=max(2, int(S / 80)))
        d.polygon([(cx - S * 0.02, cy - S * 0.2), (cx + S * 0.08, cy - S * 0.19), (cx + S * 0.07, cy - S * 0.02), (cx - S * 0.03, cy - S * 0.03)], fill=(40, 60, 40))
    for k in range(6):                              # spring onion
        ell(d, cx - rw * 0.2 + r.u(-1, 1) * rw * 0.5, cy - S * 0.03 + r.u(-1, 1) * S * 0.03, S * 0.016, S * 0.01, fill=(110, 170, 70), outline=(60, 110, 40))
    # chopsticks lifting some noodles
    d.line([(cx + S * 0.05, cy - S * 0.03), (cx + S * 0.42, cy - S * 0.45)], fill=(120, 70, 40), width=max(3, int(S / 32)))
    d.line([(cx + S * 0.1, cy - S * 0.02), (cx + S * 0.47, cy - S * 0.42)], fill=(120, 70, 40), width=max(3, int(S / 32)))
    for k in range(5):
        pts = []
        for j in range(12):
            t = j / 11
            pts.append((cx + S * 0.08 + k * S * 0.012 + math.sin(t * 9 + k) * S * 0.012, cy - S * 0.04 - t * S * 0.22))
        d.line(pts, fill=light(raw, 0.15), width=max(2, int(S / 70)), joint='curve')
    _steam(d, cx - S * 0.2, cy - S * 0.2, S)


def _steam(d, x, y, S, n=3, colour=(255, 255, 255)):
    for k in range(n):
        pts = [(x + k * S * 0.07 + math.sin(t * 6.3) * S * 0.02, y - t * S * 0.2) for t in [j / 10 for j in range(11)]]
        d.line(pts, fill=colour, width=max(2, int(S / 60)), joint='curve')


def m_ramen(d, box, g):
    m_noodle_bowl(d, box, g, topping='ramen')


def m_udon(d, box, g):
    m_noodle_bowl(d, box, g, topping='udon')


def m_nest(d, box, g, n=3):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    raw = rgb(g['raw'])
    r = Rng(_h(g, 'nest'))
    spots = [(cx - S * 0.22, cy + S * 0.08), (cx + S * 0.22, cy + S * 0.08), (cx, cy - S * 0.14)][:n]
    for (nx, ny) in spots:
        R = S * 0.24
        ell(d, nx, ny, R, R * 0.8, fill=dark(raw, 0.08), outline=dark(raw, 0.35), width=max(1, int(S / 100)))
        for k in range(22):
            rr = R * r.u(0.2, 0.95)
            a0 = r.u(0, 360)
            d.arc((nx - rr, ny - rr * 0.8, nx + rr, ny + rr * 0.8), a0, a0 + r.u(90, 260), fill=light(raw, r.u(0.05, 0.4)), width=max(2, int(S / 80)))


def m_skein(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    raw = rgb(g['raw'])
    clear = g['id'] == 'glass_noodles'
    for k, (ox, oy, rot) in enumerate(((-0.18, 0.05, -10), (0.16, -0.06, 12))):
        px, py = cx + ox * S, cy + oy * S
        ell(d, px, py, S * 0.2, S * 0.32, fill=light(raw, 0.2) if not clear else (236, 242, 240), outline=dark(raw, 0.3), rot=rot)
        for j in range(12):
            t = (j - 5.5) / 6
            q = [(px + t * S * 0.17 + math.sin(u * 7 + j) * S * 0.01, py - S * 0.3 + u * S * 0.6) for u in [i / 12 for i in range(13)]]
            d.line(q, fill=dark(raw, 0.12) if not clear else (200, 214, 214), width=max(1, int(S / 110)))
        d.rectangle((px - S * 0.19, py - S * 0.03, px + S * 0.19, py + S * 0.03), fill=(200, 40, 40))


def m_chilli(d, box, g, n=3):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    red = rgb(g['raw']) if g['kind'] in ('veg', 'spice', 'herb') else (200, 40, 30)
    for k in range(n):
        ox = (k - (n - 1) / 2) * S * 0.2
        rot = (k - (n - 1) / 2) * 0.35
        pts = []
        for j in range(14):
            t = j / 13
            x = cx + ox + math.sin(rot) * (t - 0.4) * S * 0.7 + math.sin(t * 2.6) * S * 0.12
            y = cy - S * 0.32 + t * S * 0.72
            pts.append((x, y))
        curve_band(d, pts, S * 0.13, S * 0.01, red, dark(red, 0.35), max(1, int(S / 90)))
        d.line([(p[0] - S * 0.02, p[1]) for p in pts[2:8]], fill=light(red, 0.4), width=max(2, int(S / 60)))
        top = pts[0]
        ell(d, top[0], top[1], S * 0.07, S * 0.035, fill=(70, 120, 50))
        d.line([top, (top[0] + S * 0.05, top[1] - S * 0.08)], fill=(70, 120, 50), width=max(3, int(S / 35)))


def m_beans(d, box, g, colour=None, n=14):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = colour or rgb(g['raw'])
    r = Rng(_h(g, 'b'))
    for k in range(n):
        a = r.u(0, 2 * math.pi)
        rr = math.sqrt(r.r()) * S * 0.33
        x, y = cx + math.cos(a) * rr, cy + math.sin(a) * rr * 0.75
        rot = r.u(0, 180)
        ell(d, x, y, S * 0.085, S * 0.055, fill=c, outline=dark(c, 0.4), width=max(1, int(S / 100)), rot=rot)
        ell(d, x - S * 0.02, y - S * 0.015, S * 0.03, S * 0.012, fill=light(c, 0.45), rot=rot)


def m_soybeans(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    pod = (120, 160, 70)
    pts = [(cx - S * 0.4 + t * S * 0.8, cy - S * 0.15 - math.sin(t * math.pi) * S * 0.1) for t in [j / 10 for j in range(11)]]
    curve_band(d, pts, S * 0.16, S * 0.16, pod, dark(pod, 0.35), 2)
    for k in range(3):
        ell(d, cx - S * 0.22 + k * S * 0.22, cy - S * 0.22, S * 0.07, S * 0.055, fill=light(pod, 0.25))
    r = Rng(_h(g, 's'))
    for k in range(9):
        x, y = cx + r.u(-0.35, 0.35) * S, cy + r.u(0.05, 0.38) * S
        ell(d, x, y, S * 0.07, S * 0.065, fill=(238, 214, 150), outline=(170, 140, 80), width=2)
        ell(d, x - S * 0.02, y - S * 0.02, S * 0.02, S * 0.015, fill=(250, 238, 200))


def m_fish(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    body = (120, 150, 190) if lum(c) > 200 else c
    d.polygon([(cx + S * 0.28, cy), (cx + S * 0.48, cy - S * 0.16), (cx + S * 0.44, cy), (cx + S * 0.48, cy + S * 0.16)], fill=dark(body, 0.15))
    ell(d, cx - S * 0.05, cy, S * 0.36, S * 0.17, fill=body, outline=dark(body, 0.4), width=2)
    for k in range(5):
        for j in range(2):
            d.arc((cx - S * 0.1 + k * S * 0.07, cy - S * 0.06 + j * S * 0.06, cx - S * 0.04 + k * S * 0.07, cy + j * S * 0.06), 270, 90, fill=dark(body, 0.25), width=1)
    ell(d, cx - S * 0.28, cy - S * 0.04, S * 0.03, S * 0.03, fill=(255, 255, 255))
    ell(d, cx - S * 0.28, cy - S * 0.04, S * 0.015, S * 0.015, fill=(20, 20, 20))
    d.arc((cx - S * 0.26, cy - S * 0.12, cx - S * 0.12, cy + S * 0.12), 300, 60, fill=dark(body, 0.4), width=2)
    for k in range(3):
        wave(d, cx - S * 0.45, cx + S * 0.45, cy + S * 0.28 + k * S * 0.05, S * 0.015, S * 0.15, (80, 140, 200), 2, phase=k)


def m_leaf(d, box, g, colour=None):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = colour or ((90, 150, 70) if lum(rgb(g['raw'])) > 200 or g['kind'] not in ('herb', 'veg') else rgb(g['raw']))
    d.line([(cx, cy + S * 0.4), (cx + S * 0.05, cy - S * 0.38)], fill=dark(c, 0.3), width=max(2, int(S / 50)))
    for k in range(5):
        t = 0.15 + k * 0.17
        px, py = cx + S * 0.05 * t, cy + S * 0.4 - t * S * 0.78
        for side in (-1, 1):
            lens(d, px + side * S * 0.12, py + S * 0.02, S * 0.26, S * 0.1, side * 28 + (0 if side > 0 else 180), c, dark(c, 0.35), 2)


def m_cow(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    d.ellipse((cx - S * 0.5, cy + S * 0.2, cx + S * 0.5, cy + S * 0.36), fill=(120, 180, 90))
    body = (cx - S * 0.3, cy - S * 0.08, cx + S * 0.22, cy + S * 0.18)
    for lx in (cx - S * 0.25, cx - S * 0.14, cx + S * 0.08, cx + S * 0.17):
        d.rectangle((lx, cy + S * 0.1, lx + S * 0.05, cy + S * 0.28), fill=(250, 250, 248), outline=(60, 60, 60), width=2)
        d.rectangle((lx, cy + S * 0.25, lx + S * 0.05, cy + S * 0.28), fill=(60, 50, 45))
    d.rounded_rectangle(body, radius=S * 0.1, fill=(252, 252, 250), outline=(60, 60, 60), width=2)
    ell(d, cx - S * 0.12, cy + S * 0.0, S * 0.08, S * 0.06, fill=(40, 40, 40))
    ell(d, cx + S * 0.08, cy + S * 0.08, S * 0.06, S * 0.05, fill=(40, 40, 40))
    ell(d, cx - S * 0.02, cy + S * 0.17, S * 0.05, S * 0.025, fill=(245, 170, 180))
    ell(d, cx + S * 0.3, cy - S * 0.1, S * 0.1, S * 0.12, fill=(252, 252, 250), outline=(60, 60, 60), width=2)
    ell(d, cx + S * 0.33, cy - S * 0.01, S * 0.08, S * 0.05, fill=(245, 180, 180), outline=(60, 60, 60), width=1)
    for s in (-1, 1):
        d.polygon([(cx + S * 0.3 + s * S * 0.05, cy - S * 0.2), (cx + S * 0.3 + s * S * 0.09, cy - S * 0.3), (cx + S * 0.3 + s * S * 0.08, cy - S * 0.19)], fill=(230, 210, 160))
    ell(d, cx + S * 0.28, cy - S * 0.12, S * 0.015, S * 0.015, fill=(20, 20, 20))
    d.line([(cx - S * 0.3, cy - S * 0.02), (cx - S * 0.38, cy + S * 0.12)], fill=(60, 60, 60), width=2)


def m_star_anise(d, box, g, n=2):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw']) if g['id'] == 'star_anise' else (120, 66, 38)
    spots = [(cx - S * 0.15, cy - S * 0.05, S * 0.3), (cx + S * 0.22, cy + S * 0.2, S * 0.2)][:n]
    for (sx, sy, R) in spots:
        for k in range(8):
            a = k * 45 + 10
            px = sx + math.cos(math.radians(a)) * R * 0.5
            py = sy + math.sin(math.radians(a)) * R * 0.5
            lens(d, px, py, R * 1.0, R * 0.42, a, c, dark(c, 0.45), 2)
            lens(d, px + math.cos(math.radians(a)) * R * 0.08, py + math.sin(math.radians(a)) * R * 0.08, R * 0.5, R * 0.12, a, dark(c, 0.45))
            ell(d, px + math.cos(math.radians(a)) * R * 0.05, py + math.sin(math.radians(a)) * R * 0.05, R * 0.07, R * 0.045, fill=(190, 140, 80), rot=a)
        ell(d, sx, sy, R * 0.12, R * 0.12, fill=dark(c, 0.2), outline=dark(c, 0.5))


def m_peppercorns(d, box, g, colour=None):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = colour or rgb(g['raw'])
    r = Rng(_h(g, 'p'))
    for k in range(3):
        lens(d, cx - S * 0.25 + k * S * 0.25, cy - S * 0.3, S * 0.28, S * 0.1, 60 + k * 30, (80, 140, 60), (40, 90, 30), 2)
    for k in range(26):
        a = r.u(0, 2 * math.pi)
        rr = math.sqrt(r.r()) * S * 0.36
        x, y = cx + math.cos(a) * rr, cy + S * 0.05 + math.sin(a) * rr * 0.7
        R = S * r.u(0.04, 0.055)
        ell(d, x, y, R, R, fill=c, outline=dark(c, 0.45), width=max(1, int(S / 120)))
        if g['id'] == 'sichuan_pepper':
            d.arc((x - R, y - R, x + R, y + R), 200, 340, fill=dark(c, 0.55), width=max(1, int(S / 110)))
        ell(d, x - R * 0.35, y - R * 0.35, R * 0.3, R * 0.25, fill=light(c, 0.4))


def m_mushroom(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    cap = (105, 70, 45)
    for k, (ox, oy, sc) in enumerate(((-0.18, 0.06, 0.9), (0.18, 0.1, 0.75), (0.0, -0.05, 1.0))):
        X, Y, R = cx + ox * S, cy + oy * S, S * 0.25 * sc
        d.rounded_rectangle((X - R * 0.22, Y, X + R * 0.22, Y + R * 1.0), radius=R * 0.15, fill=(236, 222, 196), outline=(150, 120, 90), width=2)
        d.chord((X - R, Y - R * 0.75, X + R, Y + R * 0.65), 180, 360, fill=cap, outline=dark(cap, 0.4), width=2)
        d.rectangle((X - R, Y - R * 0.06, X + R, Y + R * 0.03), fill=(226, 206, 170))
        r = Rng(_h(g, str(k)))
        for j in range(7):                          # the cracks a flower mushroom has
            a = r.u(200, 340)
            px, py = X + math.cos(math.radians(a)) * R * 0.5, Y - R * 0.05 + math.sin(math.radians(a)) * R * 0.45
            d.line([(px, py), (px + r.u(-1, 1) * R * 0.2, py + r.u(-0.5, 0.5) * R * 0.15)], fill=(236, 226, 206), width=max(2, int(S / 80)))


def m_bamboo(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = (200, 180, 110)
    X = cx - S * 0.18
    for k in range(6):
        t = k / 6
        wv = S * 0.26 * (1 - t * 0.85)
        d.polygon([(X - wv, cy + S * 0.38 - t * S * 0.66), (X + wv, cy + S * 0.38 - t * S * 0.66), (X, cy - S * 0.42 + t * S * 0.03)],
                  fill=mix(c, (120, 140, 60), t), outline=dark(c, 0.4), width=2)
    for k in range(3):
        ex, ey = cx + S * 0.25, cy - S * 0.15 + k * S * 0.2
        ell(d, ex, ey, S * 0.15, S * 0.08, fill=(240, 228, 180), outline=(170, 150, 100), width=2)
        for j in range(3):
            d.line([(ex - S * 0.1 + j * S * 0.1, ey - S * 0.05), (ex - S * 0.1 + j * S * 0.1, ey + S * 0.05)], fill=(210, 190, 140), width=1)


def m_water_chestnut(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    sk = (90, 50, 35)
    for (ox, oy) in ((-0.2, -0.1), (0.05, -0.18)):
        X, Y = cx + ox * S, cy + oy * S
        ell(d, X, Y, S * 0.17, S * 0.13, fill=sk, outline=dark(sk, 0.4), width=2)
        for j in range(2):
            d.arc((X - S * 0.16, Y - S * 0.06 + j * S * 0.05, X + S * 0.16, Y + S * 0.08 + j * S * 0.05), 200, 340, fill=light(sk, 0.3), width=2)
        d.polygon([(X - S * 0.02, Y - S * 0.12), (X, Y - S * 0.2), (X + S * 0.02, Y - S * 0.12)], fill=dark(sk, 0.2))
    for k in range(3):
        X, Y = cx - S * 0.25 + k * S * 0.22, cy + S * 0.2
        ell(d, X, Y, S * 0.12, S * 0.09, fill=(250, 248, 236), outline=(190, 180, 150), width=2)
        ell(d, X, Y, S * 0.05, S * 0.035, fill=(240, 236, 214))


def m_flowers(d, box, g, n=5):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    r = Rng(_h(g, 'f'))
    for k in range(4):
        lens(d, cx + r.u(-0.3, 0.3) * S, cy + r.u(-0.2, 0.3) * S, S * 0.3, S * 0.12, r.u(0, 180), (70, 130, 60), (40, 90, 30), 2)
    for k in range(n):
        X, Y = cx + r.u(-0.32, 0.32) * S, cy + r.u(-0.3, 0.25) * S
        R = S * r.u(0.08, 0.12)
        for j in range(5):
            a = j * 72 + r.u(0, 70)
            ell(d, X + math.cos(math.radians(a)) * R * 0.6, Y + math.sin(math.radians(a)) * R * 0.6, R * 0.55, R * 0.32, fill=(255, 255, 250), outline=(200, 200, 190), rot=a)
        ell(d, X, Y, R * 0.22, R * 0.22, fill=(240, 200, 60))


def m_teacup(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    X, Y = cx - S * 0.1, cy + S * 0.08
    d.chord((X - S * 0.25, Y - S * 0.2, X + S * 0.25, Y + S * 0.28), 0, 180, fill=(250, 250, 245), outline=(120, 140, 120), width=2)
    ell(d, X, Y + S * 0.04, S * 0.25, S * 0.05, fill=(214, 190, 100), outline=(120, 140, 120), width=2)
    d.line([(X - S * 0.2, Y + S * 0.14), (X + S * 0.2, Y + S * 0.14)], fill=(60, 120, 80), width=max(2, int(S / 50)))
    _steam(d, X - S * 0.08, Y - S * 0.05, S, colour=(250, 250, 240))
    m_flowers(d, (cx + S * 0.05, cy - S * 0.45, cx + S * 0.5, cy + S * 0.05), g, n=3)


def m_dish(d, box, g, extra=None):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    raw = rgb(g['raw'])
    Y = cy + S * 0.15
    ell(d, cx, Y + S * 0.03, S * 0.42, S * 0.13, fill=(200, 200, 196))
    ell(d, cx, Y, S * 0.42, S * 0.13, fill=(252, 252, 248), outline=(150, 150, 150), width=2)
    ell(d, cx, Y, S * 0.3, S * 0.085, fill=raw, outline=dark(raw, 0.3), width=1)
    ell(d, cx - S * 0.1, Y - S * 0.02, S * 0.08, S * 0.02, fill=light(raw, 0.35))
    if extra:
        extra(d, (x0, y0, x1, cy + S * 0.05), g)


def m_soy(d, box, g):
    def extra(dd, b, gg):
        x0, y0, x1, y1, w, h, S, cx, cy = _bx(b)
        r = Rng(_h(gg, 'y'))
        for k in range(7):
            X, Y = cx + r.u(-0.4, 0.4) * S, cy + r.u(-0.1, 0.3) * S
            ell(dd, X, Y, S * 0.08, S * 0.07, fill=(236, 206, 130), outline=(160, 130, 70), width=2)
    m_dish(d, box, g, extra)


def m_pagoda(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = dark(rgb(g['label']['ink']), 0.0)
    for k in range(5):
        Y = cy + S * 0.32 - k * S * 0.14
        Wd = S * (0.3 - k * 0.045)
        d.polygon([(cx - Wd - S * 0.06, Y - S * 0.02), (cx + Wd + S * 0.06, Y - S * 0.02), (cx + Wd, Y - S * 0.06), (cx - Wd, Y - S * 0.06)], fill=c)
        d.rectangle((cx - Wd * 0.7, Y - S * 0.02, cx + Wd * 0.7, Y + S * 0.1), fill=c)
        d.rectangle((cx - Wd * 0.2, Y + S * 0.02, cx + Wd * 0.2, Y + S * 0.08), fill=light(c, 0.5))
    d.line([(cx, cy - S * 0.42), (cx, cy - S * 0.3)], fill=c, width=max(2, int(S / 50)))
    d.polygon([(cx - S * 0.5, cy + S * 0.45), (cx - S * 0.3, cy + S * 0.36), (cx + S * 0.3, cy + S * 0.36), (cx + S * 0.5, cy + S * 0.45)], fill=c)


def m_wine_jar(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = (120, 70, 40)
    pts = []
    for k in range(25):
        t = k / 24
        r = S * (0.18 + 0.2 * math.sin(math.pi * (0.15 + 0.8 * t)))
        pts.append((cx - r, cy - S * 0.32 + t * S * 0.72))
    pts += [(2 * cx - x, y) for (x, y) in pts[::-1]]
    d.polygon(pts, fill=c, outline=dark(c, 0.4), width=2)
    d.ellipse((cx - S * 0.22, cy - S * 0.42, cx + S * 0.22, cy - S * 0.26), fill=(190, 40, 40), outline=(120, 20, 20), width=2)
    d.polygon([(cx - S * 0.1, cy + S * 0.0), (cx, cy - S * 0.1), (cx + S * 0.1, cy), (cx, cy + S * 0.1)], fill=(200, 40, 40), outline=(240, 200, 90), width=2)
    d.line([(cx - S * 0.3, cy - S * 0.22), (cx + S * 0.3, cy - S * 0.22)], fill=dark(c, 0.2), width=2)


def m_dumplings(d, box, g, n=3):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    for k in range(n):
        X = cx + (k - (n - 1) / 2) * S * 0.3
        Y = cy + (0.05 if k % 2 else -0.05) * S
        d.chord((X - S * 0.18, Y - S * 0.2, X + S * 0.18, Y + S * 0.14), 180, 360, fill=light(c, 0.1), outline=dark(c, 0.35), width=2)
        d.rectangle((X - S * 0.18, Y - S * 0.04, X + S * 0.18, Y + S * 0.03), fill=light(c, 0.1))
        d.line([(X - S * 0.18, Y + S * 0.03), (X + S * 0.18, Y + S * 0.03)], fill=dark(c, 0.35), width=2)
        for j in range(5):
            px = X - S * 0.12 + j * S * 0.06
            d.line([(px, Y - S * 0.17 + abs(j - 2) * S * 0.015), (px + S * 0.02, Y - S * 0.08)], fill=dark(c, 0.25), width=2)
    _steam(d, cx - S * 0.1, cy - S * 0.2, S, colour=light(rgb(g['label']['bg']), 0.6))


def m_bao(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    b = (182, 140, 80)
    d.rounded_rectangle((cx - S * 0.45, cy + S * 0.12, cx + S * 0.45, cy + S * 0.36), radius=S * 0.05, fill=b, outline=dark(b, 0.4), width=2)
    for k in range(4):
        d.line([(cx - S * 0.45, cy + S * 0.18 + k * S * 0.05), (cx + S * 0.45, cy + S * 0.18 + k * S * 0.05)], fill=dark(b, 0.25), width=1)
    for k, X in enumerate((cx - S * 0.2, cx + S * 0.2)):
        d.chord((X - S * 0.2, cy - S * 0.16, X + S * 0.2, cy + S * 0.28), 180, 360, fill=(252, 250, 244), outline=(180, 170, 150), width=2)
        for j in range(7):
            a = math.radians(200 + j * 20)
            d.line([(X, cy - S * 0.12), (X + math.cos(a) * S * 0.15, cy + S * 0.06 + math.sin(a) * S * 0.12)], fill=(210, 200, 180), width=2)
        ell(d, X, cy - S * 0.12, S * 0.03, S * 0.02, fill=(200, 50, 50))


def m_spring_roll(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['cooked'])
    for k in range(3):
        Y = cy - S * 0.15 + k * S * 0.15
        X0, X1 = cx - S * 0.42 + k * S * 0.04, cx + S * 0.3 + k * S * 0.04
        d.rounded_rectangle((X0, Y - S * 0.06, X1, Y + S * 0.06), radius=S * 0.06, fill=c, outline=dark(c, 0.4), width=2)
        for j in range(5):
            d.line([(X0 + S * 0.1 + j * S * 0.12, Y - S * 0.05), (X0 + S * 0.06 + j * S * 0.12, Y + S * 0.05)], fill=dark(c, 0.15), width=2)
        ell(d, X1 - S * 0.02, Y, S * 0.035, S * 0.058, fill=light(c, 0.2), outline=dark(c, 0.4), width=2)
    ell(d, cx + S * 0.3, cy + S * 0.3, S * 0.13, S * 0.06, fill=(240, 240, 236), outline=(160, 160, 160), width=2)
    ell(d, cx + S * 0.3, cy + S * 0.3, S * 0.09, S * 0.035, fill=(200, 60, 40))


def m_prawn(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = (240, 130, 90)
    for k in range(6):
        a = math.radians(200 - k * 28)
        X, Y = cx + math.cos(a) * S * 0.25, cy + math.sin(a) * S * 0.25
        ell(d, X, Y, S * (0.1 - k * 0.008), S * (0.08 - k * 0.006), fill=c if k % 2 == 0 else light(c, 0.15), outline=dark(c, 0.4), width=2)
    d.polygon([(cx + S * 0.2, cy + S * 0.15), (cx + S * 0.38, cy + S * 0.25), (cx + S * 0.3, cy + S * 0.05)], fill=dark(c, 0.1))
    d.line([(cx - S * 0.25, cy - S * 0.1), (cx - S * 0.45, cy - S * 0.4)], fill=dark(c, 0.3), width=2)
    d.line([(cx - S * 0.22, cy - S * 0.12), (cx - S * 0.3, cy - S * 0.45)], fill=dark(c, 0.3), width=2)


def m_crackers(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    r = Rng(_h(g, 'c'))
    for k in range(7):
        X, Y = cx + r.u(-0.35, 0.35) * S, cy + r.u(-0.1, 0.35) * S
        c = [(250, 246, 236), (250, 210, 220), (220, 240, 210), (250, 236, 190)][k % 4]
        pts = []
        R = S * r.u(0.12, 0.17)
        for j in range(24):
            a = 2 * math.pi * j / 24
            rr = R * (1 + 0.08 * math.sin(a * 7 + k))
            pts.append((X + math.cos(a) * rr, Y + math.sin(a) * rr * 0.7))
        d.polygon(pts, fill=c, outline=dark(c, 0.3), width=2)
        for j in range(4):
            ell(d, X + r.u(-0.5, 0.5) * R, Y + r.u(-0.3, 0.3) * R, R * 0.08, R * 0.06, fill=(240, 150, 120))
    m_prawn(d, (cx - S * 0.2, cy - S * 0.55, cx + S * 0.45, cy), g)


def m_candy(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    ink = rgb(g['label']['bg'])
    r = Rng(_h(g, 'k'))
    for k in range(5):
        X, Y = cx + r.u(-0.32, 0.32) * S, cy + r.u(-0.25, 0.3) * S
        rot = r.u(-30, 30)
        c, s = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        for side in (-1, 1):
            ex, ey = X + side * c * S * 0.12, Y + side * s * S * 0.12
            d.polygon([(ex, ey), (ex + side * c * S * 0.1 - s * S * 0.06, ey + side * s * S * 0.1 + c * S * 0.06),
                       (ex + side * c * S * 0.1 + s * S * 0.06, ey + side * s * S * 0.1 - c * S * 0.06)], fill=(250, 250, 250), outline=(150, 150, 160), width=2)
        ell(d, X, Y, S * 0.13, S * 0.07, fill=(252, 252, 250), outline=(150, 150, 160), width=2, rot=rot)
        ell(d, X, Y, S * 0.1, S * 0.02, fill=ink, rot=rot)
    # a milk bottle behind
    X, Y = cx + S * 0.34, cy - S * 0.22
    d.rounded_rectangle((X - S * 0.08, Y - S * 0.12, X + S * 0.08, Y + S * 0.18), radius=S * 0.04, fill=(255, 255, 255), outline=(150, 150, 160), width=2)
    d.rectangle((X - S * 0.04, Y - S * 0.2, X + S * 0.04, Y - S * 0.1), fill=(255, 255, 255), outline=(150, 150, 160), width=2)
    d.rectangle((X - S * 0.045, Y - S * 0.23, X + S * 0.045, Y - S * 0.19), fill=ink)


def m_tofu(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = (252, 250, 240)
    a = S * 0.28
    top = [(cx - a, cy - a * 0.3), (cx, cy - a * 0.75), (cx + a, cy - a * 0.3), (cx, cy + a * 0.15)]
    left = [(cx - a, cy - a * 0.3), (cx, cy + a * 0.15), (cx, cy + a * 1.0), (cx - a, cy + a * 0.55)]
    right = [(cx, cy + a * 0.15), (cx + a, cy - a * 0.3), (cx + a, cy + a * 0.55), (cx, cy + a * 1.0)]
    d.polygon(left, fill=dark(c, 0.1), outline=(180, 170, 150), width=2)
    d.polygon(right, fill=dark(c, 0.05), outline=(180, 170, 150), width=2)
    d.polygon(top, fill=c, outline=(180, 170, 150), width=2)
    for k in range(5):
        ell(d, cx + S * 0.32 + (k % 2) * S * 0.04, cy - S * 0.3 + k * S * 0.08, S * 0.03, S * 0.03, fill=(110, 170, 70), outline=(60, 110, 40), width=2)
    m_soybeans(d, (cx - S * 0.55, cy + S * 0.2, cx - S * 0.1, cy + S * 0.55), g)


def m_boat(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    ell(d, cx + S * 0.28, cy - S * 0.28, S * 0.1, S * 0.1, fill=(250, 200, 60))
    d.polygon([(cx - S * 0.35, cy + S * 0.1), (cx + S * 0.35, cy + S * 0.1), (cx + S * 0.25, cy + S * 0.22), (cx - S * 0.28, cy + S * 0.22)], fill=(120, 70, 40), outline=(70, 40, 20), width=2)
    d.line([(cx, cy + S * 0.1), (cx, cy - S * 0.38)], fill=(90, 60, 30), width=max(2, int(S / 50)))
    d.polygon([(cx + S * 0.02, cy - S * 0.36), (cx + S * 0.28, cy + S * 0.05), (cx + S * 0.02, cy + S * 0.05)], fill=(240, 220, 180), outline=(150, 120, 80), width=2)
    d.polygon([(cx - S * 0.02, cy - S * 0.3), (cx - S * 0.24, cy + S * 0.05), (cx - S * 0.02, cy + S * 0.05)], fill=(220, 120, 80), outline=(150, 80, 50), width=2)
    for k in range(4):
        d.line([(cx + S * 0.03, cy - S * 0.28 + k * S * 0.08), (cx + S * 0.08 + k * S * 0.05, cy - S * 0.28 + k * S * 0.08)], fill=(150, 120, 80), width=1)
    for k in range(3):
        wave(d, cx - S * 0.48, cx + S * 0.48, cy + S * 0.26 + k * S * 0.07, S * 0.02, S * 0.14, (70, 130, 190), max(2, int(S / 60)), phase=k * 1.3)
    ell(d, cx - S * 0.32, cy + S * 0.42, S * 0.12, S * 0.06, fill=(200, 190, 180), outline=(120, 110, 100), width=2)


def m_sesame(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    oil = rgb(g['raw'])
    pts = []
    for k in range(30):
        a = 2 * math.pi * k / 30
        rr = S * 0.22
        pts.append((cx + math.sin(a) * rr * (0.75 if math.cos(a) > 0 else 1.0), cy - S * 0.05 - math.cos(a) * rr * (1.6 if math.cos(a) > 0 else 1.0)))
    d.polygon(pts, fill=oil, outline=dark(oil, 0.35), width=2)
    ell(d, cx - S * 0.07, cy - S * 0.05, S * 0.04, S * 0.08, fill=light(oil, 0.45))
    r = Rng(_h(g, 'se'))
    for k in range(30):
        X, Y = cx + r.u(-0.45, 0.45) * S, cy + r.u(0.2, 0.42) * S
        lens(d, X, Y, S * 0.06, S * 0.035, r.u(0, 180), (245, 232, 200), (180, 160, 120), 1)


def m_plum(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = (150, 50, 90)
    lens(d, cx + S * 0.05, cy - S * 0.28, S * 0.32, S * 0.13, -25, (80, 140, 60), (40, 90, 30), 2)
    for (ox, oy) in ((-0.15, 0.05), (0.17, 0.1)):
        X, Y = cx + ox * S, cy + oy * S
        ell(d, X, Y, S * 0.2, S * 0.19, fill=c, outline=dark(c, 0.4), width=2)
        d.arc((X - S * 0.12, Y - S * 0.18, X + S * 0.05, Y + S * 0.18), 270, 90, fill=dark(c, 0.3), width=2)
        ell(d, X - S * 0.08, Y - S * 0.08, S * 0.05, S * 0.03, fill=light(c, 0.45))
    m_flowers(d, (cx - S * 0.5, cy - S * 0.5, cx - S * 0.1, cy - S * 0.1), dict(g, id=g['id'] + 'x'), n=1)


def m_red_beans(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    rw = _bowl(d, cx, cy + S * 0.05, S * 0.9, colour=(250, 246, 236), band=(150, 40, 40), inside=(110, 40, 36))
    ell(d, cx, cy + S * 0.03, rw * 0.9, S * 0.07, fill=(120, 44, 40))
    m_beans(d, (cx - S * 0.5, cy + S * 0.2, cx + S * 0.5, cy + S * 0.55), g, colour=(150, 40, 40), n=8)


def m_tangyuan(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    rw = _bowl(d, cx, cy + S * 0.05, S, colour=(250, 246, 236), band=(220, 90, 130), inside=(240, 220, 200))
    for k in range(5):
        X = cx - rw * 0.6 + k * rw * 0.3
        ell(d, X, cy + S * (0.0 if k % 2 else -0.04), S * 0.07, S * 0.065, fill=(255, 255, 252), outline=(200, 190, 180), width=2)
        ell(d, X - S * 0.02, cy - S * 0.03, S * 0.02, S * 0.015, fill=(255, 255, 255))
    _steam(d, cx - S * 0.1, cy - S * 0.12, S, colour=light(rgb(g['label']['bg']), 0.6))


def m_sprouts(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    r = Rng(_h(g, 'sp'))
    for k in range(9):
        X, Y = cx + r.u(-0.35, 0.35) * S, cy + r.u(-0.35, -0.1) * S
        pts = [(X + math.sin(t * 3 + k) * S * 0.06, Y + t * S * 0.6) for t in [j / 8 for j in range(9)]]
        d.line(pts, fill=(250, 248, 236), width=max(3, int(S / 30)), joint='curve')
        d.line(pts, fill=(200, 196, 170), width=1)
        ell(d, X, Y, S * 0.05, S * 0.035, fill=(240, 220, 110), outline=(170, 150, 60), width=2, rot=r.u(-40, 40))
        lens(d, X + S * 0.03, Y - S * 0.03, S * 0.06, S * 0.03, -40, (140, 190, 80))


def m_green_beans(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    for k in range(7):
        pts = [(cx - S * 0.42 + t * S * 0.84, cy - S * 0.25 + k * S * 0.08 + math.sin(t * 3 + k) * S * 0.04) for t in [j / 10 for j in range(11)]]
        curve_band(d, pts, S * 0.06, S * 0.03, light(c, (k % 3) * 0.08), dark(c, 0.35), 2)


def m_penne(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    r = Rng(_h(g, 'pe'))
    for k in range(7):
        X, Y = cx + r.u(-0.32, 0.32) * S, cy + r.u(-0.3, 0.3) * S
        rot = r.u(-60, 60)
        ca, sa = math.cos(math.radians(rot)), math.sin(math.radians(rot))
        L, Wd = S * 0.2, S * 0.06
        pts = [(X - ca * L - sa * Wd + ca * Wd, Y - sa * L + ca * Wd + sa * Wd), (X + ca * L - sa * Wd + ca * Wd, Y + sa * L + ca * Wd + sa * Wd),
               (X + ca * L + sa * Wd - ca * Wd, Y + sa * L - ca * Wd - sa * Wd), (X - ca * L + sa * Wd - ca * Wd, Y - sa * L - ca * Wd - sa * Wd)]
        d.polygon(pts, fill=c, outline=dark(c, 0.4), width=2)
        for j in range(4):
            t = (j + 0.5) / 4 - 0.5
            d.line([(X + ca * L * 2 * t - sa * Wd * 0.9, Y + sa * L * 2 * t + ca * Wd * 0.9), (X + ca * L * 2 * t + sa * Wd * 0.9, Y + sa * L * 2 * t - ca * Wd * 0.9)], fill=dark(c, 0.2), width=1)
        ell(d, X + ca * L, Y + sa * L, Wd * 0.35, Wd, fill=dark(c, 0.45), rot=rot + 20)


def m_couscous(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    raw = rgb(g['raw'])
    rw = _bowl(d, cx, cy + S * 0.08, S, colour=(250, 244, 226), band=(200, 120, 40), inside=raw)
    ell(d, cx, cy + S * 0.03, rw * 0.95, S * 0.13, fill=raw, outline=dark(raw, 0.25))
    r = Rng(_h(g, 'cc'))
    for k in range(120):
        X, Y = cx + r.u(-0.85, 0.85) * rw, cy + S * 0.03 + r.u(-0.1, 0.1) * S
        d.point((X, Y), fill=dark(raw, 0.3))
    for k, c in enumerate(((220, 60, 40), (90, 160, 60), (240, 180, 40))):
        ell(d, cx - S * 0.15 + k * S * 0.15, cy, S * 0.035, S * 0.03, fill=c)
    lens(d, cx + S * 0.25, cy - S * 0.1, S * 0.2, S * 0.08, 30, (80, 150, 70), (40, 90, 30), 2)


def m_wrappers(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    square = 'wonton' in g['id']
    for k in range(5):
        Y = cy + S * 0.15 - k * S * 0.05
        if square:
            d.polygon([(cx - S * 0.3, Y), (cx, Y - S * 0.18), (cx + S * 0.3, Y), (cx, Y + S * 0.18)], fill=light(c, 0.05 * k), outline=dark(c, 0.3), width=2)
        else:
            ell(d, cx, Y, S * 0.34, S * 0.15, fill=light(c, 0.05 * k), outline=dark(c, 0.3), width=2)
    m_dumplings(d, (cx - S * 0.1, cy + S * 0.05, cx + S * 0.55, cy + S * 0.5), g, n=1)


def m_drop(d, box, g):
    m_sesame(d, box, g)


def m_cup(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    d.rounded_rectangle((cx - S * 0.25, cy - S * 0.15, cx + S * 0.2, cy + S * 0.3), radius=S * 0.06, fill=(250, 250, 248), outline=(120, 120, 120), width=2)
    d.arc((cx + S * 0.12, cy - S * 0.08, cx + S * 0.36, cy + S * 0.18), 270, 90, fill=(120, 120, 120), width=max(3, int(S / 30)))
    ell(d, cx - S * 0.025, cy - S * 0.15, S * 0.225, S * 0.05, fill=c, outline=(120, 120, 120), width=2)
    _steam(d, cx - S * 0.1, cy - S * 0.2, S, colour=light(rgb(g['label']['bg']), 0.6))


def m_fruit(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    for (ox, oy, R) in ((-0.15, 0.08, 0.22), (0.17, 0.12, 0.18)):
        ell(d, cx + ox * S, cy + oy * S, S * R, S * R * 0.95, fill=c, outline=dark(c, 0.4), width=2)
        ell(d, cx + ox * S - S * R * 0.35, cy + oy * S - S * R * 0.35, S * R * 0.25, S * R * 0.16, fill=light(c, 0.45))
    lens(d, cx - S * 0.05, cy - S * 0.2, S * 0.3, S * 0.12, -30, (80, 140, 60), (40, 90, 30), 2)


def m_meat(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    ell(d, cx, cy, S * 0.4, S * 0.28, fill=(250, 236, 226), outline=dark(c, 0.4), width=2, rot=-10)
    ell(d, cx - S * 0.02, cy + S * 0.01, S * 0.34, S * 0.22, fill=c, rot=-10)
    for k in range(4):
        d.line([(cx - S * 0.2 + k * S * 0.12, cy - S * 0.1), (cx - S * 0.12 + k * S * 0.12, cy + S * 0.08)], fill=light(c, 0.4), width=2)
    m_leaf(d, (cx + S * 0.2, cy - S * 0.5, cx + S * 0.55, cy - S * 0.05), g, colour=(80, 140, 60))


def m_sweet(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    d.polygon([(cx - S * 0.35, cy + S * 0.25), (cx + S * 0.35, cy + S * 0.25), (cx + S * 0.35, cy - S * 0.05), (cx - S * 0.1, cy - S * 0.3), (cx - S * 0.35, cy - S * 0.05)],
              fill=c, outline=dark(c, 0.4), width=2)
    d.rectangle((cx - S * 0.35, cy - S * 0.05, cx + S * 0.35, cy + S * 0.02), fill=light(c, 0.35))
    ell(d, cx - S * 0.1, cy - S * 0.34, S * 0.06, S * 0.06, fill=(200, 30, 40))


def m_biscuit(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    c = rgb(g['raw'])
    for (ox, oy) in ((-0.12, 0.05), (0.14, -0.05)):
        ell(d, cx + ox * S, cy + oy * S, S * 0.25, S * 0.18, fill=c, outline=dark(c, 0.35), width=3)
        r = Rng(_h(g, str(ox)))
        for k in range(8):
            ell(d, cx + ox * S + r.u(-0.15, 0.15) * S, cy + oy * S + r.u(-0.1, 0.1) * S, S * 0.012, S * 0.012, fill=dark(c, 0.35))


def m_egg(d, box, g):
    x0, y0, x1, y1, w, h, S, cx, cy = _bx(box)
    for k, ox in enumerate((-0.15, 0.15)):
        ell(d, cx + ox * S, cy, S * 0.16, S * 0.21, fill=(240, 210, 170), outline=(160, 130, 100), width=2)


MOTIF_OF = {
    'jasmine_rice': m_rice_bowl, 'sticky_rice': m_rice_bowl, 'short_rice': m_rice_bowl, 'basmati_rice': m_rice_bowl, 'couscous': m_couscous,
    'egg_noodles': m_nest, 'rice_vermicelli': m_skein, 'soba': m_noodle_bowl, 'glass_noodles': m_skein, 'instant_noodles': m_noodle_bowl,
    'spaghetti_wholewheat': m_penne, 'fresh_egg_noodles': m_nest, 'udon': m_udon, 'ho_fun': m_noodle_bowl, 'ramen': m_ramen,
    'shanghai_noodles': m_noodle_bowl, 'tofu': m_tofu, 'dumpling_wrappers': m_wrappers, 'wonton_wrappers': m_wrappers,
    'light_soy': m_soy, 'dark_soy': m_soy, 'oyster_sauce': m_boat, 'sesame_oil': m_sesame, 'rice_vinegar': m_wheat,
    'black_vinegar': m_pagoda, 'shaoxing_wine': m_wine_jar, 'five_spice': m_star_anise, 'star_anise': m_star_anise,
    'sichuan_pepper': m_peppercorns, 'dried_chillies': m_chilli, 'white_pepper': m_peppercorns, 'chilli_bean_paste': m_chilli,
    'hoisin': m_dish, 'black_bean_sauce': m_beans, 'chilli_oil': m_chilli, 'plum_sauce': m_plum, 'red_bean_paste': m_red_beans,
    'glutinous_rice_flour': m_tangyuan, 'dried_shiitake': m_mushroom, 'bamboo_shoots': m_bamboo, 'water_chestnuts': m_water_chestnut,
    'jasmine_tea': m_teacup, 'soy_milk': m_soybeans, 'beansprouts': m_sprouts, 'green_beans': m_green_beans,
    'dumplings_frozen': m_dumplings, 'bao_buns': m_bao, 'spring_rolls': m_spring_roll, 'prawn_crackers': m_crackers, 'milk_candy': m_candy,
    'cornflour': m_wheat, 'self_raising_flour': m_wheat, 'oats': m_wheat, 'fuba': m_wheat, 'semolina': m_wheat, 'stuffing_mix': m_leaf,
    'black_beans': m_beans, 'carioca_beans': m_beans, 'chickpeas': m_beans, 'baked_beans': m_beans, 'buckwheat': m_grains,
    'coffee': m_cup, 'instant_coffee': m_cup, 'black_tea': m_cup, 'tea_bags': m_cup, 'mate_tea': m_cup, 'hot_chocolate': m_cup,
    'kefir': m_cow, 'smetana': m_cow, 'tvorog': m_cow, 'requeijao': m_cow, 'condensed_milk': m_cow, 'queijo_coalho': m_cow,
    'herring': m_fish, 'sprats': m_fish, 'red_caviar': m_fish, 'tuna': m_fish, 'fish_fingers': m_fish, 'smoked_salmon': m_fish, 'prawns': m_prawn,
    'pelmeni': m_dumplings, 'pickled_cucumbers': m_leaf, 'sauerkraut': m_leaf, 'chopped_tomatoes': m_fruit, 'tomato_puree': m_fruit,
    'ketchup': m_fruit, 'sweetcorn': m_grains, 'digestives': m_biscuit, 'sushki': m_biscuit, 'pryaniki': m_biscuit, 'crisps': m_biscuit,
    'popcorn': m_grains, 'mince_pies': m_sweet, 'crackers': m_sweet, 'dinner_mints': m_sweet, 'pacoca': m_biscuit,
}


def motif_for(g):
    ext = _extras()['motifs'].get(g['id'])
    if ext:
        return ext
    s = shape(g)
    if s.get('motif') in globals():
        return globals()[s['motif']]
    if g['id'] in MOTIF_OF:
        return MOTIF_OF[g['id']]
    kd, fm, nm = g['kind'], g['form'], g['name']
    if 'tea' in nm or 'coffee' in nm or kd == 'drink':
        return m_cup
    if 'oil' in nm or kd == 'oil':
        return m_drop
    return {'carb': m_grains if fm == 'grain' else m_wheat, 'noodle': m_noodle_bowl, 'bean': m_beans, 'tofu': m_tofu, 'sauce': m_dish,
            'spice': m_peppercorns, 'herb': m_leaf, 'sweet': m_sweet, 'snack': m_biscuit, 'dairy': m_cow, 'veg': m_leaf, 'fruit': m_fruit,
            'meat': m_meat, 'fish': m_fish, 'nut': m_beans, 'egg': m_egg}.get(kd, m_leaf)


def draw_motif(d, box, g):
    f = motif_for(g)
    try:
        n = len(inspect.signature(f).parameters)
    except (TypeError, ValueError):
        n = 3
    if n >= 3:
        f(d, box, g)
    else:
        f(d, box)


# ------------------------------------------------------------------------------------------------ panels

def _b(pic, region):
    """Pixel box of a UV region."""
    W, H = pic.size
    u0, v0, u1, v1 = region
    return (u0 * W, (1 - v1) * H, u1 * W, (1 - v0) * H)


def _sub(box, fx0, fy0, fx1, fy1):
    """Part of a pixel box, by fractions (y down)."""
    x0, y0, x1, y1 = box
    return (x0 + (x1 - x0) * fx0, y0 + (y1 - y0) * fy0, x0 + (x1 - x0) * fx1, y0 + (y1 - y0) * fy1)


class Style:
    def __init__(self, g):
        L = g['label']
        self.g = g
        self.lg = lang(g)
        self.bg = rgb(L['bg'])
        self.ink = rgb(L['ink'])
        h = _h(g, 'style')
        self.kind = shape(g).get('style', h % 4)          # SHAPE[id]['style'] picks the layout when the hash's is poor
        self.family = ['sans', 'serif', 'ui', 'sans'][(h >> 3) % 4] if self.lg != 'zh' else ['sans', 'serif', 'sans', 'sans'][(h >> 3) % 4]
        # a third colour for accents: gold on dark, deep red on pale
        self.accent = (226, 184, 76) if lum(self.bg) < 110 else ((200, 32, 47) if self.lg == 'zh' else dark(self.ink, 0.15))
        if self.accent == self.ink or abs(lum(self.accent) - lum(self.ink)) < 20:
            self.accent = light(self.ink, 0.35) if lum(self.ink) < 128 else dark(self.ink, 0.35)
        self.pale = mix(self.bg, (255, 255, 255), 0.55) if lum(self.bg) < 200 else mix(self.bg, self.ink, 0.12)
        self.small = contrast(self.bg, (40, 34, 30), (250, 248, 240))
        self.brand_a, self.brand_b = brand_parts(L['brand'])
        self.native = L['native']
        self.english = L['english']


def _brand(d, st, box, on=None):
    """The maker's name: a rounded badge (Chinese brands: the characters big, the English under them)."""
    x0, y0, x1, y1 = box
    # on = the colour it sits on: the badge is whichever of ink and bg stands out from that, the words the other
    fill = st.ink if on is None or abs(lum(on) - lum(st.ink)) > 60 else st.bg
    if abs(lum(fill) - lum(on or st.bg)) < 40:
        fill = contrast(on or st.bg, (40, 30, 26), (250, 246, 236))
    tc = st.bg if fill == st.ink else st.ink
    if abs(lum(tc) - lum(fill)) < 60:
        tc = contrast(fill)
    bw, bh = x1 - x0, y1 - y0
    pad = bh * 0.08
    d.rounded_rectangle((x0 + pad, y0 + pad, x1 - pad, y1 - pad), radius=bh * 0.35, fill=fill)
    if st.brand_b:
        put(d, st.brand_a, 'zh', _sub(box, 0.12, 0.1, 0.88, 0.66), tc, 'black')
        put(d, st.brand_b, 'en', _sub(box, 0.15, 0.64, 0.85, 0.88), tc, 'bold')
    else:
        lg = 'ru' if re.search('[а-яА-ЯёЁ]', st.brand_a) else 'en'
        put(d, st.brand_a, lg, _sub(box, 0.1, 0.18, 0.9, 0.82), tc, 'bold', family='serif' if st.lg in ('ru', 'pt') else 'ui')


def _seal(d, st, cx, cy, R, text):
    """A red square seal stamp (Chinese) or a round badge (others)."""
    if st.lg == 'zh':
        red = (200, 32, 47) if st.bg != (200, 32, 47) and lum(st.bg) > 60 else (226, 184, 76)
        d.rounded_rectangle((cx - R, cy - R, cx + R, cy + R), radius=R * 0.18, fill=red)
        d.rounded_rectangle((cx - R * 0.85, cy - R * 0.85, cx + R * 0.85, cy + R * 0.85), radius=R * 0.12, outline=(255, 245, 230), width=max(1, int(R / 14)))
        if len(text) == 4:
            for i, ch in enumerate(text):
                put(d, ch, 'zh', (cx - R * 0.8 + (i % 2) * R * 0.8, cy - R * 0.8 + (i // 2) * R * 0.8, cx + (i % 2) * R * 0.8, cy + (i // 2) * R * 0.8), (255, 245, 230), 'black', family='serif')
        else:
            put(d, text, 'zh', (cx - R * 0.8, cy - R * 0.6, cx + R * 0.8, cy + R * 0.6), (255, 245, 230), 'black', family='serif')
    else:
        c = st.accent
        pts = []
        for k in range(32):
            a = 2 * math.pi * k / 32
            rr = R * (1.0 if k % 2 == 0 else 0.86)
            pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
        d.polygon(pts, fill=c)
        put(d, text, st.lg, (cx - R * 0.72, cy - R * 0.4, cx + R * 0.72, cy + R * 0.4), contrast(c), 'bold')


def _frame_window(d, st, win):
    x0, y0, x1, y1 = win
    t = max(3, (x1 - x0) * 0.02)
    d.rounded_rectangle((x0 - t * 1.6, y0 - t * 1.6, x1 + t * 1.6, y1 + t * 1.6), radius=t * 4, outline=st.ink, width=int(t))
    d.rounded_rectangle((x0 - t * 0.2, y0 - t * 0.2, x1 + t * 0.2, y1 + t * 0.2), radius=t * 3, fill=mix(st.bg, (255, 255, 255), 0.7))


def front(d, st, box, window=None):
    """The main face: brand, the name large, the English under it, the picture, the weight, bands."""
    g = st.g
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    if W < 8 or H < 8:
        return
    wide = W > H * 1.25
    d.rectangle(box, fill=st.bg)
    texture(d, st, box)
    bandc = st.ink if lum(st.ink) < lum(st.bg) - 40 or lum(st.ink) > lum(st.bg) + 40 else dark(st.bg, 0.35)
    # decoration by style
    if st.kind == 0:
        d.rectangle((x0, y0, x1, y0 + H * 0.17), fill=bandc)
        d.rectangle((x0, y1 - H * 0.09, x1, y1), fill=bandc)
        d.rectangle((x0, y0 + H * 0.17, x1, y0 + H * 0.185), fill=st.accent)
        d.rectangle((x0, y1 - H * 0.105, x1, y1 - H * 0.09), fill=st.accent)
    elif st.kind == 1:
        m = min(W, H) * 0.045
        d.rectangle((x0 + m, y0 + m, x1 - m, y1 - m), outline=st.ink, width=max(2, int(m * 0.25)))
        d.rectangle((x0 + m * 1.5, y0 + m * 1.5, x1 - m * 1.5, y1 - m * 1.5), outline=st.accent, width=max(1, int(m * 0.12)))
        if st.lg == 'zh':          # meander corners
            for (cx, cy, sx, sy) in ((x0 + m * 1.5, y0 + m * 1.5, 1, 1), (x1 - m * 1.5, y0 + m * 1.5, -1, 1), (x0 + m * 1.5, y1 - m * 1.5, 1, -1), (x1 - m * 1.5, y1 - m * 1.5, -1, -1)):
                k = m * 1.2
                d.line([(cx, cy + sy * k * 2), (cx + sx * k * 2, cy + sy * k * 2), (cx + sx * k * 2, cy + sy * k), (cx + sx * k, cy + sy * k), (cx + sx * k, cy)],
                       fill=st.ink, width=max(2, int(m * 0.25)))
    elif st.kind == 2:
        pts = [(x0, y0 + H * 0.62), (x1, y0 + H * 0.46), (x1, y1), (x0, y1)]
        d.polygon(pts, fill=bandc)
        d.line([(x0, y0 + H * 0.6), (x1, y0 + H * 0.44)], fill=st.accent, width=max(2, int(H * 0.012)))
    else:
        d.ellipse((x0 - W * 0.3, y1 - H * (0.16 if wide else 0.28), x1 + W * 0.3, y1 + H * 0.3), fill=bandc)
        d.rectangle((x0, y0, x1, y0 + H * 0.05), fill=bandc)
    if window:
        _front_window(d, st, box, window, bandc)
        return
    # the words and the picture
    lg = st.lg
    sub = st.english if lg != 'en' else st.english
    if wide:
        tbox = (x0 + W * 0.05, y0 + H * 0.06, x0 + W * 0.56, y1 - H * 0.08)
        pbox = (x0 + W * 0.56, y0 + H * 0.12, x1 - W * 0.04, y1 - H * 0.12)
        tb = tbox
        _brand(d, st, _sub(tb, 0.0, 0.0, 0.55, 0.22), on=bandc if st.kind == 0 else None)
        _name(d, st, _sub(tb, 0.0, 0.24, 1.0, 0.68))
        put(d, sub, 'en' if lg != 'ru' or not re.search('[а-я]', sub) else 'ru', _sub(tb, 0.0, 0.7, 1.0, 0.84), st.ink if st.kind != 2 else contrast(bandc), 'bold', st.family)
        put(d, weight_text(g), lg, _sub(tb, 0.0, 0.86, 0.7, 0.99), contrast(bandc) if st.kind in (0, 2, 3) else st.ink, 'bold')
        pw = min(pbox[2] - pbox[0], pbox[3] - pbox[1])
        pcx, pcy = (pbox[0] + pbox[2]) / 2, (pbox[1] + pbox[3]) / 2
        pbox = (pcx - pw / 2, pcy - pw / 2, pcx + pw / 2, pcy + pw / 2)
        d.ellipse(pbox, fill=st.pale)
        draw_motif(d, pbox, g)
        _badge(d, st, pbox)
        return
    narrow = H > W * 1.7
    top = y0 + H * 0.02
    bh = H * (0.14 if st.kind == 0 else 0.12)
    _brand(d, st, (x0 + W * 0.2, top + H * 0.01, x1 - W * 0.2, top + bh), on=bandc if st.kind == 0 else None)
    if lg == 'zh' and narrow and len(st.native) <= 6:
        # tall and narrow (a soy sauce bottle's front): the name written downwards, the picture beside it
        nb = (x0 + W * 0.08, y0 + H * 0.2, x0 + W * 0.42, y0 + H * 0.78)
        d.rounded_rectangle(_sub(nb, -0.08, -0.02, 1.08, 1.02), radius=W * 0.05, fill=st.pale)
        vtext(d, st.native, 'zh', nb, st.ink, 'black', stroke=max(1, int(W / 120)), stroke_fill=st.pale)
        pb = (x0 + W * 0.46, y0 + H * 0.3, x1 - W * 0.04, y0 + H * 0.62)
        draw_motif(d, pb, g)
        put(d, sub, 'en', (x0 + W * 0.46, y0 + H * 0.64, x1 - W * 0.04, y0 + H * 0.76), st.ink, 'bold', st.family)
        _seal(d, st, x0 + W * 0.73, y0 + H * 0.24, W * 0.1, TXT['zh']['badges'][_h(g) % 5][:4])
    else:
        nb = (x0 + W * 0.06, top + bh + H * 0.02, x1 - W * 0.06, top + bh + H * (0.2 if not narrow else 0.16))
        _name(d, st, nb)
        sb = (x0 + W * 0.1, nb[3] + H * 0.005, x1 - W * 0.1, nb[3] + H * 0.075)
        put(d, sub, 'en' if not re.search('[а-яё]', sub or '') else 'ru', sb, st.ink if st.kind != 3 or True else st.ink, 'bold', st.family)
        pb = (x0 + W * 0.08, sb[3] + H * 0.02, x1 - W * 0.08, y1 - H * 0.16)
        circ = _sub(pb, 0.08, 0.02, 0.92, 0.98)
        cw = min(circ[2] - circ[0], circ[3] - circ[1])
        ccx, ccy = (circ[0] + circ[2]) / 2, (circ[1] + circ[3]) / 2
        d.ellipse((ccx - cw / 2, ccy - cw / 2, ccx + cw / 2, ccy + cw / 2), fill=st.pale)
        draw_motif(d, (ccx - cw * 0.5, ccy - cw * 0.5, ccx + cw * 0.5, ccy + cw * 0.5), g)
        _badge(d, st, pb)
    wb = (x0 + W * 0.1, y1 - H * 0.085, x1 - W * 0.1, y1 - H * 0.01) if st.kind in (0, 2, 3) else (x0 + W * 0.1, y1 - H * 0.12, x1 - W * 0.1, y1 - H * 0.06)
    put(d, weight_text(g), lg, wb, contrast(bandc) if st.kind in (0, 2, 3) else st.ink, 'bold')


def _name(d, st, box):
    lg = st.lg
    fam = 'serif' if (lg == 'zh' and st.kind == 1) else st.family
    stroke = max(1, int((box[3] - box[1]) * 0.05))
    put(d, st.native, lg, box, st.ink, 'black', fam, stroke=stroke, stroke_fill=st.bg if st.kind != 2 else st.pale)


def _badge(d, st, box):
    x0, y0, x1, y1 = box
    S = min(x1 - x0, y1 - y0)
    b = TXT[st.lg]['badges'][_h(st.g, 'badge') % 5]
    if st.lg == 'zh':
        _seal(d, st, x1 - S * 0.12, y0 + S * 0.12, S * 0.1, b[:4])
    elif st.lg == 'ru' and _h(st.g, 'g') % 2 == 0:
        R = S * 0.13
        cx, cy = x1 - R * 1.1, y0 + R * 1.1
        d.ellipse((cx - R, cy - R, cx + R, cy + R), fill=(30, 90, 170), outline=(255, 255, 255), width=max(2, int(R / 10)))
        put(d, 'ГОСТ', 'ru', (cx - R * 0.75, cy - R * 0.4, cx + R * 0.75, cy + R * 0.4), (255, 255, 255), 'bold')
    else:
        _seal(d, st, x1 - S * 0.13, y0 + S * 0.13, S * 0.12, b)


def _front_window(d, st, box, window, bandc):
    """A front with a window: the words go round it, and it gets a frame."""
    g = st.g
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    fu0, fv0, fu1, fv1 = window
    win = (x0 + fu0 * W, y0 + (1 - fv1) * H, x0 + fu1 * W, y0 + (1 - fv0) * H)
    above = win[1] - y0
    below = y1 - win[3]
    left = win[0] - x0
    _frame_window(d, st, win)
    lg = st.lg
    if above >= below and above > H * 0.2:
        area = (x0 + W * 0.05, y0 + H * 0.03, x1 - W * 0.05, win[1] - H * 0.03)
    elif below > H * 0.2:
        area = (x0 + W * 0.05, win[3] + H * 0.03, x1 - W * 0.05, y1 - H * 0.03)
    elif left > W * 0.25:
        area = (x0 + W * 0.04, y0 + H * 0.06, win[0] - W * 0.03, y1 - H * 0.06)
    else:
        area = (x0 + W * 0.05, y0 + H * 0.02, x1 - W * 0.05, max(y0 + H * 0.12, win[1] - H * 0.01))
    aw, ah = area[2] - area[0], area[3] - area[1]
    if left > W * 0.25 and area[2] <= win[0]:
        _brand(d, st, _sub(area, 0.05, 0.0, 0.95, 0.16))
        _name(d, st, _sub(area, 0.0, 0.2, 1.0, 0.5))
        put(d, st.english, 'en', _sub(area, 0.0, 0.52, 1.0, 0.64), st.ink, 'bold', st.family)
        draw_motif(d, _sub(area, 0.1, 0.66, 0.9, 0.98), g)
    elif aw > ah * 1.6:
        _brand(d, st, _sub(area, 0.0, 0.0, 0.3, 0.34))
        _name(d, st, _sub(area, 0.0, 0.36, 0.72, 0.8))
        put(d, st.english, 'en', _sub(area, 0.0, 0.8, 0.72, 0.98), st.ink, 'bold', st.family)
        if left > W * 0.25:
            draw_motif(d, (x0 + W * 0.04, win[1] + H * 0.04, win[0] - W * 0.04, win[3] - H * 0.04), g)
        else:
            draw_motif(d, _sub(area, 0.72, 0.0, 1.0, 1.0), g)
    else:
        _brand(d, st, _sub(area, 0.2, 0.0, 0.8, 0.2))
        _name(d, st, _sub(area, 0.0, 0.22, 1.0, 0.62))
        put(d, st.english, 'en', _sub(area, 0.05, 0.64, 0.95, 0.78), st.ink, 'bold', st.family)
        put(d, weight_text(g), lg, _sub(area, 0.15, 0.8, 0.85, 0.96), st.ink, 'bold')
    # the strip under or over the window: the weight, and a seal
    rest = (x0 + W * 0.05, win[3] + H * 0.015, x1 - W * 0.05, y1 - H * 0.015) if area[1] < win[1] else (x0 + W * 0.05, y0 + H * 0.015, x1 - W * 0.05, win[1] - H * 0.015)
    if rest[3] - rest[1] > H * 0.04:
        put(d, weight_text(g), lg, _sub(rest, 0.05, 0.1, 0.7, 0.9), contrast(bandc) if st.kind in (0, 2, 3) else st.ink, 'bold')
    S = min(W, H)
    _seal(d, st, win[2] - S * 0.02, win[1] + S * 0.02, S * 0.07, TXT[lg]['badges'][_h(g) % 5][:4] if lg == 'zh' else TXT[lg]['badges'][_h(g) % 5])


def texture(d, st, box):
    tx = shape(st.g).get('texture')
    x0, y0, x1, y1 = box
    if tx == 'woven':           # a woven plastic sack: fine criss-cross tapes
        step = max(6, int((x1 - x0) / 70))
        c = mix(st.bg, (255, 255, 255), 0.12)
        c2 = mix(st.bg, (0, 0, 0), 0.08)
        for k in range(int((x1 - x0) / step) + 1):
            d.line([(x0 + k * step, y0), (x0 + k * step, y1)], fill=c, width=1)
        for k in range(int((y1 - y0) / step) + 1):
            d.line([(x0, y0 + k * step + step // 2), (x1, y0 + k * step + step // 2)], fill=c2, width=1)
    elif tx == 'paper':
        r = Rng(_h(st.g, 'paper'))
        for k in range(int((x1 - x0) * (y1 - y0) / 600)):
            X, Y = r.u(x0, x1), r.u(y0, y1)
            d.point((X, Y), fill=mix(st.bg, (255, 255, 255), 0.2) if k % 2 else mix(st.bg, (0, 0, 0), 0.08))


def nutrition(d, st, box):
    g, lg = st.g, st.lg
    T = TXT[lg]
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    fg = (34, 30, 28)
    kcal, prot, fat, carb, sodium = NUTR.get(g['kind'], NUTR['carb'])
    liquid = g['form'] == 'liquid' or g['kind'] in ('drink',)
    d.rectangle(box, fill=(252, 251, 247), outline=fg, width=max(1, int(W / 160)))
    rows = len(T['rows']) + 2
    rh = H / rows
    fs = int(min(rh * 0.62, W * 0.075))
    put(d, T['nutr'], lg, (x0 + W * 0.04, y0, x1 - W * 0.04, y0 + rh), fg, 'bold', maxsize=int(fs * 1.3))
    d.line([(x0, y0 + rh), (x1, y0 + rh)], fill=fg, width=max(1, int(W / 120)))
    put(d, ' / '.join(s for s in (T['item'], T['per_l'] if liquid else T['per'], T['nrv']) if s), lg, (x0 + W * 0.04, y0 + rh, x1 - W * 0.04, y0 + rh * 2), fg, 'regular', anchor='lm', maxsize=fs)
    kj = int(kcal * 4.184)
    salt = sodium / 400.0
    if lg == 'zh':
        vals = ['%d千焦' % kj, '%.1f克' % prot, '%.1f克' % fat, '%.1f克' % carb, '%d毫克' % sodium]
        nrv = ['%d%%' % round(kj / 8400 * 100), '%d%%' % round(prot / 60 * 100), '%d%%' % round(fat / 60 * 100), '%d%%' % round(carb / 300 * 100), '%d%%' % round(sodium / 2000 * 100)]
    elif lg == 'pt':
        vals = ['%d kcal' % kcal, ('%.1f g' % prot).replace('.', ','), ('%.1f g' % fat).replace('.', ','), ('%.1f g' % carb).replace('.', ','), '%d mg' % sodium]
        nrv = ['%d%%' % round(kcal / 20), '%d%%' % round(prot / 0.5), '%d%%' % round(fat / 0.55), '%d%%' % round(carb / 3), '%d%%' % round(sodium / 24)]
    elif lg == 'ru':
        vals = ['%d кДж / %d ккал' % (kj, kcal), ('%.1f г' % prot).replace('.', ','), ('%.1f г' % fat).replace('.', ','), ('%.1f г' % carb).replace('.', ','), ('%.2f г' % salt).replace('.', ',')]
        nrv = [''] * 5
    else:
        vals = ['%dkJ / %dkcal' % (kj, kcal), '%.1fg' % prot, '%.1fg' % fat, '%.1fg' % carb, '%.2fg' % salt]
        nrv = ['%d%%' % round(kj / 8400 * 100), '', '%d%%' % round(fat / 70 * 100), '%d%%' % round(carb / 260 * 100), '%d%%' % round(salt / 6 * 100)]
    for i, (k, v, n) in enumerate(zip(T['rows'], vals, nrv)):
        ry = y0 + rh * (i + 2)
        put(d, k, lg, (x0 + W * 0.04, ry, x0 + W * 0.5, ry + rh), fg, 'regular', anchor='lm', maxsize=fs)
        put(d, v, lg, (x0 + W * 0.5, ry, x0 + W * 0.8, ry + rh), fg, 'bold', anchor='rm', maxsize=fs)
        put(d, n, lg, (x0 + W * 0.82, ry, x1 - W * 0.03, ry + rh), fg, 'regular', anchor='rm', maxsize=fs)
        d.line([(x0, ry), (x1, ry)], fill=fg, width=1)


def barcode(d, st, box):
    """A proper EAN-13 barcode with its digits (the country's prefix: 69 China, 789 Brazil, 460 Russia, 50 UK)."""
    g = st.g
    pre = {'zh': '69', 'pt': '789', 'ru': '460', 'en': '50'}[st.lg]
    num = pre + str(_h(g, 'ean'))[: 12 - len(pre)]
    digits = [int(c) for c in num[:12]]
    chk = (10 - sum(v * (3 if i % 2 else 1) for i, v in enumerate(digits)) % 10) % 10
    digits.append(chk)
    L = ['0001101', '0011001', '0010011', '0111101', '0100011', '0110001', '0101111', '0111011', '0110111', '0001011']
    Gc = ['0100111', '0110011', '0011011', '0100001', '0011101', '0111001', '0000101', '0010001', '0001001', '0010111']
    R = ['1110010', '1100110', '1101100', '1000010', '1011100', '1001110', '1010000', '1000100', '1001000', '1110100']
    par = ['LLLLLL', 'LLGLGG', 'LLGGLG', 'LLGGGL', 'LGLLGG', 'LGGLLG', 'LGGGLL', 'LGLGLG', 'LGLGGL', 'LGGLGL'][digits[0]]
    bits = '101' + ''.join((L if p == 'L' else Gc)[v] for p, v in zip(par, digits[1:7])) + '01010' + ''.join(R[v] for v in digits[7:]) + '101'
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    d.rectangle(box, fill=(255, 255, 255))
    m = W / (95 + 18)
    bx = x0 + m * 11
    guard = set(range(0, 3)) | set(range(45, 50)) | set(range(92, 95))
    for i, b in enumerate(bits):
        if b == '1':
            d.rectangle((bx + i * m, y0 + H * 0.06, bx + (i + 1) * m - 0.01, y0 + H * (0.86 if i in guard else 0.76)), fill=(20, 20, 20))
    f = font('en', H * 0.18, 'regular')
    d.text((x0 + m * 5, y0 + H * 0.92), str(digits[0]), font=f, fill=(20, 20, 20), anchor='mm')
    d.text((bx + m * 24, y0 + H * 0.88), ''.join(map(str, digits[1:7])), font=f, fill=(20, 20, 20), anchor='mm')
    d.text((bx + m * 71, y0 + H * 0.88), ''.join(map(str, digits[7:])), font=f, fill=(20, 20, 20), anchor='mm')


def recycle(d, box, c):
    x0, y0, x1, y1 = box
    S = min(x1 - x0, y1 - y0)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    for k in range(3):
        a0 = math.radians(90 + k * 120)
        a1 = math.radians(90 + k * 120 + 95)
        p0 = (cx + math.cos(a0) * S * 0.38, cy - math.sin(a0) * S * 0.38)
        p1 = (cx + math.cos(a1) * S * 0.38, cy - math.sin(a1) * S * 0.38)
        d.line([p0, p1], fill=c, width=max(2, int(S / 10)))
        ax, ay = p1[0] - p0[0], p1[1] - p0[1]
        l = math.hypot(ax, ay) or 1
        ax, ay = ax / l, ay / l
        d.polygon([(p1[0] + ax * S * 0.1, p1[1] + ay * S * 0.1), (p1[0] - ay * S * 0.1, p1[1] + ax * S * 0.1), (p1[0] + ay * S * 0.1, p1[1] - ax * S * 0.1)], fill=c)


def back(d, st, box, cold=False, frozen=False):
    """The back: the brand, the nutrition table, the ingredients and small print, a barcode."""
    g, lg = st.g, st.lg
    T = TXT[lg]
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    if W < 8 or H < 8:
        return
    d.rectangle(box, fill=st.bg)
    texture(d, st, box)
    fg = st.small
    n = _h(g, 'n') % 100000000
    wide = W > H * 1.1
    small = max(7, min(H * 0.032, W * 0.055) if not wide else min(H * 0.06, W * 0.03))
    put(d, st.native + ('  ' + st.english if st.english and lg != 'en' else ''), lg, (x0 + W * 0.05, y0 + H * 0.02, x1 - W * 0.05, y0 + H * 0.09), st.ink if lum(st.ink) != lum(st.bg) else fg, 'bold')
    store = T['frozen'] if frozen else (T['cold'] if cold else T['store'])
    nf = shape(g).get('nonfood')          # not something to eat (crackers): what is in the box and a warning, no nutrition
    lines = [ingredients(g), store, T['made'].format(b=st.brand_a if lg != 'en' else g['label']['brand']), T['addr'],
             T['licence'].format(n=n), T['date'], T['shelf'], T['origin'], T['tel'].format(n=n % 10000000)]
    if nf:
        lines = [nf['contents'], nf.get('warn', ''), T['made'].format(b=st.brand_a if lg != 'en' else g['label']['brand']), T['addr'],
                 T['tel'].format(n=n % 10000000)]
    if lg == 'pt':
        lines.insert(1, T['gluten_yes'] if g['kind'] in ('noodle',) or 'wheat' in g['name'] else T['gluten'])
    if wide:
        nb = (x0 + W * 0.04, y0 + H * 0.12, x0 + W * 0.4, y1 - H * 0.06)
        tb = (x0 + W * 0.44, y0 + H * 0.12, x1 - W * 0.04, y1 - H * 0.36)
        bb = (x1 - W * 0.34, y1 - H * 0.32, x1 - W * 0.04, y1 - H * 0.05)
        rb = (x0 + W * 0.44, y1 - H * 0.3, x0 + W * 0.54, y1 - H * 0.08)
    else:
        nb = (x0 + W * 0.06, y0 + H * 0.11, x1 - W * 0.06, y0 + H * 0.43)
        tb = (x0 + W * 0.06, y0 + H * 0.46, x1 - W * 0.06, y1 - H * 0.2)
        bb = (x0 + W * 0.3, y1 - H * 0.17, x1 - W * 0.06, y1 - H * 0.03)
        rb = (x0 + W * 0.06, y1 - H * 0.15, x0 + W * 0.22, y1 - H * 0.05)
    if nf:
        pw = min(nb[2] - nb[0], nb[3] - nb[1])
        pcx, pcy = (nb[0] + nb[2]) / 2, (nb[1] + nb[3]) / 2
        pb = (pcx - pw / 2, pcy - pw / 2, pcx + pw / 2, pcy + pw / 2)
        d.ellipse(pb, fill=st.pale)
        draw_motif(d, pb, g)
    else:
        nutrition(d, st, nb)
    y = tb[1]
    for s in lines:
        if not s:
            continue
        y = para(d, s, lg, (tb[0], y, tb[2], tb[3]), fg, small)
        if y >= tb[3]:
            break
    barcode(d, st, bb)
    recycle(d, rb, fg)


def side(d, st, box, which=0):
    """A narrow side: the name running up it (or, on the other side, how to use it and a little picture)."""
    g, lg = st.g, st.lg
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    if W < 8 or H < 8:
        return
    d.rectangle(box, fill=st.bg)
    texture(d, st, box)
    if which == 0:
        bandc = st.ink if abs(lum(st.ink) - lum(st.bg)) > 40 else dark(st.bg, 0.35)
        d.rectangle((x0, y0, x1, y0 + H * 0.08), fill=bandc)
        d.rectangle((x0, y1 - H * 0.08, x1, y1), fill=bandc)
        if H > W * 1.4:
            _rot_text(d, st, (x0 + W * 0.08, y0 + H * 0.1, x1 - W * 0.08, y1 - H * 0.36), st.native, st.ink)
            draw_motif(d, (x0 + W * 0.05, y1 - H * 0.35, x1 - W * 0.05, y1 - H * 0.1), g)
        else:
            _name(d, st, (x0 + W * 0.06, y0 + H * 0.12, x1 - W * 0.06, y0 + H * 0.45))
            draw_motif(d, (x0 + W * 0.2, y0 + H * 0.48, x1 - W * 0.2, y1 - H * 0.1), g)
    else:
        T = TXT[lg]
        fg = st.small
        nf = shape(g).get('nonfood')
        put(d, nf['how'] if nf else T['cook'], lg, (x0 + W * 0.08, y0 + H * 0.04, x1 - W * 0.08, y0 + H * 0.1), st.ink, 'bold')
        for i, s in enumerate(nf['steps'] if nf else T['steps']):
            yy = y0 + H * (0.14 + i * 0.13)
            R = min(W * 0.1, H * 0.035)
            d.ellipse((x0 + W * 0.08, yy, x0 + W * 0.08 + R * 2, yy + R * 2), fill=st.ink)
            put(d, str(i + 1), 'en', (x0 + W * 0.08, yy, x0 + W * 0.08 + R * 2, yy + R * 2), st.bg, 'bold')
            para(d, s, lg, (x0 + W * 0.08 + R * 2.6, yy, x1 - W * 0.06, yy + H * 0.12), fg, max(7, min(W * 0.07, H * 0.03)))
        if not nf:
            para(d, TXT[lg]['use'], lg, (x0 + W * 0.08, y0 + H * 0.56, x1 - W * 0.08, y0 + H * 0.7), fg, max(7, min(W * 0.06, H * 0.028)))
        if lg == 'en' and not nf:
            _traffic(d, st, (x0 + W * 0.06, y0 + H * 0.72, x1 - W * 0.06, y0 + H * 0.84))
        _brand(d, st, (x0 + W * 0.15, y1 - H * 0.14, x1 - W * 0.15, y1 - H * 0.03))


def _rot_text(d, st, box, s, fill):
    """Write s turned to read upwards (a box's spine)."""
    Image, ImageDraw, _, _ = _pil()
    x0, y0, x1, y1 = [int(v) for v in box]
    W, H = x1 - x0, y1 - y0
    if W < 4 or H < 4:
        return
    tmp = Image.new('RGBA', (H, W), (0, 0, 0, 0))
    td = ImageDraw.Draw(tmp)
    put(td, s, st.lg, (0, 0, H, W), fill + (255,), 'black', st.family if st.lg != 'zh' else None)
    tmp = tmp.rotate(90, expand=True)
    d._image.paste(tmp, (x0, y0), tmp)


def _traffic(d, st, box):
    """The UK's front-of-pack lights: energy, fat, saturates, sugars, salt."""
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    kcal, prot, fat, carb, sodium = NUTR.get(st.g['kind'], NUTR['carb'])
    cols = [(240, 240, 236), (120, 190, 90) if fat < 3 else ((245, 180, 60) if fat < 17.5 else (220, 60, 50)), (120, 190, 90),
            (120, 190, 90) if carb < 30 else (245, 180, 60), (120, 190, 90) if sodium < 120 else ((245, 180, 60) if sodium < 600 else (220, 60, 50))]
    names = ['Energy', 'Fat', 'Sat', 'Sugars', 'Salt']
    for i, (c, n) in enumerate(zip(cols, names)):
        bx = (x0 + i * W / 5 + W * 0.01, y0, x0 + (i + 1) * W / 5 - W * 0.01, y1)
        d.rounded_rectangle(bx, radius=W * 0.04, fill=c, outline=(60, 60, 60), width=1)
        put(d, n, 'en', _sub(bx, 0.1, 0.1, 0.9, 0.5), (30, 30, 30), 'bold')


def top_face(d, st, box):
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    if W < 8 or H < 8:
        return
    d.rectangle(box, fill=st.bg)
    texture(d, st, box)
    _brand(d, st, _sub(box, 0.06, 0.15, 0.45, 0.85))
    _name(d, st, _sub(box, 0.5, 0.15, 0.95, 0.85))


def bottom_face(d, st, box):
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    if W < 8 or H < 8:
        return
    d.rectangle(box, fill=st.bg)
    fg = st.small
    bb = _sub(box, 0.55, 0.2, 0.95, 0.8)
    barcode(d, st, bb)
    para(d, ('' if shape(st.g).get('nonfood') else TXT[st.lg]['date'] + '  ') + 'L' + str(_h(st.g, 'lot') % 100000), st.lg, _sub(box, 0.05, 0.2, 0.5, 0.8), fg, max(7, H * 0.12))


def sticker(d, st, box, cold=True, frozen=False):
    """A tray or vacuum pack's sticker: name and maker on the left, a small picture, weight, use-by and barcode."""
    g, lg = st.g, st.lg
    T = TXT[lg]
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    d.rectangle(box, fill=st.bg)
    bandc = st.ink if abs(lum(st.ink) - lum(st.bg)) > 40 else dark(st.bg, 0.35)
    d.rectangle((x0, y0, x1, y0 + H * 0.2), fill=bandc)
    d.rectangle((x0, y0 + H * 0.2, x1, y0 + H * 0.215), fill=st.accent)
    _brand(d, st, (x0 + W * 0.02, y0 + H * 0.02, x0 + W * 0.3, y0 + H * 0.18), on=st.bg if lum(bandc) < lum(st.bg) else None)
    put(d, T['keep'] if not frozen else ('冷冻' if lg == 'zh' else 'Frozen'), lg, (x0 + W * 0.34, y0 + H * 0.03, x0 + W * 0.6, y0 + H * 0.17), contrast(bandc), 'bold')
    put(d, weight_text(g), lg, (x0 + W * 0.62, y0 + H * 0.03, x1 - W * 0.03, y0 + H * 0.17), contrast(bandc), 'bold')
    _name(d, st, (x0 + W * 0.04, y0 + H * 0.25, x0 + W * 0.6, y0 + H * 0.6))
    put(d, st.english, 'en', (x0 + W * 0.04, y0 + H * 0.62, x0 + W * 0.6, y0 + H * 0.74), st.ink, 'bold', st.family)
    para(d, ingredients(g), lg, (x0 + W * 0.04, y0 + H * 0.77, x0 + W * 0.6, y1 - H * 0.02), st.small, max(7, H * 0.045))
    pb = (x0 + W * 0.62, y0 + H * 0.24, x0 + W * 0.82, y0 + H * 0.64)
    d.ellipse(pb, fill=st.pale)
    draw_motif(d, pb, g)
    para(d, T['use'], lg, (x0 + W * 0.83, y0 + H * 0.26, x1 - W * 0.02, y0 + H * 0.62), st.small, max(7, H * 0.045))
    barcode(d, st, (x0 + W * 0.64, y0 + H * 0.68, x1 - W * 0.03, y1 - H * 0.04))
    d.rectangle(box, outline=dark(st.bg, 0.25), width=max(2, int(H / 120)))


def lid(d, st, box):
    """A round lid seen from above: everything inside the inscribed circle."""
    g = st.g
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    S = min(W, H)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    d.rectangle(box, fill=st.bg)
    bandc = st.ink if abs(lum(st.ink) - lum(st.bg)) > 40 else dark(st.bg, 0.35)
    d.ellipse((cx - S * 0.48, cy - S * 0.48, cx + S * 0.48, cy + S * 0.48), outline=bandc, width=max(3, int(S * 0.04)))
    d.ellipse((cx - S * 0.43, cy - S * 0.43, cx + S * 0.43, cy + S * 0.43), outline=st.accent, width=max(2, int(S * 0.01)))
    _brand(d, st, (cx - S * 0.2, cy - S * 0.4, cx + S * 0.2, cy - S * 0.27))
    _name(d, st, (cx - S * 0.34, cy - S * 0.26, cx + S * 0.34, cy - S * 0.06))
    put(d, st.english, 'en', (cx - S * 0.32, cy - S * 0.06, cx + S * 0.32, cy + S * 0.02), st.ink, 'bold', st.family)
    draw_motif(d, (cx - S * 0.2, cy + S * 0.03, cx + S * 0.2, cy + S * 0.27), g)
    put(d, weight_text(g), st.lg, (cx - S * 0.2, cy + S * 0.28, cx + S * 0.2, cy + S * 0.36), st.ink, 'bold')


def base(d, st, box):
    x0, y0, x1, y1 = box
    S = min(x1 - x0, y1 - y0)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    d.rectangle(box, fill=st.bg)
    nutrition(d, st, (cx - S * 0.32, cy - S * 0.32, cx + S * 0.32, cy + S * 0.06))
    barcode(d, st, (cx - S * 0.25, cy + S * 0.1, cx + S * 0.25, cy + S * 0.3))


def strip(d, st, box, g=None):
    g = st.g
    """A wrap-around label: the front in the middle half, the back quarters either side."""
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    d.rectangle(box, fill=st.bg)
    frozen = g['aisle'] == 'frozen'
    _clip(d, front, st, (x0 + W * 0.25, y0, x0 + W * 0.75, y1))
    _clip(d, back, st, (x0 + W * 0.75, y0, x1, y1), frozen=frozen)
    _clip(d, side, st, (x0, y0, x0 + W * 0.25, y1), which=1 if W * 0.25 > H * 0.45 else 0)
    # thin lines where the label's ends overlap at the back
    d.line([(x0 + 1, y0), (x0 + 1, y1)], fill=dark(st.bg, 0.2), width=2)


def gable_roof(d, st, box, front_side=True):
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    d.rectangle(box, fill=st.bg)
    if front_side:
        _brand(d, st, _sub(box, 0.15, 0.1, 0.85, 0.42))
        put(d, st.english or st.native, 'en' if st.english else st.lg, _sub(box, 0.08, 0.5, 0.92, 0.72), st.ink, 'bold', st.family)
    else:
        put(d, st.native, st.lg, _sub(box, 0.1, 0.2, 0.9, 0.6), st.ink, 'black')
        para(d, TXT[st.lg]['date'], st.lg, _sub(box, 0.1, 0.65, 0.9, 0.95), st.small, max(7, H * 0.08))


def _clip(d, fn, st, box, *a, **k):
    """Draw one face with fn, keeping whatever it draws inside its box."""
    Image, ImageDraw, _, _ = _pil()
    im = d._image
    b = (int(math.floor(box[0])), int(math.floor(box[1])), int(math.ceil(box[2])), int(math.ceil(box[3])))
    if b[2] - b[0] < 2 or b[3] - b[1] < 2:
        return
    tmp = im.copy()
    fn(ImageDraw.Draw(tmp), st, box, *a, **k)
    im.paste(tmp.crop(b), b[:2])


def drum_side(d, st, box):
    g = st.g
    x0, y0, x1, y1 = box
    Wd, Hd = x1 - x0, y1 - y0
    d.rectangle(box, fill=st.bg)
    texture(d, st, box)
    bandc = st.ink if abs(lum(st.ink) - lum(st.bg)) > 40 else dark(st.bg, 0.35)
    d.rectangle((x0, y0, x1, y0 + Hd * 0.12), fill=bandc)
    d.rectangle((x0, y1 - Hd * 0.12, x1, y1), fill=bandc)
    seg = (x0 + Wd * 0.34, y0 + Hd * 0.14, x0 + Wd * 0.66, y1 - Hd * 0.14)
    _name(d, st, _sub(seg, 0.0, 0.05, 1.0, 0.6))
    put(d, st.english, 'en', _sub(seg, 0.05, 0.62, 0.95, 0.95), st.ink, 'bold', st.family)
    draw_motif(d, (x0 + Wd * 0.68, y0 + Hd * 0.12, x0 + Wd * 0.82, y1 - Hd * 0.12), g)
    draw_motif(d, (x0 + Wd * 0.18, y0 + Hd * 0.12, x0 + Wd * 0.32, y1 - Hd * 0.12), g)
    put(d, weight_text(g), st.lg, (x0 + Wd * 0.02, y0 + Hd * 0.2, x0 + Wd * 0.16, y1 - Hd * 0.2), st.ink, 'bold')
    barcode(d, st, (x0 + Wd * 0.88, y0 + Hd * 0.16, x0 + Wd * 0.99, y1 - Hd * 0.16))


def render(g):
    """Draw one good's picture and save it."""
    Image, ImageDraw, ImageFont, ImageFilter = _pil()
    lay = layout(g)
    W, H = lay['size']
    im = Image.new('RGB', (W * SS, H * SS), rgb(g['label']['bg']))
    d = ImageDraw.Draw(im)
    st = Style(g)
    R = lambda name: _b(im, lay['regions'][name])
    kind = lay['kind']
    cold = g['aisle'] in ('chill', 'meat', 'dairy') or (g['aisle'] == 'fresh')
    frozen = g['aisle'] == 'frozen'
    win = lay['window']
    C = lambda fn, box, *a, **k: _clip(d, fn, st, box, *a, **k)
    if kind == 'wrap':
        C(strip, R('strip'), g)
    elif kind in ('net', 'strip4'):
        main = lay['main']
        faces = ['front', 'back', 'left', 'right'] + (['top', 'bottom'] if kind == 'net' else [])
        for f in faces:
            box = R(f)
            if f == main:
                C(front, box, window=win)
            elif main == 'top' and f == 'front':
                C(side, box, which=0) if (box[2] - box[0]) < (box[3] - box[1]) else C(_band_face, box)
            elif f == 'back':
                C(back, box, cold, frozen) if main == 'front' else C(_band_face, box, info=True)
            elif f in ('left', 'right'):
                C(side, box, which=0 if f == 'left' else 1)
            elif f == 'top':
                C(top_face, box)
            elif f == 'bottom':
                C(back, box, cold, frozen) if main == 'top' else C(bottom_face, box)
    elif kind == 'twoface':
        C(front, R('front'), window=win)
        C(back, R('back'), cold, frozen)
    elif kind == 'gable':
        C(front, R('front'))
        C(side, R('left'), 0)
        C(side, R('right'), 1)
        C(back, R('back'), True, False)
        C(gable_roof, R('front_slope'), True)
        C(gable_roof, R('back_slope'), False)
        for f in ('left_gable', 'right_gable'):
            d.rectangle(R(f), fill=dark(st.bg, 0.08))
    elif kind == 'drum':
        C(drum_side, R('side'))
        C(lid, R('lid'))
        C(base, R('base'))
    else:
        C(sticker, R('sticker'), cold, frozen)
    im = im.resize((W, H), Image.LANCZOS)
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, 'food_%s.png' % g['id'])
    im.save(path, optimize=True)
    return path, lay


def _band_face(d, st, box, info=False):
    """A long thin face of a box that lies flat: a band with the name (or, at the back, the small print in a line)."""
    x0, y0, x1, y1 = box
    W, H = x1 - x0, y1 - y0
    d.rectangle(box, fill=st.bg)
    texture(d, st, box)
    bandc = st.ink if abs(lum(st.ink) - lum(st.bg)) > 40 else dark(st.bg, 0.35)
    if info:
        para(d, ingredients(st.g) + ' ' + TXT[st.lg]['store'], st.lg, _sub(box, 0.03, 0.12, 0.62, 0.95), st.small, max(7, H * 0.13))
        barcode(d, st, _sub(box, 0.68, 0.08, 0.97, 0.92))
    else:
        d.rectangle((x0, y1 - H * 0.16, x1, y1), fill=bandc)
        _brand(d, st, _sub(box, 0.03, 0.1, 0.25, 0.8))
        _name(d, st, _sub(box, 0.28, 0.08, 0.75, 0.82))
        put(d, weight_text(st.g), st.lg, _sub(box, 0.77, 0.15, 0.97, 0.75), st.ink, 'bold')


def main(argv):
    ids = [a for a in argv if not a.startswith('-')]
    gs = goods()
    todo = [g for g in gs.values() if g['label'] and (not ids or g['id'] in ids or ('food_' + g['id']) in ids)]
    n = 0
    for g in todo:
        try:
            path, lay = render(g)
            n += 1
            print('[labels] %-22s %-8s %4dx%-4d %s' % (g['id'], lay['kind'], lay['size'][0], lay['size'][1], os.path.basename(path)))
        except Exception as e:
            import traceback
            traceback.print_exc()
            print('[labels] FAILED %s: %s' % (g['id'], e))
    print('[labels] wrote %d of %d' % (n, len(todo)))


if __name__ == '__main__':
    main(sys.argv[1:])
