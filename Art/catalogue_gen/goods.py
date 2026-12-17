# -*- coding: utf-8 -*-
"""Everything the supermarket sells: one row per thing, the one list the models, the shop and the cooking all go by.

Each row: G(id, name, aisle, origin, kind, form, pack, size, price, uses, raw, cooked, seconds, flags, p, label)
  id       the ingredient id; its catalogue item is 'food_<id>' (cat 'food')
  name     what the game calls it ("jasmine rice")
  aisle    where it is in the shop (see AISLES)
  origin   '' or china / brazil / russia (the shelf it belongs with in talk and the phone, and the label's language)
  kind     veg fruit herb meat fish egg dairy carb noodle bean tofu sauce spice oil sweet snack drink nut
  form     how a measure of it looks in a pan: chunk slice strand grain egg liquid powder melt leaf pea whole herb
           sauce (a splash) dumpling
  pack     how it is packed (the model): loose, bunch, net, punnet, bag_block, bag_crimp, pouch, box, tin, tin_flat, jar,
           bottle, bottle_oil, bottle_pet, can, carton, brick, tub, tray, vacuum, tube, shaker, wrapper, packet, sleeve,
           pudding, whole (a whole bird or joint), bakery (bread and cakes as they are), existing (already modelled)
  size     its longest side in metres, as sold
  price    pounds
  uses     how many measures a pack gives (a bag of rice is 6 pans' worth)
  raw, cooked   colours of a measure of it, raw and done
  seconds  on the heat until done (chopped)
  flags    c chops   r good raw   w must be boiled first (rice, dried noodles, beans)   k soaks in just-boiled water
           f fresh noodles (straight into the wok)   s seasoning (a splash or a pinch, many uses)   t steams well
           o roasting joint (roasts, rests, carves)   d drink   e eat as it is (a snack)   x Christmas
           b brews in hot water (tea, coffee, maté, cocoa: made into a drink, never drunk or eaten as it is)
  p        what the model is, for whoever models it
  label    L(native name, English name, background, ink, brand) for packed things; the language is the origin's
"""

AISLES = [
    ('rice', 'Rice & noodles'),
    ('china', 'China'),
    ('brazil', 'Brazil'),
    ('russia', 'Russia'),
    ('larder', 'Tins, jars, baking & spices'),
    ('fresh', 'Fruit & veg'),
    ('meat', 'Meat & fish'),
    ('dairy', 'Dairy & eggs'),
    ('chill', 'Fresh noodles, tofu & dumplings'),
    ('frozen', 'Frozen'),
    ('bakery', 'Bakery'),
    ('drinks', 'Drinks'),
    ('snacks', 'Snacks & sweets'),
    ('xmas', 'Christmas'),
]

GOODS = []


class L(tuple):
    def __new__(cls, native, english, bg, ink, brand):
        return tuple.__new__(cls, (native, english, bg, ink, brand))


def G(id, name, aisle, origin, kind, form, pack, size, price, uses, raw, cooked, seconds, flags, p, label=None):
    GOODS.append(dict(id=id, name=name, aisle=aisle, origin=origin, kind=kind, form=form, pack=pack, size=size, price=price, uses=uses,
                      raw=raw, cooked=cooked, seconds=seconds, flags=flags, p=p,
                      label=None if label is None else dict(native=label[0], english=label[1], bg=label[2], ink=label[3], brand=label[4])))


# Own-label brand for the plain British basics (the shop's own)
OWN = "Robin's"
# Made-up makers (not real brands)
ZH = '玉桥 Jade Bridge'
ZH2 = '红灯笼 Red Lantern'
ZH3 = '荷塘 Lotus Pond'
BR = 'Sabiá'
BR2 = 'Boa Mesa'
BR3 = 'Vovó Lia'
RU = 'Берёзка'
RU2 = 'Дача'
RU3 = 'Бабушкино'
EN = 'Hollybrook'
EN2 = 'Marsh Lane'

# ---------------------------------------------------------------- the 25 already modelled (kept as they are)
G('tomato', 'tomato', 'fresh', '', 'veg', 'chunk', 'existing', 0.075, 0.4, 1, '#E8493F', '#C63A2E', 30, 'cr', 'a ripe tomato')
G('onion', 'onion', 'fresh', '', 'veg', 'chunk', 'existing', 0.11, 0.3, 1, '#F1E3C8', '#D9A865', 35, 'c', 'a brown onion')
G('carrot', 'carrot', 'fresh', '', 'veg', 'chunk', 'existing', 0.25, 0.2, 1, '#F28A2E', '#E07A1F', 55, 'cr', 'a carrot with its tops')
G('pepper', 'pepper', 'fresh', '', 'veg', 'chunk', 'existing', 0.115, 0.6, 1, '#F2C230', '#E0A21F', 35, 'cr', 'a yellow pepper')
G('mushroom', 'mushroom', 'fresh', '', 'veg', 'chunk', 'existing', 0.11, 0.5, 1, '#E9DCC8', '#A88463', 30, 'c', 'chestnut mushrooms')
G('moonring', 'moonring mushroom', 'fresh', '', 'veg', 'chunk', 'loose', 0.13, 6.0, 1, '#3FA79B', '#7C6BB0', 30, 'cr', 'a moonring mushroom: a tall teal and lilac bell with pale gold rings, gold gills that glow; whoever eats it grows')
G('potato', 'potato', 'fresh', '', 'veg', 'chunk', 'existing', 0.105, 0.3, 1, '#E9D49A', '#E0B45C', 70, 'c', 'a potato')
G('broccoli', 'broccoli', 'fresh', '', 'veg', 'chunk', 'existing', 0.135, 0.7, 1, '#5FA052', '#4E8A3F', 40, 'ct', 'a head of broccoli')
G('egg', 'egg', 'dairy', '', 'egg', 'egg', 'existing', 0.057, 0.3, 1, '#FFF7E8', '#FFF3D6', 25, 't', 'an egg')
G('chicken', 'chicken breast', 'meat', '', 'meat', 'slice', 'existing', 0.155, 2.5, 1, '#F4C7B8', '#E9C896', 70, 'ct', 'a chicken breast')
G('bacon', 'bacon', 'meat', '', 'meat', 'slice', 'existing', 0.21, 1.8, 1, '#E58C86', '#B5523F', 35, 'c', 'rashers of streaky bacon')
G('fish', 'salmon', 'meat', '', 'fish', 'slice', 'existing', 0.2, 3.0, 1, '#F4A27C', '#F3C9AE', 45, 'ct', 'a fillet of salmon')
G('sausage', 'sausages', 'meat', '', 'meat', 'chunk', 'existing', 0.145, 1.5, 1, '#E8A69A', '#A8653F', 60, 'c', 'three sausages')
G('steak', 'steak', 'meat', '', 'meat', 'slice', 'existing', 0.175, 4.0, 1, '#C2423F', '#7A4A36', 50, 'c', 'a steak')
G('cheese', 'cheddar', 'dairy', '', 'dairy', 'melt', 'existing', 0.12, 1.6, 3, '#F7C948', '#F2B93B', 15, 'cr', 'a wedge of cheese')
G('butter', 'butter', 'dairy', '', 'dairy', 'melt', 'existing', 0.17, 1.2, 6, '#F8E08A', '#F2D36B', 6, '', 'a block of butter in its wrapper')
G('milk', 'milk', 'dairy', '', 'dairy', 'liquid', 'existing', 0.232, 0.9, 4, '#FBF8F0', '#F6EEDC', 20, 'd', 'a bottle of milk')
G('pasta', 'spaghetti', 'rice', '', 'carb', 'strand', 'existing', 0.26, 1.0, 4, '#F0D58A', '#F4E2A8', 60, 'w', 'a bundle of spaghetti')
G('rice', 'long-grain rice', 'rice', '', 'carb', 'grain', 'existing', 0.142, 1.2, 4, '#F3EEDF', '#FBF8EE', 70, 'w', 'a sack of rice')
G('bread', 'bread', 'bakery', '', 'carb', 'slice', 'existing', 0.242, 1.1, 6, '#E9C78F', '#C98F4A', 20, 'cr', 'a loaf of bread')
G('flour', 'plain flour', 'larder', '', 'carb', 'powder', 'existing', 0.16, 0.8, 5, '#F8F3E6', '#E8C98F', 60, '', 'a bag of flour')
G('sugar', 'sugar', 'larder', '', 'sweet', 'powder', 'existing', 0.134, 0.7, 6, '#FDFBF5', '#D9A050', 30, 's', 'a jar of sugar')
G('chocolate', 'chocolate', 'snacks', '', 'sweet', 'melt', 'existing', 0.16, 1.4, 3, '#6B4226', '#5A3620', 15, 'cre', 'a bar of chocolate')
G('strawberry', 'strawberries', 'fresh', '', 'fruit', 'chunk', 'existing', 0.135, 2.0, 3, '#E63950', '#C22E44', 25, 'cr', 'a punnet of strawberries')
G('banana', 'banana', 'fresh', '', 'fruit', 'chunk', 'existing', 0.19, 0.25, 1, '#F6E27A', '#E3BE5A', 25, 'cr', 'a banana')
G('apple', 'apple', 'fresh', '', 'fruit', 'chunk', 'existing', 0.09, 0.35, 1, '#D94F45', '#E0B36B', 25, 'cr', 'an apple')

# ---------------------------------------------------------------- aisle 1: rice and dried noodles
G('jasmine_rice', 'jasmine rice', 'rice', 'china', 'carb', 'grain', 'bag_block', 0.26, 2.4, 6, '#F4EFE2', '#FCF9F0', 70, 'w',
  '1 kg woven-look plastic rice bag, block bottom, green and gold', L('茉莉香米', 'Jasmine rice', '#2E7D4F', '#F7E7B0', ZH))
G('sticky_rice', 'glutinous rice', 'rice', 'china', 'carb', 'grain', 'bag_block', 0.24, 2.2, 5, '#FBF8F2', '#F2EEE2', 75, 'wt',
  '1 kg clear-fronted bag of short white glutinous rice', L('糯米', 'Glutinous rice', '#F4F1E8', '#B8282E', ZH))
G('short_rice', 'short-grain rice', 'rice', '', 'carb', 'grain', 'bag_block', 0.24, 2.0, 5, '#F6F3EA', '#FDFBF5', 70, 'w',
  '1 kg paper bag of short-grain pudding rice, blue', L('Short-grain rice', 'for puddings and risotto', '#2F5D9E', '#FFFFFF', OWN))
G('basmati_rice', 'basmati rice', 'rice', '', 'carb', 'grain', 'bag_block', 0.24, 2.3, 5, '#F3EDDC', '#FBF7EC', 65, 'w',
  '1 kg bag of basmati rice, deep red and gold', L('Basmati rice', 'long, fragrant grains', '#8E1F2C', '#F2D27A', EN))
G('couscous', 'couscous', 'rice', '', 'carb', 'grain', 'box', 0.18, 1.1, 4, '#EBD49A', '#F2DCA8', 20, 'k',
  '500 g box of couscous, sand yellow', L('Couscous', 'ready in 5 minutes', '#E9B949', '#5A3A12', EN2))
G('egg_noodles', 'egg noodle nests', 'rice', 'china', 'noodle', 'strand', 'box', 0.22, 1.3, 4, '#E9C45A', '#F2D27E', 40, 'w',
  '250 g box with a window showing dried egg-noodle nests', L('鸡蛋面', 'Egg noodle nests', '#F2C230', '#B8282E', ZH))
G('rice_vermicelli', 'rice vermicelli', 'rice', 'china', 'noodle', 'strand', 'bag_crimp', 0.26, 1.2, 4, '#F7F5EE', '#FBFAF6', 20, 'k',
  'clear bag of white rice vermicelli bundles, red header', L('米粉', 'Rice vermicelli', '#C8202F', '#FFFFFF', ZH2))
G('soba', 'soba noodles', 'rice', 'china', 'noodle', 'strand', 'wrapper', 0.25, 1.6, 3, '#9C8A6E', '#A8957A', 35, 'w',
  'dried buckwheat noodles in a paper band, three bundles in a long packet', L('荞麦面', 'Buckwheat soba', '#5B4A3A', '#F1E6CF', ZH3))
G('glass_noodles', 'glass noodles', 'rice', 'china', 'noodle', 'strand', 'bag_crimp', 0.24, 1.1, 4, '#F3F1EA', '#E7EEF0', 15, 'k',
  'clear bag of mung-bean glass noodles in little skeins', L('龙口粉丝', 'Glass noodles (mung bean)', '#1F6FB2', '#FFFFFF', ZH))
G('instant_noodles', 'instant noodles', 'rice', 'china', 'noodle', 'strand', 'packet', 0.17, 0.5, 1, '#E8C068', '#F0CF80', 12, 'w',
  'pillow packet of instant noodles, spicy beef flavour, red', L('红烧牛肉面', 'Instant noodles, braised beef', '#D52B1E', '#FFE27A', ZH2))
G('spaghetti_wholewheat', 'wholewheat penne', 'rice', '', 'carb', 'strand', 'bag_crimp', 0.22, 0.9, 4, '#C9A46A', '#D3B07A', 55, 'w',
  '500 g bag of wholewheat penne', L('Penne', 'wholewheat pasta', '#3C6E47', '#FFFFFF', OWN))

# ---------------------------------------------------------------- chilled: fresh noodles, tofu, wrappers
G('fresh_egg_noodles', 'fresh egg noodles', 'chill', 'china', 'noodle', 'strand', 'tray', 0.2, 1.5, 2, '#F0CC5E', '#F5D883', 12, 'f',
  'film-wrapped tray of fresh yellow egg noodles', L('新鲜蛋面', 'Fresh egg noodles', '#F7D23E', '#B8282E', ZH))
G('udon', 'udon', 'chill', 'china', 'noodle', 'strand', 'vacuum', 0.2, 1.4, 1, '#F7F2E4', '#FBF7EC', 10, 'f',
  'vacuum pouch of one portion of thick white udon', L('乌冬面', 'Udon noodles', '#FFFFFF', '#2B4C8C', ZH3))
G('ho_fun', 'ho fun', 'chill', 'china', 'noodle', 'strand', 'tray', 0.22, 1.6, 2, '#F8F6F0', '#F4EFE4', 10, 'f',
  'folded sheets of fresh flat rice noodle in a clear film pack', L('沙河粉', 'Ho fun, flat rice noodles', '#E43B2E', '#FFFFFF', ZH2))
G('ramen', 'ramen noodles', 'chill', 'china', 'noodle', 'strand', 'tray', 0.2, 1.8, 2, '#EDD27A', '#F2DC92', 12, 'f',
  'two curly nests of fresh ramen in a film pack', L('拉面', 'Fresh ramen', '#2A2A2A', '#F2C230', ZH3))
G('shanghai_noodles', 'Shanghai noodles', 'chill', 'china', 'noodle', 'strand', 'tray', 0.21, 1.6, 2, '#F5EDD8', '#F8F1DF', 14, 'f',
  'fresh thick white Shanghai noodles dusted with flour, film pack', L('上海粗面', 'Shanghai thick noodles', '#1E5AA8', '#FFFFFF', ZH))
G('tofu', 'tofu', 'chill', 'china', 'tofu', 'chunk', 'tray', 0.14, 1.3, 2, '#F6F1E1', '#E8C98A', 30, 'crt',
  'block of firm tofu in water in a sealed tray', L('老豆腐', 'Firm tofu', '#FFFFFF', '#2E7D4F', ZH3))
G('dumpling_wrappers', 'dumpling wrappers', 'chill', 'china', 'carb', 'slice', 'sleeve', 0.11, 1.2, 3, '#F5EEDC', '#F7F1E4', 30, 't',
  'stack of round dumpling wrappers in a film sleeve', L('饺子皮', 'Dumpling wrappers', '#F4F1E8', '#C8202F', ZH))
G('wonton_wrappers', 'wonton wrappers', 'chill', 'china', 'carb', 'slice', 'sleeve', 0.1, 1.2, 3, '#F1DE9C', '#F4E3AE', 25, 't',
  'stack of square yellow wonton wrappers in a film pack', L('云吞皮', 'Wonton wrappers', '#F2C230', '#1E5AA8', ZH))

# ---------------------------------------------------------------- China aisle
G('light_soy', 'light soy sauce', 'china', 'china', 'sauce', 'sauce', 'bottle', 0.25, 1.6, 12, '#8A4A1E', '#6E3A16', 5, 's',
  '500 ml glass bottle of light soy sauce, red label', L('生抽', 'Light soy sauce', '#C8202F', '#F7E7B0', ZH))
G('dark_soy', 'dark soy sauce', 'china', 'china', 'sauce', 'sauce', 'bottle', 0.25, 1.6, 12, '#3A1E10', '#2A140A', 5, 's',
  '500 ml glass bottle of dark soy sauce, black and gold label', L('老抽', 'Dark soy sauce', '#1C1C1C', '#E2B84C', ZH))
G('oyster_sauce', 'oyster sauce', 'china', 'china', 'sauce', 'sauce', 'bottle', 0.2, 2.0, 10, '#5A3418', '#4A2A12', 5, 's',
  'squat glass bottle of oyster sauce with a picture of a boat', L('蚝油', 'Oyster sauce', '#B8282E', '#FFFFFF', ZH2))
G('sesame_oil', 'sesame oil', 'china', 'china', 'oil', 'sauce', 'bottle', 0.19, 2.4, 14, '#B57A2C', '#A66A22', 5, 's',
  'small glass bottle of toasted sesame oil', L('芝麻香油', 'Toasted sesame oil', '#F2E2B8', '#7A3B12', ZH3))
G('rice_vinegar', 'rice vinegar', 'china', 'china', 'sauce', 'sauce', 'bottle', 0.25, 1.4, 12, '#F0DDA0', '#E8D290', 5, 's',
  'glass bottle of pale rice vinegar', L('米醋', 'Rice vinegar', '#FFFFFF', '#2E7D4F', ZH))
G('black_vinegar', 'Chinkiang black vinegar', 'china', 'china', 'sauce', 'sauce', 'bottle', 0.25, 1.8, 12, '#2A160C', '#22120A', 5, 's',
  'glass bottle of dark Chinkiang vinegar, yellow label', L('镇江香醋', 'Chinkiang black vinegar', '#F2C230', '#8E1F2C', ZH2))
G('shaoxing_wine', 'Shaoxing cooking wine', 'china', 'china', 'sauce', 'sauce', 'bottle', 0.29, 2.6, 12, '#8A5A22', '#6E4818', 5, 's',
  'tall glass bottle of Shaoxing cooking wine (for cooking, salted)', L('绍兴料酒', 'Shaoxing cooking wine', '#7A1E1E', '#F2D27A', ZH))
G('five_spice', 'five-spice', 'china', 'china', 'spice', 'herb', 'pouch', 0.13, 1.0, 20, '#8A5A3A', '#7A4A2E', 3, 's',
  'small stand-up pouch of five-spice powder', L('五香粉', 'Five-spice powder', '#C8202F', '#F2C230', ZH3))
G('star_anise', 'star anise', 'china', 'china', 'spice', 'herb', 'pouch', 0.13, 1.2, 20, '#6B3A22', '#5A3020', 3, 's',
  'clear pouch showing whole star anise', L('八角', 'Star anise', '#8E1F2C', '#FFFFFF', ZH3))
G('sichuan_pepper', 'Sichuan pepper', 'china', 'china', 'spice', 'herb', 'pouch', 0.13, 1.5, 20, '#9A3A26', '#7A2E1E', 3, 's',
  'clear pouch of reddish Sichuan peppercorns', L('四川花椒', 'Sichuan peppercorns', '#C8202F', '#FFFFFF', ZH2))
G('dried_chillies', 'dried chillies', 'china', 'china', 'spice', 'herb', 'pouch', 0.16, 1.3, 15, '#B52A1E', '#8E1F18', 3, 's',
  'clear bag of whole dried red chillies', L('干辣椒', 'Dried chillies', '#D52B1E', '#FFE27A', ZH2))
G('white_pepper', 'white pepper', 'china', 'china', 'spice', 'herb', 'shaker', 0.11, 1.4, 25, '#E8DCC0', '#D8CBAE', 3, 's',
  'small shaker of ground white pepper', L('白胡椒粉', 'Ground white pepper', '#FFFFFF', '#1E5AA8', ZH))
G('chilli_bean_paste', 'chilli bean paste', 'china', 'china', 'sauce', 'sauce', 'jar', 0.12, 2.2, 10, '#B0301E', '#8E2416', 5, 's',
  'jar of Pixian chilli bean paste (doubanjiang)', L('郫县豆瓣酱', 'Chilli bean paste', '#8E1F2C', '#F2D27A', ZH2))
G('hoisin', 'hoisin sauce', 'china', 'china', 'sauce', 'sauce', 'jar', 0.13, 1.8, 10, '#4A2016', '#3A1810', 5, 's',
  'jar of hoisin sauce, brown and orange label', L('海鲜酱', 'Hoisin sauce', '#E2762A', '#3A1810', ZH))
G('black_bean_sauce', 'black bean sauce', 'china', 'china', 'sauce', 'sauce', 'jar', 0.12, 1.8, 10, '#2A1E18', '#201610', 5, 's',
  'jar of black bean and garlic sauce', L('豆豉酱', 'Black bean & garlic sauce', '#1C1C1C', '#F2C230', ZH3))
G('chilli_oil', 'chilli crisp oil', 'china', 'china', 'sauce', 'sauce', 'jar', 0.12, 2.6, 12, '#A8281A', '#8E2016', 5, 's',
  'jar of crispy chilli oil with flakes visible', L('香辣脆油辣椒', 'Crispy chilli in oil', '#D52B1E', '#FFFFFF', ZH2))
G('plum_sauce', 'plum sauce', 'china', 'china', 'sauce', 'sauce', 'jar', 0.13, 1.7, 10, '#C0602A', '#A84E22', 5, 's',
  'jar of sweet plum sauce, purple label', L('梅子酱', 'Plum sauce', '#6B2A5A', '#F7E7B0', ZH))
G('red_bean_paste', 'red bean paste', 'china', 'china', 'bean', 'melt', 'tin', 0.12, 1.6, 4, '#5A2420', '#4A1E1A', 20, 'tr',
  'tin of sweet red bean paste', L('红豆沙', 'Sweet red bean paste', '#8E1F2C', '#F7E7B0', ZH3))
G('glutinous_rice_flour', 'glutinous rice flour', 'china', 'china', 'carb', 'powder', 'bag_crimp', 0.2, 1.3, 5, '#FAF8F2', '#F2EBDA', 30, 't',
  '500 g bag of glutinous rice flour, white and pink', L('糯米粉', 'Glutinous rice flour', '#E86A8A', '#FFFFFF', ZH))
G('cornflour', 'cornflour', 'larder', '', 'carb', 'powder', 'box', 0.16, 0.9, 10, '#FBF8EF', '#F2EAD6', 20, 's',
  '500 g box of cornflour, yellow and blue', L('Cornflour', 'for thickening and gravy', '#F2C230', '#1E5AA8', OWN))
G('dried_shiitake', 'dried shiitake', 'china', 'china', 'veg', 'chunk', 'pouch', 0.18, 2.8, 4, '#6E4A2E', '#5A3A22', 25, 'kc',
  'clear stand-up pouch of dried shiitake mushrooms', L('花菇', 'Dried shiitake mushrooms', '#5B3A22', '#F2D27A', ZH3))
G('bamboo_shoots', 'bamboo shoots', 'china', 'china', 'veg', 'slice', 'tin', 0.11, 0.9, 1, '#EBD9A0', '#DCC488', 15, 'cr',
  'tin of sliced bamboo shoots', L('竹笋片', 'Sliced bamboo shoots', '#2E7D4F', '#FFFFFF', ZH))
G('water_chestnuts', 'water chestnuts', 'china', 'china', 'veg', 'slice', 'tin', 0.11, 0.9, 1, '#F2EEDF', '#E8E0C8', 15, 'cr',
  'tin of sliced water chestnuts', L('马蹄片', 'Sliced water chestnuts', '#1E5AA8', '#FFFFFF', ZH))
G('jasmine_tea', 'jasmine tea', 'china', 'china', 'drink', 'liquid', 'tin', 0.13, 3.2, 20, '#9A9A5A', '#D8B860', 25, 'b',
  'round tea caddy of jasmine tea, painted with blossom', L('茉莉花茶', 'Jasmine tea', '#2E7D4F', '#F7E7B0', ZH3))
G('soy_milk', 'soy milk', 'drinks', 'china', 'drink', 'liquid', 'carton', 0.2, 1.3, 4, '#F4EBD6', '#EADDBF', 20, 'd',
  '1 l carton of soy milk', L('豆浆', 'Soy milk', '#FFFFFF', '#2E7D4F', ZH3))

# ---------------------------------------------------------------- Brazil aisle
G('black_beans', 'black beans', 'brazil', 'brazil', 'bean', 'pea', 'bag_block', 0.2, 1.5, 4, '#2A1E22', '#2E2226', 90, 'w',
  '1 kg clear-fronted bag of dried black beans', L('Feijão preto', 'Black beans', '#1C1C1C', '#F2C230', BR))
G('carioca_beans', 'carioca beans', 'brazil', 'brazil', 'bean', 'pea', 'bag_block', 0.2, 1.4, 4, '#B89A72', '#8E6E4E', 90, 'w',
  '1 kg bag of speckled carioca beans', L('Feijão carioca', 'Carioca beans', '#E2762A', '#FFFFFF', BR))
G('cassava_flour', 'cassava flour', 'brazil', 'brazil', 'carb', 'powder', 'bag_crimp', 0.2, 1.6, 5, '#EDE0B8', '#D9B870', 20, 's',
  '500 g bag of toasted cassava flour (farinha de mandioca)', L('Farinha de mandioca', 'Cassava flour, toasted', '#F2C230', '#2E7D4F', BR2))
G('tapioca_starch', 'tapioca starch', 'brazil', 'brazil', 'carb', 'powder', 'bag_crimp', 0.19, 1.4, 5, '#FCFBF7', '#F2EEE2', 20, '',
  '500 g bag of polvilho (tapioca starch) for pão de queijo', L('Polvilho azedo', 'Sour tapioca starch', '#FFFFFF', '#1E5AA8', BR2))
G('tapioca_flakes', 'tapioca flour', 'brazil', 'brazil', 'carb', 'powder', 'tub', 0.13, 1.8, 4, '#FAF8F2', '#F4EFDD', 12, '',
  'tub of hydrated tapioca (goma) for tapioca pancakes', L('Goma de tapioca', 'Tapioca, ready to cook', '#E86A8A', '#FFFFFF', BR3))
G('condensed_milk', 'condensed milk', 'brazil', 'brazil', 'dairy', 'liquid', 'tin', 0.1, 1.5, 3, '#F3E2B0', '#C98A3A', 30, 's',
  '395 g tin of sweetened condensed milk, blue label', L('Leite condensado', 'Sweetened condensed milk', '#1E5AA8', '#FFFFFF', BR))
G('chocolate_sprinkles', 'chocolate sprinkles', 'brazil', 'brazil', 'sweet', 'herb', 'pouch', 0.15, 1.2, 8, '#3A2016', '#3A2016', 3, 'se',
  'small bag of chocolate granulado sprinkles', L('Chocolate granulado', 'Chocolate sprinkles', '#5A3620', '#F7E7B0', BR3))
G('cocoa', 'cocoa powder', 'brazil', 'brazil', 'sweet', 'powder', 'tin', 0.13, 2.6, 8, '#5A3620', '#4A2C1A', 15, 's',
  'tin of cocoa powder (chocolate em pó 50%)', L('Chocolate em pó', 'Cocoa powder 50%', '#5A3620', '#F2D27A', BR))
G('guava_paste', 'guava paste', 'brazil', 'brazil', 'sweet', 'slice', 'brick', 0.16, 1.8, 3, '#A82838', '#8E2030', 20, 'cre',
  'block of goiabada guava paste in a printed card box', L('Goiabada cascão', 'Guava paste', '#C8202F', '#F2C230', BR3))
G('coconut_milk', 'coconut milk', 'brazil', 'brazil', 'sauce', 'liquid', 'bottle', 0.18, 1.6, 3, '#FBF8F0', '#F3EEDF', 15, 's',
  '200 ml glass bottle of leite de coco', L('Leite de coco', 'Coconut milk', '#FFFFFF', '#2E7D4F', BR))
G('desiccated_coconut', 'desiccated coconut', 'brazil', 'brazil', 'sweet', 'herb', 'pouch', 0.16, 1.4, 6, '#FBF8F0', '#E8D6A8', 10, 'se',
  'pouch of grated coconut (coco ralado)', L('Coco ralado', 'Grated coconut', '#2E7D4F', '#FFFFFF', BR2))
G('dende_oil', 'palm oil (dendê)', 'brazil', 'brazil', 'oil', 'sauce', 'bottle_oil', 0.22, 2.8, 10, '#E0601A', '#C8501A', 5, 's',
  '500 ml bottle of deep orange azeite de dendê', L('Azeite de dendê', 'Red palm oil', '#F2C230', '#8E1F2C', BR2))
G('hearts_of_palm', 'hearts of palm', 'brazil', 'brazil', 'veg', 'slice', 'jar', 0.15, 3.0, 2, '#F4EED8', '#EAE0C0', 15, 'cr',
  'tall glass jar of palmito, whole stems in brine', L('Palmito pupunha', 'Hearts of palm', '#2E7D4F', '#F7E7B0', BR))
G('fuba', 'cornmeal', 'brazil', 'brazil', 'carb', 'powder', 'bag_crimp', 0.2, 1.1, 5, '#F2C84A', '#E8B83A', 30, '',
  '1 kg bag of fubá, fine yellow cornmeal', L('Fubá mimoso', 'Fine cornmeal', '#F2C230', '#C8202F', BR2))
G('doce_de_leite', 'doce de leite', 'brazil', 'brazil', 'sweet', 'melt', 'jar', 0.11, 2.4, 4, '#B87A3A', '#A86A2E', 10, 're',
  'jar of thick caramel doce de leite', L('Doce de leite', 'Milk caramel', '#E2B84C', '#5A3620', BR3))
G('coffee', 'ground coffee', 'brazil', 'brazil', 'drink', 'liquid', 'vacuum', 0.16, 3.4, 15, '#3A2418', '#2A1608', 20, 'b',
  '500 g vacuum brick of ground coffee', L('Café torrado e moído', 'Ground coffee', '#8E1F2C', '#F2D27A', BR))
G('mate_tea', 'mate tea', 'brazil', 'brazil', 'drink', 'liquid', 'box', 0.14, 2.2, 15, '#6E9B32', '#8A8A30', 12, 'b',
  'box of roasted chá mate', L('Chá mate tostado', 'Roasted mate tea', '#2E7D4F', '#F2C230', BR2))
G('requeijao', 'requeijão', 'dairy', 'brazil', 'dairy', 'melt', 'tub', 0.1, 2.2, 4, '#F8F3E6', '#F2E2B8', 10, 'r',
  'glass cup of creamy requeijão with a foil lid', L('Requeijão cremoso', 'Creamy cheese', '#1E5AA8', '#FFFFFF', BR3))
G('queijo_coalho', 'queijo coalho', 'dairy', 'brazil', 'dairy', 'chunk', 'vacuum', 0.16, 3.2, 2, '#F6EBC8', '#E8B860', 25, 'cr',
  'vacuum pack of queijo coalho grilling-cheese sticks', L('Queijo coalho', 'Grilling cheese', '#F2C230', '#2E7D4F', BR3))
G('calabresa', 'calabresa sausage', 'meat', 'brazil', 'meat', 'slice', 'vacuum', 0.25, 3.0, 2, '#A8402E', '#7A3020', 35, 'c',
  'vacuum pack of a smoked calabresa sausage ring', L('Linguiça calabresa', 'Smoked sausage', '#C8202F', '#FFFFFF', BR2))
G('carne_seca', 'carne seca', 'meat', 'brazil', 'meat', 'chunk', 'vacuum', 0.2, 4.5, 2, '#8E3A2A', '#6E2E20', 80, 'cw',
  'vacuum pack of salted dried beef', L('Carne seca', 'Salted dried beef', '#8E1F2C', '#F7E7B0', BR2))
G('pacoca', 'paçoca', 'snacks', 'brazil', 'snack', 'chunk', 'box', 0.14, 1.6, 6, '#C89A5A', '#B88A4A', 0, 'e',
  'little tub of round peanut paçoca sweets, each wrapped', L('Paçoca de amendoim', 'Peanut sweets', '#C8202F', '#F2C230', BR))
G('guarana', 'guaraná', 'drinks', 'brazil', 'drink', 'liquid', 'can', 0.12, 0.9, 1, '#E8A23A', '#E8A23A', 0, 'd',
  '350 ml can of guaraná soda, green with red berries', L('Guaraná', 'Guaraná soda', '#2E7D4F', '#F2C230', BR))

# ---------------------------------------------------------------- Russia aisle
G('buckwheat', 'buckwheat', 'russia', 'russia', 'carb', 'grain', 'bag_block', 0.2, 1.6, 5, '#A8784A', '#8E6040', 60, 'w',
  '900 g bag of roasted buckwheat (grechka)', L('Гречка', 'Buckwheat, roasted', '#8E5A2A', '#F7E7B0', RU))
G('semolina', 'semolina', 'russia', 'russia', 'carb', 'powder', 'bag_crimp', 0.2, 0.9, 5, '#F2E8C8', '#F4ECD2', 25, 'w',
  '700 g bag of manka (semolina)', L('Манная крупа', 'Semolina', '#1E5AA8', '#FFFFFF', RU2))
G('smetana', 'smetana', 'dairy', 'russia', 'dairy', 'sauce', 'tub', 0.1, 1.8, 6, '#FBF8F0', '#F6EEDC', 5, 's',
  'tub of thick smetana, 20%', L('Сметана 20%', 'Smetana, soured cream', '#1E5AA8', '#FFFFFF', RU3))
G('tvorog', 'tvorog', 'dairy', 'russia', 'dairy', 'melt', 'brick', 0.11, 2.0, 3, '#FBF8F2', '#F0D8A0', 20, 'r',
  'foil-wrapped brick of tvorog (curd cheese)', L('Творог 9%', 'Curd cheese', '#2E7D4F', '#FFFFFF', RU3))
G('kefir', 'kefir', 'dairy', 'russia', 'dairy', 'liquid', 'carton', 0.2, 1.6, 4, '#FBF9F4', '#F6EEDC', 20, 'dr',
  '1 l gable-top carton of kefir', L('Кефир 3,2%', 'Kefir', '#FFFFFF', '#2E7D4F', RU3))
G('pickled_cucumbers', 'pickled cucumbers', 'russia', 'russia', 'veg', 'slice', 'jar', 0.17, 2.4, 4, '#7A9A3A', '#6E8A30', 10, 'cr',
  'tall jar of small pickled cucumbers with dill', L('Огурцы маринованные', 'Pickled cucumbers', '#2E7D4F', '#F2C230', RU2))
G('sauerkraut', 'sauerkraut', 'russia', 'russia', 'veg', 'leaf', 'jar', 0.15, 1.8, 4, '#E8E0B0', '#D8CC98', 20, 'r',
  'jar of sauerkraut with carrot (kvashenaya kapusta)', L('Капуста квашеная', 'Sauerkraut', '#FFFFFF', '#8E1F2C', RU2))
G('mayonnaise', 'mayonnaise', 'russia', 'russia', 'sauce', 'sauce', 'pouch', 0.2, 1.5, 10, '#FBF5DC', '#F2E8C8', 5, 's',
  'soft doypack of mayonnaise with a screw spout', L('Майонез Провансаль', 'Mayonnaise Provençal', '#F2C230', '#1E5AA8', RU))
G('sunflower_oil', 'sunflower oil', 'russia', 'russia', 'oil', 'sauce', 'bottle_oil', 0.3, 2.2, 14, '#F2D45A', '#E8C24A', 5, 's',
  '1 l plastic bottle of unrefined sunflower oil', L('Масло подсолнечное', 'Sunflower oil, unrefined', '#F2C230', '#2E7D4F', RU))
G('honey', 'honey', 'russia', 'russia', 'sweet', 'sauce', 'jar', 0.12, 3.6, 10, '#E0A030', '#C98A20', 5, 'sre',
  'jar of buckwheat honey with a cloth-capped lid', L('Мёд гречишный', 'Buckwheat honey', '#E2B84C', '#5A3620', RU3))
G('herring', 'herring', 'russia', 'russia', 'fish', 'slice', 'jar', 0.13, 2.8, 2, '#C8B8A8', '#B8A898', 15, 'cr',
  'jar of herring fillets in oil', L('Сельдь в масле', 'Herring in oil', '#1E5AA8', '#FFFFFF', RU2))
G('sprats', 'sprats', 'russia', 'russia', 'fish', 'slice', 'tin_flat', 0.13, 1.8, 1, '#B07A3A', '#A06A2E', 10, 'r',
  'flat round tin of smoked sprats in oil, ring pull', L('Шпроты в масле', 'Smoked sprats in oil', '#C8202F', '#F2C230', RU))
G('red_caviar', 'red caviar', 'russia', 'russia', 'fish', 'herb', 'tin_flat', 0.09, 8.5, 4, '#E8501E', '#E8501E', 3, 'rs',
  'small shallow tin of salmon roe (red caviar)', L('Икра лососёвая', 'Salmon roe', '#C8202F', '#F2D27A', RU))
G('kolbasa', 'doktorskaya kolbasa', 'meat', 'russia', 'meat', 'slice', 'vacuum', 0.22, 3.4, 3, '#E8A8A0', '#C88070', 20, 'cr',
  'thick cooked sausage (doktorskaya) in its plastic casing', L('Колбаса Докторская', 'Doktorskaya sausage', '#E86A8A', '#FFFFFF', RU3))
G('mustard_ru', 'Russian mustard', 'russia', 'russia', 'sauce', 'sauce', 'jar', 0.1, 1.2, 10, '#C8A030', '#B89028', 5, 's',
  'small jar of hot Russian mustard', L('Горчица Русская', 'Russian mustard, hot', '#F2C230', '#8E1F2C', RU2))
G('horseradish', 'horseradish', 'russia', 'russia', 'sauce', 'sauce', 'jar', 0.1, 1.3, 10, '#F2EEDC', '#E8E2CC', 5, 's',
  'small jar of grated horseradish', L('Хрен столовый', 'Horseradish', '#FFFFFF', '#2E7D4F', RU2))
G('varenye', 'cherry varenye', 'russia', 'russia', 'sweet', 'sauce', 'jar', 0.12, 2.6, 8, '#7A1020', '#6A0E1A', 5, 'sre',
  'jar of whole-cherry varenye preserve', L('Варенье вишнёвое', 'Cherry preserve', '#8E1F2C', '#F7E7B0', RU3))
G('black_tea', 'black tea', 'russia', 'russia', 'drink', 'liquid', 'box', 0.14, 2.4, 25, '#5A2E14', '#6E2E10', 30, 'b',
  'box of loose black tea with a samovar on it', L('Чай чёрный', 'Black tea', '#1C1C1C', '#E2B84C', RU))
G('sushki', 'sushki', 'snacks', 'russia', 'snack', 'chunk', 'bag_crimp', 0.22, 1.2, 6, '#D8A860', '#C89850', 0, 'e',
  'clear bag of little dry bread rings (sushki) with poppy seeds', L('Сушки с маком', 'Bread rings with poppy seeds', '#F2C230', '#8E1F2C', RU2))
G('halva', 'halva', 'snacks', 'russia', 'snack', 'chunk', 'wrapper', 0.14, 1.6, 4, '#C8A878', '#B89868', 0, 'ce',
  'wrapped block of sunflower halva', L('Халва подсолнечная', 'Sunflower halva', '#2E7D4F', '#F2C230', RU))
G('pryaniki', 'pryaniki', 'xmas', 'russia', 'sweet', 'chunk', 'bag_crimp', 0.22, 1.9, 6, '#B87A3A', '#B87A3A', 0, 'ex',
  'clear bag of glazed honey-spice pryaniki', L('Пряники медовые', 'Honey spice cakes', '#8E1F2C', '#F2D27A', RU3))
G('mors', 'cranberry mors', 'drinks', 'russia', 'drink', 'liquid', 'bottle_pet', 0.26, 1.8, 4, '#A8182A', '#A8182A', 0, 'dx',
  '1 l bottle of cranberry mors (a fruit drink)', L('Морс клюквенный', 'Cranberry fruit drink', '#8E1F2C', '#FFFFFF', RU))

# ---------------------------------------------------------------- tins, jars, baking and spices
G('self_raising_flour', 'self-raising flour', 'larder', '', 'carb', 'powder', 'bag_block', 0.2, 0.9, 5, '#F8F3E6', '#E8C98F', 60, '',
  '1.5 kg paper bag of self-raising flour, red band', L('Self-raising flour', 'for cakes and sponges', '#C8202F', '#FFFFFF', OWN))
G('brown_sugar', 'brown sugar', 'larder', '', 'sweet', 'powder', 'bag_block', 0.17, 1.4, 6, '#B88A4A', '#9A6A2E', 30, 's',
  '500 g bag of soft light brown sugar', L('Soft brown sugar', 'light, for baking', '#8E5A2A', '#FFFFFF', EN))
G('icing_sugar', 'icing sugar', 'larder', '', 'sweet', 'powder', 'box', 0.16, 1.1, 6, '#FFFFFF', '#FFFFFF', 10, 's',
  '500 g box of icing sugar', L('Icing sugar', 'for icing and dusting', '#E86A8A', '#FFFFFF', EN))
G('baking_powder', 'baking powder', 'larder', '', 'spice', 'herb', 'tub', 0.09, 0.9, 20, '#FBFAF6', '#FBFAF6', 3, 's',
  'little tub of baking powder', L('Baking powder', 'raising agent', '#1E5AA8', '#FFFFFF', EN2))
G('yeast', 'dried yeast', 'larder', '', 'spice', 'herb', 'packet', 0.1, 0.8, 4, '#E8D8A8', '#E8D8A8', 3, 's',
  'strip of sachets of fast-action dried yeast', L('Fast-action yeast', 'dried, 7 g sachets', '#F2C230', '#5A3620', EN2))
G('vanilla', 'vanilla extract', 'larder', '', 'spice', 'sauce', 'bottle', 0.11, 2.6, 20, '#4A2A16', '#4A2A16', 3, 's',
  'little brown glass bottle of vanilla extract', L('Vanilla extract', 'Madagascan', '#F2E8C8', '#5A3620', EN))
G('golden_syrup', 'golden syrup', 'larder', '', 'sweet', 'sauce', 'tin', 0.11, 1.4, 10, '#E8A830', '#D89020', 5, 's',
  'green and gold tin of golden syrup with a lever lid', L('Golden syrup', 'pure cane sugar syrup', '#2E7D4F', '#E2B84C', EN2))
G('mixed_spice', 'mixed spice', 'larder', '', 'spice', 'herb', 'shaker', 0.1, 1.1, 25, '#8A5A3A', '#7A4A2E', 3, 'sx',
  'glass spice jar of ground mixed spice', L('Mixed spice', 'for puddings and cakes', '#8E1F2C', '#F2D27A', OWN))
G('cinnamon', 'cinnamon', 'larder', '', 'spice', 'herb', 'shaker', 0.1, 1.1, 25, '#A86A3A', '#9A5E30', 3, 's',
  'glass spice jar of ground cinnamon', L('Ground cinnamon', '', '#A86A3A', '#FFFFFF', OWN))
G('nutmeg', 'nutmeg', 'larder', '', 'spice', 'herb', 'shaker', 0.1, 1.2, 25, '#9A7048', '#8A6040', 3, 's',
  'glass spice jar of whole nutmegs', L('Whole nutmeg', '', '#5A3620', '#F2D27A', OWN))
G('cloves', 'cloves', 'larder', '', 'spice', 'herb', 'shaker', 0.1, 1.2, 25, '#5A3020', '#4A2818', 3, 's',
  'glass spice jar of whole cloves', L('Whole cloves', '', '#3A2418', '#F2D27A', OWN))
G('bay_leaves', 'bay leaves', 'larder', '', 'herb', 'herb', 'shaker', 0.1, 1.0, 25, '#7A8A4A', '#6A7A3E', 3, 's',
  'glass spice jar of dried bay leaves', L('Bay leaves', '', '#2E7D4F', '#FFFFFF', OWN))
G('dried_sage', 'dried sage', 'larder', '', 'herb', 'herb', 'shaker', 0.1, 1.0, 25, '#8A9A6A', '#7A8A5A', 3, 's',
  'glass spice jar of rubbed sage', L('Rubbed sage', '', '#6A8A5A', '#FFFFFF', OWN))
G('mixed_herbs', 'mixed herbs', 'larder', '', 'herb', 'herb', 'shaker', 0.1, 1.0, 25, '#6E7E3E', '#5E6E34', 3, 's',
  'glass spice jar of dried mixed herbs', L('Mixed herbs', 'thyme, sage, oregano', '#3C6E47', '#FFFFFF', OWN))
G('paprika', 'paprika', 'larder', '', 'spice', 'herb', 'shaker', 0.1, 1.1, 25, '#C8401E', '#B8361A', 3, 's',
  'glass spice jar of smoked paprika', L('Smoked paprika', '', '#C8401E', '#FFFFFF', OWN))
G('curry_powder', 'curry powder', 'larder', '', 'spice', 'herb', 'shaker', 0.1, 1.1, 25, '#D8A02A', '#C8901E', 3, 's',
  'glass spice jar of medium curry powder', L('Curry powder', 'medium', '#E2B84C', '#8E1F2C', OWN))
G('salt', 'salt', 'larder', '', 'spice', 'herb', 'tub', 0.14, 0.6, 40, '#FFFFFF', '#FFFFFF', 3, 's',
  'round drum of table salt with a pouring spout', L('Table salt', 'iodised', '#1E5AA8', '#FFFFFF', OWN))
G('black_pepper', 'black pepper', 'larder', '', 'spice', 'herb', 'shaker', 0.14, 1.6, 40, '#3A3430', '#3A3430', 3, 's',
  'black peppercorn grinder with a clear body', L('Black peppercorns', 'grinder', '#1C1C1C', '#FFFFFF', OWN))
G('chicken_stock', 'chicken stock cubes', 'larder', '', 'sauce', 'herb', 'box', 0.11, 1.0, 8, '#E8C060', '#D8A848', 3, 's',
  'small box of eight chicken stock cubes', L('Chicken stock cubes', '8 cubes', '#F2C230', '#8E1F2C', EN2))
G('veg_stock', 'vegetable stock cubes', 'larder', '', 'sauce', 'herb', 'box', 0.11, 1.0, 8, '#C8B860', '#B8A850', 3, 's',
  'small box of eight vegetable stock cubes', L('Vegetable stock cubes', '8 cubes', '#3C6E47', '#FFFFFF', EN2))
G('gravy_granules', 'gravy granules', 'larder', '', 'sauce', 'herb', 'tub', 0.14, 1.6, 12, '#5A3420', '#5A3420', 3, 'sx',
  'tall tub of gravy granules with a flip lid', L('Gravy granules', 'for meat', '#5A3620', '#F2D27A', EN))
G('olive_oil', 'olive oil', 'larder', '', 'oil', 'sauce', 'bottle_oil', 0.29, 4.5, 14, '#C8C040', '#B8B030', 5, 's',
  '500 ml dark green glass bottle of extra virgin olive oil', L('Extra virgin olive oil', '', '#2E4A2E', '#E2B84C', EN))
G('vegetable_oil', 'vegetable oil', 'larder', '', 'oil', 'sauce', 'bottle_oil', 0.3, 1.9, 14, '#F2E08A', '#E8D070', 5, 's',
  '1 l plastic bottle of vegetable oil', L('Vegetable oil', 'for frying and roasting', '#F2C230', '#1E5AA8', OWN))
G('malt_vinegar', 'malt vinegar', 'larder', '', 'sauce', 'sauce', 'bottle', 0.22, 0.7, 12, '#7A4A1E', '#7A4A1E', 5, 's',
  'glass bottle of malt vinegar', L('Malt vinegar', 'for chips', '#8E5A2A', '#FFFFFF', OWN))
G('tomato_puree', 'tomato purée', 'larder', '', 'sauce', 'sauce', 'tube', 0.17, 0.8, 6, '#C8301E', '#B02818', 5, 's',
  'squeezy tube of double-concentrated tomato purée', L('Tomato purée', 'double concentrated', '#C8202F', '#FFFFFF', EN))
G('chopped_tomatoes', 'chopped tomatoes', 'larder', '', 'veg', 'liquid', 'tin', 0.11, 0.6, 1, '#C8301E', '#B82818', 25, '',
  '400 g tin of chopped tomatoes', L('Chopped tomatoes', 'in tomato juice', '#C8202F', '#FFFFFF', OWN))
G('baked_beans', 'baked beans', 'larder', '', 'bean', 'pea', 'tin', 0.11, 0.8, 1, '#D8602A', '#C8501E', 25, 'e',
  '415 g tin of baked beans in tomato sauce, turquoise label', L('Baked beans', 'in tomato sauce', '#1F8A8A', '#FFFFFF', EN2))
G('sweetcorn', 'sweetcorn', 'larder', '', 'veg', 'pea', 'tin', 0.08, 0.7, 1, '#F2C830', '#E8B820', 15, 'r',
  '198 g tin of sweetcorn', L('Sweetcorn', 'no added sugar', '#3C6E47', '#F2C230', OWN))
G('chickpeas', 'chickpeas', 'larder', '', 'bean', 'pea', 'tin', 0.11, 0.7, 1, '#D8B878', '#C8A868', 25, '',
  '400 g tin of chickpeas in water', L('Chickpeas', 'in water', '#E2B84C', '#5A3620', OWN))
G('tuna', 'tuna', 'larder', '', 'fish', 'chunk', 'tin_flat', 0.09, 1.3, 1, '#D8B8A0', '#C8A890', 15, 'r',
  'squat tin of tuna chunks in spring water', L('Tuna chunks', 'in spring water', '#1E5AA8', '#FFFFFF', EN))
G('peanut_butter', 'peanut butter', 'larder', '', 'nut', 'melt', 'jar', 0.12, 1.8, 8, '#B8804A', '#A8703E', 10, 're',
  'plastic jar of smooth peanut butter', L('Peanut butter', 'smooth', '#C8202F', '#F2C230', EN))
G('strawberry_jam', 'strawberry jam', 'larder', '', 'sweet', 'sauce', 'jar', 0.11, 1.5, 8, '#A8182A', '#A8182A', 5, 'sre',
  'jar of strawberry jam with a gingham lid', L('Strawberry jam', '', '#E8E0D0', '#A8182A', EN2))
G('ketchup', 'ketchup', 'larder', '', 'sauce', 'sauce', 'bottle', 0.2, 1.6, 12, '#B8201E', '#B8201E', 5, 's',
  'upside-down squeezy bottle of tomato ketchup', L('Tomato ketchup', '', '#C8202F', '#FFFFFF', EN))
G('mixed_dried_fruit', 'mixed dried fruit', 'larder', '', 'fruit', 'pea', 'pouch', 0.2, 1.8, 4, '#6A3A22', '#5A3020', 10, 'rx',
  '500 g bag of mixed raisins, sultanas, currants and peel', L('Mixed dried fruit', 'with peel', '#8E1F2C', '#F2D27A', EN2))
G('glace_cherries', 'glacé cherries', 'larder', '', 'fruit', 'pea', 'tub', 0.1, 1.6, 4, '#C8102A', '#C8102A', 10, 'rx',
  'little tub of shiny red glacé cherries', L('Glacé cherries', '', '#C8102A', '#FFFFFF', EN2))
G('ground_almonds', 'ground almonds', 'larder', '', 'nut', 'powder', 'pouch', 0.17, 2.4, 4, '#E8D4B0', '#D8BC90', 20, 'x',
  '200 g bag of ground almonds', L('Ground almonds', '', '#F2E8C8', '#5A3620', EN))
G('marzipan', 'marzipan', 'larder', '', 'sweet', 'melt', 'wrapper', 0.16, 1.9, 2, '#F2E0A0', '#F2E0A0', 10, 'rx',
  'block of golden marzipan in a printed wrapper', L('Golden marzipan', 'ready to roll', '#F2C230', '#8E1F2C', EN))
G('ready_icing', 'ready-to-roll icing', 'larder', '', 'sweet', 'melt', 'wrapper', 0.16, 1.7, 2, '#FFFFFF', '#FFFFFF', 10, 'x',
  'block of white ready-to-roll icing in a wrapper', L('Ready to roll icing', 'white', '#1E5AA8', '#FFFFFF', EN))
G('suet', 'vegetable suet', 'larder', '', 'dairy', 'melt', 'box', 0.15, 1.6, 4, '#F4EEDC', '#F0E2C0', 10, 'x',
  'box of shredded vegetable suet', L('Vegetable suet', 'shredded', '#2E7D4F', '#FFFFFF', EN2))
G('oats', 'porridge oats', 'larder', '', 'carb', 'grain', 'bag_block', 0.22, 1.1, 6, '#E8D4A0', '#E0C890', 30, 'w',
  '1 kg bag of porridge oats', L('Porridge oats', 'rolled', '#3C6E47', '#F2E8C8', OWN))

# ---------------------------------------------------------------- fresh vegetables
G('parsnip', 'parsnip', 'fresh', '', 'veg', 'chunk', 'loose', 0.25, 0.25, 1, '#F2E6C4', '#E8C07A', 55, 'cx', 'a parsnip, creamy and tapering')
G('sprouts', 'Brussels sprouts', 'fresh', '', 'veg', 'pea', 'net', 0.18, 1.2, 3, '#6EA048', '#5E8A3A', 35, 'ctx', 'a net of Brussels sprouts')
G('red_cabbage', 'red cabbage', 'fresh', '', 'veg', 'leaf', 'loose', 0.18, 0.9, 3, '#7A2A5A', '#6A2A6A', 45, 'crx', 'a red cabbage')
G('cabbage', 'white cabbage', 'fresh', 'russia', 'veg', 'leaf', 'loose', 0.2, 0.8, 3, '#DCE8B0', '#C8D498', 40, 'crt', 'a pale white cabbage')
G('chinese_cabbage', 'Chinese leaf', 'fresh', 'china', 'veg', 'leaf', 'loose', 0.3, 1.3, 3, '#E8F0C0', '#C8DC98', 20, 'crt', 'a long Chinese leaf (napa cabbage)')
G('pak_choi', 'pak choi', 'fresh', 'china', 'veg', 'leaf', 'loose', 0.22, 1.0, 1, '#4E9A3A', '#3E8A30', 15, 'ct', 'a head of pak choi, white stems, green leaves')
G('beansprouts', 'beansprouts', 'fresh', 'china', 'veg', 'strand', 'bag_crimp', 0.2, 0.7, 1, '#F2F0DC', '#E8E2C0', 10, 'r', 'a clear bag of beansprouts', L('Beansprouts', 'wash before use', '#2E7D4F', '#FFFFFF', OWN))
G('shiitake', 'shiitake mushrooms', 'fresh', 'china', 'veg', 'chunk', 'punnet', 0.14, 2.0, 2, '#8A5A3A', '#6E4A2E', 25, 'ct', 'a punnet of fresh shiitake mushrooms')
G('spring_onion', 'spring onions', 'fresh', 'china', 'veg', 'herb', 'bunch', 0.32, 0.6, 4, '#7ABA4A', '#6AA83E', 8, 'crs', 'a bunch of spring onions with a band')
G('garlic', 'garlic', 'fresh', '', 'veg', 'herb', 'loose', 0.07, 0.35, 6, '#F4EEE2', '#E8C890', 8, 'cs', 'a bulb of garlic')
G('ginger', 'ginger', 'fresh', 'china', 'veg', 'herb', 'loose', 0.14, 0.5, 6, '#D8B070', '#C8A060', 8, 'cs', 'a knobbly hand of fresh ginger')
G('chilli', 'red chilli', 'fresh', '', 'veg', 'herb', 'loose', 0.1, 0.25, 3, '#D8201E', '#B81A18', 8, 'cs', 'a fresh red chilli')
G('cucumber', 'cucumber', 'fresh', 'russia', 'veg', 'slice', 'loose', 0.3, 0.6, 2, '#3E7A3A', '#3E7A3A', 10, 'cr', 'a cucumber')
G('lettuce', 'lettuce', 'fresh', '', 'veg', 'leaf', 'loose', 0.2, 0.7, 2, '#8AC85A', '#7AB84A', 8, 'cr', 'a round lettuce')
G('cassava', 'cassava', 'fresh', 'brazil', 'veg', 'chunk', 'loose', 0.32, 1.2, 2, '#F4EEDC', '#F2DCA0', 70, 'cw', 'a cassava root (mandioca), dark bark-like skin')
G('plantain', 'plantain', 'fresh', 'brazil', 'veg', 'slice', 'loose', 0.28, 0.6, 1, '#E8C860', '#D89A3A', 35, 'c', 'a ripe plantain, yellow with black patches')
G('collard_greens', 'collard greens', 'fresh', 'brazil', 'veg', 'leaf', 'bunch', 0.38, 1.0, 2, '#3E7A3A', '#2E6A2E', 10, 'c', 'a bunch of collard greens (couve)')
G('okra', 'okra', 'fresh', 'brazil', 'veg', 'slice', 'punnet', 0.14, 1.4, 2, '#5E9A3A', '#4E8A30', 25, 'c', 'a punnet of okra (quiabo)')
G('beetroot', 'beetroot', 'fresh', 'russia', 'veg', 'chunk', 'bunch', 0.3, 0.9, 3, '#7A1A3A', '#6A1A3A', 60, 'cr', 'a bunch of beetroots with their leaves')
G('dill', 'dill', 'fresh', 'russia', 'herb', 'herb', 'bunch', 0.25, 0.8, 6, '#6AA84A', '#5A983E', 3, 'crs', 'a bunch of fresh dill')
G('parsley', 'parsley', 'fresh', '', 'herb', 'herb', 'bunch', 0.24, 0.8, 6, '#4E9A3A', '#3E8A30', 3, 'crs', 'a bunch of flat-leaf parsley')
G('coriander', 'coriander', 'fresh', '', 'herb', 'herb', 'bunch', 0.24, 0.8, 6, '#5AA840', '#4A9836', 3, 'crs', 'a bunch of coriander')
G('sage', 'fresh sage', 'fresh', '', 'herb', 'herb', 'bunch', 0.16, 0.9, 6, '#8AA07A', '#7A906A', 3, 'csx', 'a bunch of fresh sage')
G('rosemary', 'rosemary', 'fresh', '', 'herb', 'herb', 'bunch', 0.18, 0.9, 6, '#4E6E4A', '#3E5E3E', 3, 'csx', 'a bunch of rosemary sprigs')
G('thyme', 'thyme', 'fresh', '', 'herb', 'herb', 'bunch', 0.15, 0.9, 6, '#6A7A4A', '#5A6A3E', 3, 'csx', 'a bunch of thyme')
G('sweet_potato', 'sweet potato', 'fresh', 'brazil', 'veg', 'chunk', 'loose', 0.2, 0.5, 1, '#E8803A', '#E07A2E', 60, 'c', 'a sweet potato, red-brown skin')
G('swede', 'swede', 'fresh', '', 'veg', 'chunk', 'loose', 0.14, 0.7, 2, '#F2D080', '#E8B860', 60, 'cx', 'a swede, purple top, yellow bottom')
G('leek', 'leek', 'fresh', '', 'veg', 'slice', 'loose', 0.38, 0.6, 1, '#C8DCA0', '#B8CC90', 30, 'c', 'a leek')
G('green_beans', 'green beans', 'fresh', '', 'veg', 'strand', 'tray', 0.16, 1.0, 2, '#5A9A3A', '#4A8A30', 25, 'ct', 'a film-topped tray of fine green beans', L('Fine green beans', 'trimmed', '#3C6E47', '#FFFFFF', OWN))
G('cauliflower', 'cauliflower', 'fresh', '', 'veg', 'chunk', 'loose', 0.18, 1.0, 3, '#F4F0E2', '#F0E2B8', 40, 'ct', 'a cauliflower in its leaves')
G('celery', 'celery', 'fresh', '', 'veg', 'slice', 'loose', 0.35, 0.7, 3, '#A8C878', '#98B868', 30, 'cr', 'a head of celery')
G('mooli', 'mooli', 'fresh', 'china', 'veg', 'chunk', 'loose', 0.34, 0.9, 2, '#F6F4EC', '#F0E8D0', 40, 'cr', 'a long white mooli (daikon) radish')
G('peas_fresh', 'garden peas', 'frozen', '', 'veg', 'pea', 'bag_crimp', 0.26, 1.2, 4, '#6AB848', '#5AA83E', 15, 'tx', 'a bag of frozen garden peas', L('Garden peas', 'frozen', '#3C6E47', '#FFFFFF', OWN))
G('chestnuts', 'chestnuts', 'xmas', '', 'nut', 'chunk', 'vacuum', 0.15, 2.4, 2, '#7A4A2A', '#8A5A3A', 20, 'crx', 'vacuum pack of cooked peeled chestnuts', L('Whole chestnuts', 'cooked and peeled', '#8E5A2A', '#F2D27A', EN))
G('aubergine', 'aubergine', 'fresh', '', 'veg', 'chunk', 'loose', 0.2, 0.8, 1, '#3A1E3A', '#6A4A4A', 40, 'c', 'a glossy aubergine')
G('courgette', 'courgette', 'fresh', '', 'veg', 'slice', 'loose', 0.2, 0.5, 1, '#3E6E2E', '#6A9A4A', 25, 'cr', 'a courgette')

# ---------------------------------------------------------------- fresh fruit
G('clementine', 'clementines', 'fresh', '', 'fruit', 'chunk', 'net', 0.22, 2.0, 6, '#F28A1E', '#F28A1E', 20, 'crx', 'a net of clementines')
G('orange', 'orange', 'fresh', '', 'fruit', 'chunk', 'loose', 0.085, 0.4, 1, '#F29A1E', '#F29A1E', 20, 'cr', 'an orange')
G('lemon', 'lemon', 'fresh', '', 'fruit', 'herb', 'loose', 0.085, 0.3, 4, '#F2DC3A', '#F2DC3A', 5, 'cs', 'a lemon')
G('lime', 'lime', 'fresh', 'brazil', 'fruit', 'herb', 'loose', 0.065, 0.3, 4, '#6AB83A', '#6AB83A', 5, 'cs', 'a lime')
G('lychee', 'lychees', 'fresh', 'china', 'fruit', 'chunk', 'punnet', 0.14, 2.5, 2, '#F4F0E8', '#F4F0E8', 10, 'r', 'a punnet of lychees, knobbly pink-red shells')
G('mango', 'mango', 'fresh', 'brazil', 'fruit', 'chunk', 'loose', 0.13, 1.0, 1, '#F2A830', '#F2A830', 15, 'cr', 'a ripe mango, red blushing to green')
G('papaya', 'papaya', 'fresh', 'brazil', 'fruit', 'chunk', 'loose', 0.2, 1.6, 2, '#F2803A', '#F2803A', 15, 'cr', 'a papaya, yellow-green')
G('passion_fruit', 'passion fruit', 'fresh', 'brazil', 'fruit', 'sauce', 'loose', 0.07, 0.4, 1, '#E8B820', '#E8B820', 5, 'crs', 'a wrinkly purple passion fruit (maracujá)')
G('pineapple', 'pineapple', 'fresh', '', 'fruit', 'chunk', 'loose', 0.32, 1.4, 4, '#F2D04A', '#E8B83A', 20, 'cr', 'a pineapple with its crown')
G('grapes', 'grapes', 'fresh', '', 'fruit', 'pea', 'punnet', 0.18, 2.0, 3, '#A8C858', '#A8C858', 10, 'r', 'a bunch of green grapes in a punnet')
G('pear', 'pear', 'fresh', '', 'fruit', 'chunk', 'loose', 0.11, 0.4, 1, '#C8C858', '#D8B870', 25, 'cr', 'a pear')
G('cranberries', 'cranberries', 'fresh', '', 'fruit', 'pea', 'punnet', 0.13, 1.8, 3, '#B8102A', '#8E0A20', 20, 'x', 'a punnet of fresh cranberries')
G('persimmon', 'persimmon', 'fresh', 'china', 'fruit', 'chunk', 'loose', 0.08, 0.7, 1, '#F2801E', '#F2801E', 15, 'cr', 'a persimmon (kaki) with its four-leaf cap')
G('blueberries', 'blueberries', 'fresh', '', 'fruit', 'pea', 'punnet', 0.12, 2.0, 3, '#3A4A8A', '#3A3A7A', 15, 'r', 'a punnet of blueberries')

# ---------------------------------------------------------------- meat and fish
G('turkey', 'whole turkey', 'meat', '', 'meat', 'whole', 'whole', 0.42, 28.0, 10, '#F2C8B0', '#C8803A', 480, 'ox', 'a whole oven-ready turkey, trussed, in a printed bag with a handle')
G('turkey_crown', 'turkey crown', 'meat', '', 'meat', 'whole', 'whole', 0.26, 16.0, 6, '#F2C8B0', '#C8883A', 300, 'ox', 'a boned turkey crown in netting on a tray')
G('gammon', 'gammon joint', 'meat', '', 'meat', 'whole', 'whole', 0.2, 9.0, 6, '#E8908A', '#C8704A', 300, 'ox', 'a gammon joint in string netting')
G('whole_chicken', 'whole chicken', 'meat', '', 'meat', 'whole', 'whole', 0.26, 5.5, 4, '#F2C8B0', '#D0903E', 240, 'o', 'a whole chicken on a tray under film')
G('beef_joint', 'beef roasting joint', 'meat', '', 'meat', 'whole', 'whole', 0.2, 12.0, 6, '#B83A3A', '#7A4030', 270, 'o', 'a topside beef roasting joint tied with string')
G('lamb_leg', 'leg of lamb', 'meat', '', 'meat', 'whole', 'whole', 0.34, 14.0, 6, '#C8605A', '#8A5040', 300, 'o', 'a leg of lamb on a tray')
G('duck', 'whole duck', 'meat', 'china', 'meat', 'whole', 'whole', 0.3, 9.5, 4, '#E8B0A0', '#A85A2A', 270, 'o', 'a whole duck on a tray')
G('pigs_in_blankets', 'pigs in blankets', 'meat', '', 'meat', 'chunk', 'tray', 0.2, 3.5, 2, '#E8A090', '#A8502E', 60, 'x', 'a tray of chipolatas wrapped in bacon, under film', L('Pigs in blankets', '12 pork chipolatas', '#2E5A2E', '#F2D27A', EN))
G('chipolatas', 'chipolatas', 'meat', '', 'meat', 'chunk', 'tray', 0.2, 2.4, 2, '#E8A69A', '#A8653F', 50, '', 'a tray of pork chipolatas', L('Pork chipolatas', '', '#C8202F', '#FFFFFF', EN))
G('beef_mince', 'beef mince', 'meat', '', 'meat', 'grain', 'tray', 0.2, 3.2, 2, '#B83A3A', '#6E4030', 50, '', 'a tray of beef mince under film', L('Beef mince', '5% fat', '#8E1F2C', '#FFFFFF', OWN))
G('pork_mince', 'pork mince', 'meat', 'china', 'meat', 'grain', 'tray', 0.2, 2.8, 2, '#E8A0A0', '#C8A07A', 45, 't', 'a tray of pork mince under film', L('Pork mince', '', '#E86A8A', '#FFFFFF', OWN))
G('pork_belly', 'pork belly', 'meat', 'china', 'meat', 'slice', 'tray', 0.22, 4.0, 2, '#F0B8A8', '#B8703A', 90, 'co', 'a slab of pork belly with its skin on, on a tray')
G('beef_strips', 'beef strips', 'meat', 'china', 'meat', 'slice', 'tray', 0.2, 3.8, 2, '#B83A3A', '#7A4A36', 30, '', 'a tray of thin beef strips for stir-fry', L('Beef stir-fry strips', '', '#8E1F2C', '#FFFFFF', OWN))
G('prawns', 'king prawns', 'meat', 'china', 'fish', 'chunk', 'tray', 0.16, 3.8, 2, '#B8B0B0', '#F2905A', 20, 't', 'a tray of raw king prawns', L('Raw king prawns', '', '#1E5AA8', '#FFFFFF', EN))
G('cod', 'cod fillet', 'meat', '', 'fish', 'slice', 'tray', 0.2, 4.2, 1, '#F2EEE8', '#FBF8F2', 35, 'ct', 'two thick white cod fillets on a tray')
G('smoked_salmon', 'smoked salmon', 'meat', '', 'fish', 'slice', 'tray', 0.22, 4.0, 2, '#F2803A', '#F2803A', 10, 'rx', 'slices of smoked salmon on a gold card under film', L('Scottish smoked salmon', '', '#1C2A4A', '#E2B84C', EN))
G('chicken_thighs', 'chicken thighs', 'meat', '', 'meat', 'chunk', 'tray', 0.2, 3.0, 2, '#F2C0B0', '#C8904A', 70, 'ct', 'a tray of chicken thighs', L('Chicken thighs', '', '#F2C230', '#8E1F2C', OWN))

# ---------------------------------------------------------------- dairy and eggs
G('double_cream', 'double cream', 'dairy', '', 'dairy', 'liquid', 'tub', 0.1, 1.2, 3, '#FBF6E4', '#F6EED4', 15, 'x', 'a 300 ml pot of double cream', L('Double cream', 'Fresh double cream, 300 ml', '#F7F0DA', '#2A4C8A', EN))
G('yoghurt', 'natural yoghurt', 'dairy', '', 'dairy', 'sauce', 'tub', 0.12, 1.1, 4, '#FBFAF4', '#FBFAF4', 5, 'r', 'a 500 g tub of natural yoghurt', L('Natural yoghurt', 'Thick and creamy, 500 g', '#FFFFFF', '#2E6E4A', EN2))
G('brandy_butter', 'brandy butter', 'dairy', '', 'dairy', 'melt', 'tub', 0.1, 2.4, 4, '#F2E0A0', '#F2E0A0', 5, 'rx', 'a round tub of brandy butter with a holly print', L('Brandy butter', 'For Christmas pudding', '#7A1E28', '#F6E3A6', EN))
G('custard', 'custard', 'dairy', '', 'dairy', 'liquid', 'carton', 0.16, 1.3, 4, '#F2D04A', '#F2C83A', 15, 'x', 'a 500 g carton of fresh custard', L('Fresh custard', 'Made with real vanilla', '#F2C83A', '#5A2E10', OWN))
G('mozzarella', 'mozzarella', 'dairy', '', 'dairy', 'melt', 'packet', 0.14, 1.0, 2, '#FBFAF4', '#F2E8C8', 15, 'cr', 'a ball of mozzarella in a liquid-filled pillow bag', L('Mozzarella', 'Fresh, in brine', '#1F7A3E', '#FFFFFF', EN2))
G('parmesan', 'parmesan', 'dairy', '', 'dairy', 'herb', 'wrapper', 0.12, 2.8, 8, '#F2E0A0', '#E8C880', 5, 'crs', 'a wedge of parmesan in film', L('Parmesan', 'Aged 24 months', '#F4E2A8', '#6A3A12', EN))

# ---------------------------------------------------------------- bakery
G('bread_rolls', 'bread rolls', 'bakery', '', 'carb', 'chunk', 'bakery', 0.24, 1.0, 6, '#E8B070', '#C88A4A', 15, 'cr', 'a paper bag of six soft white rolls')
G('baguette', 'baguette', 'bakery', '', 'carb', 'slice', 'bakery', 0.62, 0.9, 4, '#D8A05A', '#B87A3A', 15, 'cr', 'a baguette in a paper sleeve')
G('croissants', 'croissants', 'bakery', '', 'carb', 'chunk', 'bakery', 0.2, 1.6, 4, '#D8A04A', '#C08030', 10, 're', 'a clear-windowed bag of four croissants')
G('rye_bread', 'rye bread', 'bakery', 'russia', 'carb', 'slice', 'bakery', 0.22, 1.8, 6, '#4A2A1A', '#3A2014', 15, 'cr', 'a dark Borodinsky rye loaf with coriander seeds on top, in a printed bag')
G('pao_frances', 'pão francês', 'bakery', 'brazil', 'carb', 'chunk', 'bakery', 0.16, 1.2, 4, '#E0A85A', '#C88A3A', 15, 'cr', 'four crusty Brazilian French rolls in a paper bag')
G('mince_pies', 'mince pies', 'xmas', '', 'sweet', 'chunk', 'box', 0.21, 1.8, 6, '#D8A060', '#C8904A', 30, 'rex', 'a box of six mince pies in foil cases, window on top', L('Mince pies', 'all-butter pastry', '#8E1F2C', '#F2D27A', EN))
G('christmas_cake', 'Christmas cake', 'xmas', '', 'sweet', 'chunk', 'bakery', 0.2, 8.0, 8, '#6A3A22', '#6A3A22', 30, 'crex', 'a round iced Christmas cake with a red ribbon and a holly sprig, on a gold board')
G('panettone', 'panettone', 'xmas', 'brazil', 'sweet', 'chunk', 'bakery', 0.2, 4.5, 8, '#E8C070', '#E8C070', 20, 'crex', 'a tall panettone (panetone) in its paper case and a ribboned box')
G('christmas_pudding', 'Christmas pudding', 'xmas', '', 'sweet', 'chunk', 'pudding', 0.14, 4.0, 4, '#3A1E14', '#3A1E14', 240, 'tx', 'a Christmas pudding in a plastic basin with a lid and a printed sleeve', L('Christmas pudding', 'rich fruit, steam to heat', '#8E1F2C', '#E2B84C', EN))

# ---------------------------------------------------------------- frozen
G('oven_chips', 'oven chips', 'frozen', '', 'veg', 'chunk', 'bag_crimp', 0.32, 1.6, 4, '#F2D890', '#E8B050', 70, '', 'a 1 kg bag of frozen oven chips', L('Oven chips', 'straight cut', '#1E5AA8', '#F2C230', OWN))
G('roast_potatoes_frozen', 'frozen roast potatoes', 'frozen', '', 'veg', 'chunk', 'bag_crimp', 0.32, 2.0, 4, '#F2D890', '#D8A040', 90, 'x', 'a bag of frozen roast potatoes', L('Roast potatoes', 'fluffy, frozen', '#C8202F', '#FFFFFF', EN))
G('yorkshire_puddings', 'Yorkshire puddings', 'frozen', '', 'carb', 'chunk', 'box', 0.22, 1.2, 4, '#E8C070', '#D8A050', 30, 'x', 'a box of twelve frozen Yorkshire puddings', L('Yorkshire puddings', '12 ready to bake', '#1E5AA8', '#FFFFFF', EN))
G('ice_cream', 'vanilla ice cream', 'frozen', '', 'dairy', 'melt', 'tub', 0.15, 2.6, 6, '#FBF2D8', '#FBF2D8', 5, 're', 'a 1 l tub of vanilla ice cream', L('Vanilla ice cream', 'Made with Cornish cream, 1 litre', '#F7EBC8', '#3A5AA0', EN))
G('dumplings_frozen', 'pork dumplings', 'frozen', 'china', 'carb', 'dumpling', 'bag_crimp', 0.26, 3.2, 3, '#F2EEDC', '#F2E8C8', 45, 't', 'a bag of frozen pork and cabbage jiaozi', L('猪肉白菜水饺', 'Pork & cabbage dumplings', '#C8202F', '#FFFFFF', ZH2))
G('bao_buns', 'bao buns', 'frozen', 'china', 'carb', 'dumpling', 'bag_crimp', 0.26, 3.0, 3, '#FBF8F0', '#FBF8F0', 45, 't', 'a bag of frozen char siu bao', L('叉烧包', 'Char siu bao', '#F2C230', '#8E1F2C', ZH))
G('spring_rolls', 'spring rolls', 'frozen', 'china', 'carb', 'chunk', 'box', 0.22, 2.2, 3, '#E8C080', '#D89A4A', 40, '', 'a box of frozen vegetable spring rolls', L('春卷', 'Vegetable spring rolls', '#D52B1E', '#F2C230', ZH3))
G('pelmeni', 'pelmeni', 'frozen', 'russia', 'carb', 'dumpling', 'bag_crimp', 0.26, 3.0, 3, '#F2EEDC', '#F2E8C8', 45, 'w', 'a bag of frozen pelmeni', L('Пельмени Сибирские', 'Siberian pelmeni', '#1E5AA8', '#FFFFFF', RU3))
G('pao_de_queijo', 'pão de queijo', 'frozen', 'brazil', 'carb', 'chunk', 'bag_crimp', 0.26, 3.4, 3, '#F2E0A0', '#E8C070', 50, '', 'a bag of frozen pão de queijo balls', L('Pão de queijo', 'Cheese bread, frozen', '#F2C230', '#2E7D4F', BR3))
G('acai', 'açaí', 'frozen', 'brazil', 'fruit', 'melt', 'tub', 0.14, 3.6, 3, '#4A1A4A', '#4A1A4A', 5, 're', 'a tub of frozen açaí', L('Açaí na tigela', 'with guaraná', '#4A1A4A', '#F2C230', BR))
G('fish_fingers', 'fish fingers', 'frozen', '', 'fish', 'chunk', 'box', 0.22, 2.2, 3, '#E8C080', '#D89A4A', 40, '', 'a box of ten fish fingers', L('Fish fingers', '10 cod fillet', '#1E5AA8', '#F2C230', EN2))
G('frozen_pizza', 'frozen pizza', 'frozen', '', 'carb', 'chunk', 'box', 0.3, 2.5, 2, '#E8B050', '#D8903A', 90, '', 'a flat box with a stone-baked margherita pizza', L('Margherita', 'stone baked pizza', '#2E7D4F', '#FFFFFF', EN2))

# ---------------------------------------------------------------- drinks
G('orange_juice', 'orange juice', 'drinks', '', 'drink', 'liquid', 'carton', 0.24, 1.6, 4, '#F2A830', '#F2A830', 0, 'd', 'a 1 l carton of orange juice', L('Orange juice', 'smooth, not from concentrate', '#F29A1E', '#FFFFFF', EN))
G('apple_juice', 'apple juice', 'drinks', '', 'drink', 'liquid', 'carton', 0.24, 1.4, 4, '#E8C04A', '#E8C04A', 0, 'd', 'a 1 l carton of apple juice', L('Apple juice', 'pressed', '#3C6E47', '#F2E8C8', EN))
G('cranberry_juice', 'cranberry juice', 'drinks', '', 'drink', 'liquid', 'bottle_pet', 0.28, 1.9, 4, '#A8182A', '#A8182A', 0, 'dx', 'a 1 l bottle of cranberry juice drink', L('Cranberry juice', '', '#8E1F2C', '#FFFFFF', EN2))
G('sparkling_water', 'sparkling water', 'drinks', '', 'drink', 'liquid', 'bottle_pet', 0.3, 0.6, 4, '#E8F2F4', '#E8F2F4', 0, 'd', 'a 1.5 l bottle of sparkling spring water', L('Sparkling water', 'spring water', '#1E5AA8', '#FFFFFF', OWN))
G('lemonade', 'lemonade', 'drinks', '', 'drink', 'liquid', 'bottle_pet', 0.3, 0.9, 4, '#F2F0D8', '#F2F0D8', 0, 'd', 'a 2 l bottle of cloudy lemonade', L('Cloudy lemonade', '', '#F2DC3A', '#1E5AA8', EN2))
G('cola', 'cola', 'drinks', '', 'drink', 'liquid', 'can', 0.12, 0.8, 1, '#3A1E14', '#3A1E14', 0, 'd', 'a 330 ml can of cola, red', L('Cola', 'classic', '#C8202F', '#FFFFFF', EN))
G('tea_bags', 'tea bags', 'drinks', '', 'drink', 'liquid', 'box', 0.15, 2.8, 40, '#8A4A2A', '#7A3E16', 20, 'b', 'a box of 80 English breakfast tea bags', L('English breakfast', '80 tea bags', '#8E1F2C', '#F2D27A', EN))
G('instant_coffee', 'instant coffee', 'drinks', '', 'drink', 'liquid', 'jar', 0.14, 3.6, 30, '#3A2418', '#3A2010', 4, 'b', 'a glass jar of instant coffee granules', L('Instant coffee', 'rich roast', '#3A2418', '#E2B84C', EN))
G('hot_chocolate', 'hot chocolate', 'drinks', '', 'drink', 'powder', 'tub', 0.15, 2.4, 12, '#6B4226', '#5A3018', 6, 'bx', 'a tub of hot chocolate powder', L('Hot chocolate', 'just add milk', '#5A3620', '#F2D27A', EN))

# ---------------------------------------------------------------- snacks and sweets
G('crisps', 'crisps', 'snacks', '', 'snack', 'chunk', 'bag_crimp', 0.24, 1.2, 4, '#F2D070', '#F2D070', 0, 'e', 'a sharing bag of ready salted crisps', L('Ready salted', 'crisps', '#C8202F', '#FFFFFF', EN2))
G('prawn_crackers', 'prawn crackers', 'snacks', 'china', 'snack', 'chunk', 'bag_crimp', 0.24, 1.0, 4, '#F8F2E4', '#F8F2E4', 0, 'e', 'a bag of prawn crackers', L('虾片', 'Prawn crackers', '#E86A8A', '#FFFFFF', ZH2))
G('digestives', 'digestive biscuits', 'snacks', '', 'snack', 'chunk', 'wrapper', 0.2, 1.0, 6, '#C8904A', '#C8904A', 0, 'e', 'a paper-wrapped roll of digestive biscuits', L('Digestives', 'wheatmeal biscuits', '#1E5AA8', '#F2C230', EN2))
G('milk_candy', 'milk sweets', 'snacks', 'china', 'snack', 'chunk', 'bag_crimp', 0.18, 1.8, 6, '#FBF8F0', '#FBF8F0', 0, 'e', 'a bag of creamy milk sweets in twist wrappers', L('奶糖', 'Creamy milk sweets', '#1E5AA8', '#FFFFFF', ZH3))
G('popcorn', 'popcorn', 'snacks', '', 'snack', 'chunk', 'bag_crimp', 0.24, 1.0, 4, '#F8EED0', '#F8EED0', 0, 'e', 'a bag of sweet and salty popcorn', L('Sweet & salty popcorn', '', '#F2C230', '#8E1F2C', EN))
G('chocolate_coins', 'chocolate coins', 'xmas', '', 'sweet', 'chunk', 'net', 0.14, 1.2, 4, '#E2B84C', '#6B4226', 0, 'ex', 'a gold net of foil-wrapped chocolate coins')
G('dinner_mints', 'after-dinner mints', 'xmas', '', 'sweet', 'chunk', 'box', 0.2, 2.2, 6, '#2A3A2A', '#2A3A2A', 0, 'ex', 'a flat dark-green box of thin dark-chocolate mints', L('Dinner mints', 'thin dark chocolate', '#1C3A2A', '#E2B84C', EN))

# ---------------------------------------------------------------- Christmas end-cap
G('crackers', 'Christmas crackers', 'xmas', '', 'snack', 'chunk', 'box', 0.36, 6.0, 6, '#C8202F', '#C8202F', 0, 'x', 'a window box of six red and gold Christmas crackers', L('Christmas crackers', '6 crackers, hats and jokes', '#8E1F2C', '#E2B84C', EN))
G('stuffing_mix', 'sage & onion stuffing', 'xmas', '', 'carb', 'grain', 'box', 0.16, 0.9, 3, '#C8A060', '#A8803A', 60, 'x', 'a box of sage and onion stuffing mix', L('Sage & onion stuffing', 'just add water', '#2E5A2E', '#F2D27A', EN2))
G('cranberry_sauce', 'cranberry sauce', 'xmas', '', 'sauce', 'sauce', 'jar', 0.11, 1.5, 6, '#8E0A20', '#8E0A20', 5, 'sx', 'a jar of cranberry sauce', L('Cranberry sauce', 'with whole berries', '#8E1F2C', '#FFFFFF', EN))
G('goose_fat', 'goose fat', 'xmas', '', 'oil', 'melt', 'jar', 0.11, 2.4, 6, '#F8F0D0', '#F2E0A0', 5, 'sx', 'a jar of goose fat with a gold lid', L('Goose fat', 'for roast potatoes', '#2E5A2E', '#E2B84C', EN))
G('bread_sauce', 'bread sauce mix', 'xmas', '', 'sauce', 'powder', 'packet', 0.14, 0.8, 2, '#F2EEDC', '#F2EEDC', 20, 'x', 'a sachet of bread sauce mix', L('Bread sauce mix', 'just add milk', '#E2B84C', '#8E1F2C', EN2))

ORIGINS = {'china': 'zh', 'brazil': 'pt', 'russia': 'ru', '': 'en'}


def by_id():
    return {g['id']: g for g in GOODS}


if __name__ == '__main__':
    import collections
    ids = [g['id'] for g in GOODS]
    dup = [i for i, n in collections.Counter(ids).items() if n > 1]
    print(len(GOODS), 'goods;', len([g for g in GOODS if g['pack'] != 'existing']), 'new; duplicates:', dup)
    print(collections.Counter(g['pack'] for g in GOODS))
    print(collections.Counter(g['aisle'] for g in GOODS))
