using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Together.Cooking
{
    /// <summary>
    /// What a pan, pot, dish, bowl or plate of food is called. There are no recipes to follow: what went in, and how
    /// each piece was cooked (boiled, fried, roasted, steamed, soaked, in that order), decides the name. The table
    /// below is read top to bottom for the way the pan was last cooked, and the first line whose needs are all met
    /// names it; anything not in the table is named after what is in it. A plate with several helpings on it is named
    /// as a whole (turkey, roast potatoes, two vegetables and gravy is a Christmas dinner).
    ///
    /// A line: way | name | needs. Ways: fry boil bake steam soak raw. Needs, all of them: an id ("egg"), any of
    /// several ("bacon|sausage"), a group ("@rice"), a kind ("#veg"), how many ("2#veg"), how it was cooked before
    /// ("@rice^B": boiled; B boiled F fried R roasted S steamed K soaked), or not ("!#meat"). Names can say what is in
    /// it: {meat } (the first meat or fish, and a space; nothing if none), {veg }, {fruit }, {fish}, {noodle},
    /// {rice}, {joint}, { with veg} (" with carrots and parsnips"), {x } (whatever else went in).
    /// </summary>
    public static class Dishes
    {
        static readonly Dictionary<string, string[]> Groups = new Dictionary<string, string[]>
        {
            ["rice"] = new[] { "rice", "jasmine_rice", "basmati_rice", "short_rice", "sticky_rice" },
            ["eggnoodle"] = new[] { "egg_noodles", "fresh_egg_noodles", "instant_noodles", "shanghai_noodles", "ramen" },
            ["soy"] = new[] { "light_soy", "dark_soy" },
            ["poultry"] = new[] { "chicken", "chicken_thighs", "whole_chicken", "turkey", "turkey_crown", "duck" },
            ["beef"] = new[] { "steak", "beef_strips", "beef_mince", "beef_joint", "carne_seca" },
            ["pork"] = new[] { "pork_mince", "pork_belly", "bacon", "sausage", "chipolatas", "gammon", "calabresa", "kolbasa", "pigs_in_blankets" },
            ["mince"] = new[] { "beef_mince", "pork_mince" },
            ["whitefish"] = new[] { "cod", "fish" },
            ["cabbage"] = new[] { "cabbage", "chinese_cabbage", "red_cabbage", "pak_choi", "sauerkraut" },
            ["stock"] = new[] { "chicken_stock", "veg_stock" },
            ["thick"] = new[] { "flour", "cornflour", "self_raising_flour" },
            ["flour"] = new[] { "flour", "self_raising_flour" },
            ["oil"] = new[] { "vegetable_oil", "olive_oil", "sunflower_oil", "goose_fat", "dende_oil", "butter" },
            ["sweet"] = new[] { "sugar", "brown_sugar", "honey", "golden_syrup", "condensed_milk", "icing_sugar", "maple_syrup" },
            ["bread"] = new[] { "bread", "rye_bread", "bread_rolls", "baguette", "pao_frances", "bagels", "hot_dog_buns" },
            ["cheese"] = new[] { "cheese", "mozzarella", "parmesan", "queijo_coalho", "requeijao", "american_cheese" },
            ["chilli"] = new[] { "chilli", "dried_chillies", "chilli_oil", "chilli_bean_paste", "sichuan_pepper" },
            ["joint"] = new[] { "turkey", "turkey_crown", "whole_chicken", "beef_joint", "lamb_leg", "duck", "gammon" },
            ["tea"] = new[] { "tea_bags", "black_tea" },
            ["coffee"] = new[] { "coffee", "instant_coffee" },
            ["vinegar"] = new[] { "rice_vinegar", "malt_vinegar", "black_vinegar" },
            ["cream"] = new[] { "double_cream", "smetana", "yoghurt" },
            ["jam"] = new[] { "strawberry_jam", "varenye", "doce_de_leite", "honey", "golden_syrup", "grape_jelly", "maple_syrup" },
            ["xveg"] = new[] { "sprouts", "carrot", "parsnip", "red_cabbage", "peas_fresh", "green_beans", "swede", "cabbage", "broccoli", "cauliflower", "leek" },
            ["wildmush"] = new[] { "chanterelles", "penny_bun", "morels" },
            ["potato"] = new[] { "potato", "roast_potatoes_frozen" },
            ["pasta"] = new[] { "pasta", "spaghetti_wholewheat" },
        };

        // ------------------------------------------------------------------ the table
        static readonly string[] Table =
        {
            // ---- fried (pan or wok)
            // (from the wild: what grows out in the land)
            "fry | wild mushroom omelette | egg @wildmush",
            "fry | wild mushrooms on toast | @wildmush @bread",
            "fry | buttery wild mushrooms with garlic | @wildmush garlic butter",
            "fry | {meat }with wild mushrooms | #meat @wildmush",
            "fry | wild mushrooms in butter | @wildmush butter",
            "fry | fried wild mushrooms | @wildmush",
            "fry | {fish} with samphire | #fish samphire",
            "fry | buttered samphire | samphire butter",
            "fry | {fruit }pancakes with honeycomb | pancake_mix|flour|self_raising_flour #fruit honeycomb",
            "fry | ember noodles | ember_pepper #noodle",
            // (American; lines that need several things come first)
            "fry | corn dogs | hot_dogs cornbread_mix",
            "fry | chili dog | hot_dogs hot_dog_buns @mince|black_beans @chilli|paprika",
            "fry | hot dog | hot_dogs hot_dog_buns",
            "fry | s'mores | graham_crackers marshmallows chocolate",
            "fry | pancakes with maple syrup | pancake_mix maple_syrup",
            "fry | pancakes with maple syrup | @flour egg milk maple_syrup",
            "fry | blueberry pancakes | pancake_mix|flour|self_raising_flour blueberries",
            "fry | {fruit }pancakes | pancake_mix",
            "fry | special fried rice | @rice^B egg prawns @poultry|@pork",
            "fry | egg fried rice | @rice^B egg !#meat !#fish",
            "fry | {meat }fried rice | @rice^B #meat|#fish",
            "fry | vegetable fried rice | @rice^B #veg",
            "fry | fried rice | @rice^B",
            "fry | scorched raw rice | @rice",
            "fry | Singapore noodles | rice_vermicelli curry_powder",
            "fry | ants climbing a tree | glass_noodles @mince",
            "fry | fried glass noodles | glass_noodles",
            "fry | fried rice vermicelli | rice_vermicelli",
            "fry | beef ho fun | ho_fun @beef",
            "fry | {meat }ho fun | ho_fun",
            "fry | {meat }yaki udon | udon",
            "fry | Shanghai fried noodles | shanghai_noodles",
            "fry | dan dan noodles | @eggnoodle @mince @chilli",
            "fry | {meat }lo mein | @eggnoodle oyster_sauce|hoisin",
            "fry | {meat }chow mein | @eggnoodle",
            "fry | {meat }yakisoba | soba",
            "fry | kung pao chicken | @poultry dried_chillies|sichuan_pepper",
            "fry | mapo tofu | tofu chilli_bean_paste",
            "fry | {meat }tofu stir-fry | tofu",
            "fry | sweet and sour {meat} | #meat|#fish ketchup|plum_sauce @vinegar|pineapple",
            "fry | {meat }in black bean sauce | black_bean_sauce #meat|#fish",
            "fry | hoisin {meat} | hoisin #meat",
            "fry | {meat }in oyster sauce | oyster_sauce #meat|#fish",
            "fry | {veg }in oyster sauce | oyster_sauce #veg",
            "fry | tomato and egg stir-fry | tomato egg !#meat",
            "fry | potstickers | dumplings_frozen",
            "fry | fried pelmeni | pelmeni",
            "fry | spring rolls | spring_rolls",
            "fry | beef stroganoff | @beef smetana|double_cream",
            "fry | kotlety | @mince egg|bread|onion",
            "fry | syrniki | tvorog egg",
            "fry | draniki | potato egg|@flour !#meat",
            "fry | oladyi | @flour kefir",
            "fry | {fruit }pancakes | @flour egg milk",
            "fry | bubble and squeak | potato^B sprouts|cabbage",
            "fry | sprouts with bacon and chestnuts | sprouts bacon chestnuts",
            "fry | sprouts with bacon | sprouts bacon",
            "fry | buttery sprouts with chestnuts | sprouts chestnuts",
            "fry | fried potatoes with onions | potato onion !#meat",
            "fry | farofa | cassava_flour",
            "fry | {x }tapioca | tapioca_flakes",
            "fry | fried plantain | plantain",
            "fry | couve à mineira | collard_greens garlic",
            "fry | calabresa acebolada | calabresa onion",
            "fry | grilled queijo coalho with honey | queijo_coalho honey",
            "fry | grilled queijo coalho | queijo_coalho",
            "fry | pão na chapa | pao_frances butter",
            "fry | brigadeiro | condensed_milk cocoa|chocolate|hot_chocolate",
            "fry | beijinho | condensed_milk desiccated_coconut",
            "fry | shrimp moqueca | prawns coconut_milk",
            "fry | fish moqueca | @whitefish coconut_milk",
            "fry | french toast | @bread egg milk|@sweet",
            "fry | full breakfast | egg bacon|sausage|chipolatas tomato|mushroom|baked_beans",
            "fry | bacon and eggs | egg bacon",
            "fry | sausage and eggs | egg sausage|chipolatas",
            "fry | {veg }and cheese omelette | egg @cheese #veg",
            "fry | cheese omelette | egg @cheese",
            "fry | {veg }omelette | egg #veg",
            "fry | eggy bread | egg @bread",
            "fry | grilled cheese | @bread @cheese",
            "fry | fried pasta | @pasta",
            "fry | steak and onions | steak onion",
            "fry | steak and fries | steak potato|oven_chips",
            "fry | steak with {veg} | steak #veg",
            "fry | steak | steak",
            "fry | fish and chips | #fish potato|oven_chips",
            "fry | pan-fried {fish} | #fish",
            "fry | {meat }hash | #meat potato",
            "fry | {meat }stir-fry | #meat #veg",
            "fry | crispy bacon | bacon !#veg",
            "fry | hot dogs | hot_dogs",
            "fry | tater tots | tater_tots",
            "fry | toasted marshmallows | marshmallows",
            "fry | toasted bagel | bagels",
            "fry | toasted bun | hot_dog_buns",
            "fry | sausages | sausage|chipolatas",
            "fry | fries | potato|oven_chips !#meat",
            "fry | vegetable stir-fry | 3#veg",
            "fry | caramelised {fruit} | #fruit @sweet|butter",
            "fry | fried bread | @bread butter|@oil",
            "fry | toast | @bread",
            "fry | caramel | @sweet butter",
            "fry | melted cheese | @cheese",

            // ---- boiled (pot of water)
            "boil | hot dog | hot_dogs hot_dog_buns",
            "boil | mac and cheese | mac_and_cheese",
            "boil | shrimp and grits | grits prawns",
            "boil | cheese grits | grits @cheese",
            "boil | grits | grits",
            "boil | rice pudding | @rice milk @sweet",
            "boil | plov | @rice lamb_leg|@beef carrot",
            "boil | {meat }congee | @rice ginger|spring_onion",
            "boil | {meat }and rice | @rice #meat|#fish",
            "boil | vegetable rice | @rice 2#veg",
            "boil | {veg }rice | @rice #veg",
            "boil | {rice} | @rice",
            "boil | wonton soup | wonton_wrappers @mince|prawns",
            "boil | pork and cabbage jiaozi | dumpling_wrappers @mince @cabbage",
            "boil | {meat }jiaozi | dumpling_wrappers",
            "boil | boiled dumplings | dumplings_frozen",
            "boil | pelmeni | pelmeni",
            "boil | tangyuan with red bean | glutinous_rice_flour red_bean_paste",
            "boil | tangyuan | glutinous_rice_flour",
            "boil | {meat }ramen | ramen @stock|@soy|egg|miso",
            "boil | chicken lapsha | @eggnoodle @poultry",
            "boil | lapsha | @eggnoodle dill|carrot",
            "boil | {meat }noodle soup | #noodle @stock|@soy",
            "boil | kelp broth with noodles | kelp #noodle",
            "boil | {noodle} | #noodle",
            "boil | carbonara | @pasta bacon egg",
            "boil | bolognese | @pasta tomato|chopped_tomatoes|tomato_puree @beef|sausage",
            "boil | mac and cheese | @pasta @cheese milk",
            "boil | tomato pasta | @pasta tomato|chopped_tomatoes|tomato_puree",
            "boil | cheesy pasta | @pasta @cheese",
            "boil | {meat }pasta | @pasta #meat|#fish",
            "boil | {veg }pasta | @pasta #veg",
            "boil | buttered pasta | @pasta butter",
            "boil | plain pasta | @pasta",
            "boil | borscht | beetroot @cabbage|potato|carrot",
            "boil | boiled beets | beetroot",
            "boil | shchi | cabbage|sauerkraut potato|carrot",
            "boil | ukha | @whitefish potato|onion|dill",
            "boil | solyanka | kolbasa pickled_cucumbers",
            "boil | feijoada | black_beans @pork|carne_seca",
            "boil | feijão | black_beans|carioca_beans",
            "boil | chili con carne | beef_mince @chilli|paprika|curry_powder chopped_tomatoes|tomato|black_beans|chickpeas",
            "boil | {meat }curry | curry_powder #meat|#fish",
            "boil | chickpea curry | curry_powder chickpeas",
            "boil | vegetable curry | curry_powder",
            "boil | buckwheat with mushrooms | buckwheat mushroom|shiitake",
            "boil | buckwheat milk porridge | buckwheat milk",
            "boil | buckwheat kasha | buckwheat",
            "boil | mannaya kasha | semolina",
            "boil | oatmeal | oats",
            "boil | custard | milk egg @sweet",
            "boil | gravy | gravy_granules",
            "boil | gravy | @stock @thick",
            "boil | bread sauce | bread_sauce",
            "boil | cockle chowder | cockles potato milk|double_cream",
            "boil | cockles and samphire | cockles samphire",
            "boil | steamed cockles | cockles",
            "boil | wild mushroom soup | @wildmush @stock|milk|double_cream",
            "boil | watercress soup | watercress potato|@stock|milk|double_cream",
            "boil | kelp broth | kelp",
            "boil | ember stew | ember_pepper #meat #veg",
            "boil | juniper stew | juniper_berries #meat",
            "boil | cloudberry jam | cloudberries @sweet !water",
            "boil | bread sauce | @bread milk onion|cloves",
            "boil | cranberry sauce | cranberries @sweet",
            "boil | Christmas pudding | christmas_pudding",
            "boil | brigadeiro | condensed_milk cocoa|chocolate",
            "boil | doce de leite | condensed_milk",
            "boil | hot chocolate | milk chocolate|cocoa|hot_chocolate",
            "boil | hot chocolate | hot_chocolate",
            "boil | jasmine tea | jasmine_tea",
            "boil | a pot of tea | @tea",
            "boil | mate | mate_tea",
            "boil | coffee | @coffee",
            "boil | {fruit }jam | #fruit @sweet !water",
            "boil | {fruit }compote | #fruit",
            "boil | boiled cassava | cassava",
            "boil | mashed potato | potato butter|milk|smetana !#meat",
            "boil | leek and potato soup | leek potato",
            "boil | potato soup | potato onion",
            "boil | boiled potatoes | potato !#meat",
            "boil | Brussels sprouts | sprouts !#meat",
            "boil | carrots and peas | carrot peas_fresh !#meat",
            "boil | tomato soup | tomato|chopped_tomatoes !#meat",
            "boil | mushroom soup | mushroom|shiitake !#meat",
            "boil | chicken soup | @poultry #veg",
            "boil | beef stew | @beef carrot|potato|onion",
            "boil | {meat }stew | #meat|#fish #veg",
            "boil | boiled hot dogs | hot_dogs",
            "boil | boiled sausages | sausage|chipolatas|kolbasa",
            "boil | poached {meat} | #meat|#fish",
            "boil | vegetable soup | 3#veg",
            "boil | {veg }soup | #veg onion|potato|@stock",
            "boil | boiled {veg} | #veg",
            "boil | boiled egg | egg",
            "boil | sweet milk | milk @sweet",

            // ---- steamed (in the bamboo steamer on a pot of boiling water)
            "steam | hot dog | hot_dogs hot_dog_buns",
            "steam | shrimp dumplings (har gow) | prawns dumpling_wrappers|wonton_wrappers",
            "steam | siu mai | @mince wonton_wrappers",
            "steam | steamed {meat }dumplings | dumpling_wrappers",
            "steam | steamed dumplings | dumplings_frozen",
            "steam | char siu bao | bao_buns",
            "steam | lo mai gai | sticky_rice @poultry",
            "steam | sticky rice | sticky_rice",
            "steam | steamed {rice} | @rice",
            "steam | Cantonese steamed fish | @whitefish ginger|spring_onion",
            "steam | steamed {fish} | #fish",
            "steam | steamed egg custard | egg",
            "steam | pudim | condensed_milk egg",
            "steam | Christmas pudding | christmas_pudding",
            "steam | steamed {veg} | #veg",

            // ---- soaked (in a bowl of water from the kettle)
            "soak | {noodle} | rice_vermicelli|glass_noodles",
            "soak | vegetable couscous | couscous #veg",
            "soak | couscous | couscous",
            "soak | soaked shiitake | dried_shiitake",
            "soak | a cup of tea | @tea",
            "soak | jasmine tea | jasmine_tea",
            "soak | coffee | @coffee",
            "soak | mate | mate_tea",
            "soak | hot chocolate | hot_chocolate|cocoa",

            // ---- baked or roasted (the oven)
            "bake | blackberry and apple crumble | blackberries apple @flour|oats butter @sweet",
            "bake | blackberry and apple pie | blackberries apple @flour butter",
            "bake | hazelnut cake | @flour egg @sweet hazelnuts",
            "bake | date and nut loaf | @flour dates hazelnuts",
            "bake | baobab cakes | @flour baobab_fruit @sweet",
            "bake | wild mushroom pie | @flour butter @wildmush",
            "bake | roast chestnuts | sweet_chestnuts !#meat !#veg",
            "bake | s'mores | graham_crackers marshmallows chocolate",
            "bake | hot dog | hot_dogs hot_dog_buns",
            "bake | cornbread | cornbread_mix",
            "bake | pumpkin pie | pumpkin_pie_filling @flour|graham_crackers",
            "bake | baked mac and cheese | mac_and_cheese",
            "bake | tater tots | tater_tots",
            "bake | bagel with cream cheese | bagels cream_cheese",
            "bake | toasted bagel | bagels",
            "bake | toasted bun | hot_dog_buns",
            "bake | toasted marshmallows | marshmallows",
            "bake | Christmas cake | @flour egg mixed_dried_fruit",
            "bake | mince pies | @flour butter|suet mixed_dried_fruit",
            "bake | gingerbread | @flour ginger|cinnamon golden_syrup|honey|brown_sugar",
            "bake | medovik | honey @flour egg smetana|double_cream",
            "bake | pão de queijo | tapioca_starch @cheese|egg",
            "bake | pão de queijo | pao_de_queijo",
            "bake | bolo de fubá | fuba egg",
            "bake | carrot cake with chocolate topping | carrot @flour egg chocolate|cocoa",
            "bake | carrot cake | carrot @flour egg",
            "bake | pudim | condensed_milk egg",
            "bake | tvorog zapekanka | tvorog egg",
            "bake | pirozhki | @flour yeast @cabbage|@mince|potato",
            "bake | Yorkshire puddings | yorkshire_puddings",
            "bake | toad in the hole | @flour egg milk sausage|chipolatas",
            "bake | banana bread | @flour egg @sweet banana",
            "bake | {fruit }crumble | #fruit @flour|oats butter @sweet",
            "bake | chocolate cake | @flour egg @sweet chocolate|cocoa",
            "bake | {fruit }cake | @flour egg @sweet #fruit",
            "bake | sponge cake | @flour egg @sweet",
            "bake | Yorkshire puddings | @flour egg milk !@sweet",
            "bake | {fruit }pie | @flour butter #fruit",
            "bake | chocolate cookies | @flour @sweet butter chocolate|cocoa",
            "bake | shortbread | @flour @sweet butter",
            "bake | {meat }pizza | @flour @cheese tomato|chopped_tomatoes|tomato_puree",
            "bake | cheese scones | @flour @cheese",
            "bake | bread rolls | @flour milk|egg|butter|yeast",
            "bake | flatbread | @flour",
            "bake | lasagna | @pasta beef_mince tomato|chopped_tomatoes|tomato_puree @cheese",
            "bake | baked mac and cheese | @pasta @cheese milk",
            "bake | pasta bake | @pasta @cheese",
            "bake | shepherd's pie | lamb_leg potato^B",
            "bake | cottage pie | beef_mince potato^B",
            "bake | fish pie | @whitefish|prawns potato^B",
            "bake | potato gratin | potato @cheese milk|double_cream",
            "bake | margherita pizza | frozen_pizza",
            "bake | oven fries | oven_chips",
            "bake | fish fingers | fish_fingers",
            "bake | spring rolls | spring_rolls",
            "bake | sage and onion stuffing | stuffing_mix",
            "bake | pigs in blankets | pigs_in_blankets",
            "bake | pigs in blankets | chipolatas|sausage bacon",
            "bake | crispy pork belly | pork_belly",
            "bake | char siu | pork_mince hoisin|honey",
            "bake | honey-glazed gammon | gammon honey|brown_sugar|golden_syrup",
            "bake | roast duck with plum sauce | duck plum_sauce|hoisin",
            "bake | roast {joint}{ with veg} | @joint",
            "bake | roast {meat}{ with veg} | #meat",
            "bake | baked {fish}{ with veg} | #fish",
            "bake | goose-fat roast potatoes | potato goose_fat",
            "bake | crispy roast potatoes | potato^B @oil",
            "bake | roast potatoes | roast_potatoes_frozen",
            "bake | jacket potato with beans | potato baked_beans",
            "bake | jacket potato with cheese | potato @cheese",
            "bake | honey-roast parsnips | parsnip honey",
            "bake | roast vegetables | 2#veg",
            "bake | roast potatoes | potato",
            "bake | roast {veg} | #veg",
            "bake | cheese on toast | @bread @cheese",
            "bake | toast | @bread",
            "bake | baked {fruit} | #fruit",
            "bake | baked eggs | egg",

            // ---- mixed (in the stand mixer)
            "mix | pancake batter | pancake_mix",
            "mix | cornbread batter | cornbread_mix",
            "mix | chocolate buttercream | butter icing_sugar cocoa|chocolate !@flour",
            "mix | buttercream | butter icing_sugar !@flour",
            "mix | Chantilly cream | double_cream icing_sugar|sugar|vanilla !@flour !egg",
            "mix | whipped cream | double_cream !@flour !egg",
            "mix | {fruit }fool | #fruit double_cream|yoghurt|custard !@flour",
            "mix | meringue | egg @sweet !@flour !butter !milk",
            "mix | mashed potato | potato^B",
            "mix | brigadeiro mixture | condensed_milk cocoa|chocolate|hot_chocolate",
            "mix | pão de queijo dough | tapioca_starch @cheese|egg",
            "mix | bolo de fubá batter | fuba egg",
            "mix | gingerbread dough | @flour ginger|cinnamon golden_syrup|honey|brown_sugar",
            "mix | carrot cake batter | carrot @flour egg",
            "mix | chocolate cake batter | @flour egg @sweet chocolate|cocoa",
            "mix | banana bread batter | @flour egg @sweet banana",
            "mix | {fruit }cake batter | @flour egg @sweet #fruit",
            "mix | cake batter | @flour egg @sweet",
            "mix | Yorkshire pudding batter | @flour egg milk !@sweet",
            "mix | pancake batter | @flour egg|milk|kefir",
            "mix | bread dough | @flour yeast",
            "mix | cookie dough | @flour @sweet butter",
            "mix | crumble topping | @flour|oats butter",
            "mix | pastry | @flour butter|suet",
            "mix | scone dough | @flour @cheese",

            // ---- pounded (in the pilão)
            "pound | paçoca de carne seca | carne_seca cassava_flour",
            "pound | paçoca de amendoim | peanut_butter|pacoca cassava_flour|@sweet",
            "pound | alho socado | garlic salt !#meat",
            "pound | tempero | garlic onion|spring_onion|parsley|coriander|chilli !#meat",
            "pound | pounded {meat} | #meat",
            "pound | crushed spices | 2#spice",

            // ---- put together cold
            "raw | dates with honeycomb | dates honeycomb",
            "raw | cloudberries and cream | cloudberries double_cream|milk",
            "raw | watercress salad | watercress !@bread",
            "raw | hot dog | hot_dog_buns hot_dogs^F",
            "raw | hot dog | hot_dog_buns hot_dogs^B",
            "raw | hot dog | hot_dog_buns hot_dogs^R",
            "raw | hot dog | hot_dog_buns hot_dogs^S",
            "raw | PB&J sandwich | @bread peanut_butter grape_jelly|strawberry_jam|varenye",
            "raw | bagel with cream cheese and smoked salmon | bagels cream_cheese smoked_salmon",
            "raw | bagel with cream cheese | bagels cream_cheese",
            "raw | Romeu e Julieta | guava_paste @cheese",
            "raw | strawberries and cream | strawberry double_cream",
            "raw | {fruit }and cream | #fruit double_cream|smetana",
            "raw | trifle | custard double_cream #fruit|strawberry_jam",
            "raw | Olivier salad | potato^B mayonnaise pickled_cucumbers",
            "raw | herring under a fur coat | herring beetroot^B mayonnaise",
            "raw | vinegret | beetroot^B sauerkraut|pickled_cucumbers",
            "raw | herring with potatoes | herring potato^B",
            "raw | buterbrod with red caviar | @bread red_caviar",
            "raw | buterbrod with kolbasa | @bread kolbasa",
            "raw | smoked salmon on rye | rye_bread smoked_salmon",
            "raw | coleslaw | cabbage carrot mayonnaise",
            "raw | cucumber salad with smetana | cucumber smetana|dill",
            "raw | tvorog with {x} | tvorog honey|varenye|strawberry_jam|condensed_milk",
            "raw | açaí bowl | acai",
            "raw | mince pie with brandy butter | mince_pies brandy_butter",
            "raw | mince pie and cream | mince_pies double_cream",
            "raw | jam sandwich | @bread strawberry_jam|varenye|doce_de_leite",
            "raw | peanut butter sandwich | @bread peanut_butter",
            "raw | cheese and tomato sandwich | @bread @cheese tomato",
            "raw | cheese sandwich | @bread @cheese",
            "raw | {meat }sandwich | @bread #meat|#fish",
            "raw | sweet sandwich | @bread butter #fruit|chocolate",
            "raw | bread and butter | @bread butter",
            "raw | banana sandwich | @bread banana",
            "raw | fruit salad | 2#fruit",
            "raw | salad | 2#veg",
            "raw | {fruit }and cream | #fruit milk",
            "raw | {fruit }with sugar | #fruit @sweet",
        };

        class Alt { public string kind, value; public char hist; }
        class Need { public bool not; public int min = 1; public List<Alt> alts = new List<Alt>(); }
        class Rule { public string way, name; public List<Need> needs = new List<Need>(); }
        static List<Rule> _rules;

        static List<Rule> Rules()
        {
            if (_rules != null) return _rules;
            _rules = Table.Select(ParseLine).ToList();
            return _rules;
        }

        static Rule ParseLine(string line)
        {
            // (the needs hold '|' between alternatives: the first two cuts are the way and the name)
            int a = line.IndexOf('|'), b = line.IndexOf('|', a + 1);
            var r = new Rule { way = line.Substring(0, a).Trim(), name = line.Substring(a + 1, b - a - 1).Trim() };
            foreach (var tok in line.Substring(b + 1).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var n = new Need();
                string t = tok;
                if (t.StartsWith("!")) { n.not = true; t = t.Substring(1); }
                if (t.Length > 1 && char.IsDigit(t[0])) { n.min = t[0] - '0'; t = t.Substring(1); }
                char hist = '\0';
                int caret = t.IndexOf('^');
                if (caret >= 0) { hist = t[caret + 1]; t = t.Substring(0, caret); }
                foreach (var alt in t.Split('|'))
                {
                    if (alt.StartsWith("@")) n.alts.Add(new Alt { kind = "group", value = alt.Substring(1), hist = hist });
                    else if (alt.StartsWith("#")) n.alts.Add(new Alt { kind = "kind", value = alt.Substring(1), hist = hist });
                    else n.alts.Add(new Alt { kind = "id", value = alt, hist = hist });
                }
                r.needs.Add(n);
            }
            return r;
        }

        static readonly Rule GravyFromJuices = ParseLine("boil | proper gravy | gravy_granules|@stock|@thick");

        static bool Is(Ingredient i, Alt a)
        {
            switch (a.kind)
            {
                case "group": return Groups.TryGetValue(a.value, out var g) && (System.Array.IndexOf(g, i.id) >= 0 || i.like != null && System.Array.IndexOf(g, i.like) >= 0);
                case "kind": return i.kind == a.value && !(i.Seasoning && (a.value == "veg" || a.value == "fruit" || a.value == "meat"));
                default: return i.id == a.value || i.like != null && i.like == a.value;
            }
        }

        static bool Meets(Rule r, List<(Bit b, Ingredient i)> all, VesselState s)
        {
            foreach (var n in r.needs)
            {
                int count;
                if (n.alts.Count == 1 && n.alts[0].kind == "id" && n.alts[0].value == "water") count = s.water > 0.05f ? 1 : 0;
                else
                    count = all.Where(x => n.alts.Any(a => Is(x.i, a) && (a.hist == '\0' || x.b.Had(a.hist)))).Select(x => x.i.id).Distinct().Count();
                if (n.not ? count > 0 : count < n.min) return false;
            }
            return true;
        }

        static string Join(List<string> names)
        {
            names = names.Distinct().ToList();
            if (names.Count == 0) return "";
            if (names.Count == 1) return names[0];
            if (names.Count == 2) return names[0] + " and " + names[1];
            return string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
        }

        static string Fill(string name, List<(Bit b, Ingredient i)> all, Rule r)
        {
            string First(System.Func<Ingredient, bool> f) => all.Where(x => f(x.i) && !x.i.Seasoning).Select(x => x.i.tag).FirstOrDefault();
            string meat = First(i => i.kind == "meat" || i.kind == "fish");
            string veg = First(i => i.kind == "veg");
            string fruit = First(i => i.kind == "fruit");
            string fish = First(i => i.kind == "fish");
            string noodle = First(i => i.kind == "noodle");
            string rice = all.Where(x => Groups["rice"].Contains(x.i.id)).Select(x => x.i.name).FirstOrDefault();
            string joint = all.Where(x => x.i.Joint).Select(x => x.i.tag).FirstOrDefault();
            var named = new HashSet<string>(r.needs.Where(n => !n.not && n.alts.Count == 1 && n.alts[0].kind == "id").Select(n => n.alts[0].value));
            string other = all.Where(x => !named.Contains(x.i.id) && !x.i.Seasoning).Select(x => x.i.tag).FirstOrDefault()
                        ?? all.Where(x => !named.Contains(x.i.id)).Select(x => x.i.tag).FirstOrDefault();
            var vegs = all.Where(x => x.i.kind == "veg" && !x.i.Seasoning).Select(x => x.i.tag).Distinct().Take(2).ToList();
            name = name.Replace("{meat }", meat != null ? meat + " " : "").Replace("{meat}", meat ?? "meat")
                       .Replace("{veg }", veg != null ? veg + " " : "").Replace("{veg}", veg ?? "vegetables")
                       .Replace("{fruit }", fruit != null ? fruit + " " : "").Replace("{fruit}", fruit ?? "fruit")
                       .Replace("{fish}", fish ?? "fish").Replace("{noodle}", noodle ?? "noodles").Replace("{rice}", rice ?? "rice")
                       .Replace("{joint}", joint ?? meat ?? "meat")
                       .Replace("{ with veg}", vegs.Count > 0 ? " with " + Join(vegs) : "")
                       .Replace("{x }", other != null ? other + " " : "").Replace("{x}", other ?? "honey");
            return name.Trim();
        }

        /// <summary>Is this ingredient one of a group ("bread": bread, rye bread, rolls, a baguette, pão francês)?</summary>
        public static bool InGroup(string group, string id) => id != null && Groups.TryGetValue(group, out var g) && System.Array.IndexOf(g, id) >= 0;

        static string Way(VesselState s)
        {
            if (s.method == "mix" || s.method == "pound") return s.method;      // (what the mixer or the pilão made, until it is cooked)
            if (Food.Doneness(s) < 0) return "raw";
            switch (s.method)
            {
                case "boil": case "bake": case "steam": case "soak": case "fry": return s.method;
                default: return "raw";
            }
        }

        /// <summary>The name of what is in one pan, pot, dish or bowl (or a plate with one helping).</summary>
        public static string Name(VesselState s)
        {
            if (s.portions != null && s.portions.Count > 1) return PlateName(s);
            var all = s.bits.Select(b => (b, i: Food.Get(b.id))).Where(x => x.i != null).ToList();
            if (all.Count == 0) return s.water > 0.05f ? (s.warm > 0 ? "hot water" : "water") : "nothing";
            string way = Way(s);
            string name = null;
            if (s.juice > 0.05f && way == "boil" && Meets(GravyFromJuices, all, s)) name = "proper gravy";
            // (what the mixer or the pilão made, if it isn't one of theirs, may be something put together cold: a fruit salad)
            foreach (string w in way == "mix" || way == "pound" ? new[] { way, "raw" } : new[] { way })
            {
                if (name != null) break;
                foreach (var r in Rules())
                {
                    if (r.way != w) continue;
                    if (!Meets(r, all, s)) continue;
                    name = Fill(r.name, all, r);
                    break;
                }
            }
            if (name == null)
            {
                // nothing in the table: named after what is in it
                var body = all.Where(x => !x.i.Seasoning).Select(x => x.i.tag).Distinct().ToList();
                if (body.Count == 0) body = all.Select(x => x.i.tag).Distinct().ToList();
                string what = body.Count == 1 ? body[0] : Join(body.Take(3).ToList());
                switch (way)
                {
                    case "fry": name = "fried " + what; break;
                    case "boil": name = body.Count >= 2 ? what + " broth" : "boiled " + what; break;
                    case "bake": name = "baked " + what; break;
                    case "steam": name = "steamed " + what; break;
                    case "soak": name = "soaked " + what; break;
                    case "mix": name = body.Count == 1 ? "whisked " + what : "a mix of " + Join(all.Select(x => x.i.tag).Distinct().Take(4).ToList()); break;
                    case "pound": name = "pounded " + Join(all.Select(x => x.i.tag).Distinct().Take(3).ToList()); break;
                    default: name = body.Count == 1 ? what : what + " platter"; break;
                }
            }
            name = Season(name, all, way);
            if (way == "mix" || way == "pound") return name;
            int done = Food.Doneness(s);
            if (done == 2) return "burnt " + name;
            if (done == 0) return "half-cooked " + name;
            return name;
        }

        /// <summary>A little more in the name for what it was seasoned with ("spicy", "garlicky").</summary>
        static string Season(string name, List<(Bit b, Ingredient i)> all, string way)
        {
            if (way == "raw" || way == "soak" || way == "mix" || way == "pound") return name;
            bool Has(params string[] ids) => all.Any(x => ids.Contains(x.i.id) || x.i.like != null && ids.Contains(x.i.like));
            string lower = name.ToLowerInvariant();
            if (Has("bbq_sauce") && (way == "fry" || way == "bake") && all.Any(x => x.i.kind == "meat") && !lower.Contains("bbq") && !lower.Contains("hot dog") && !lower.Contains("corn dog") && !lower.Contains(" dinner"))
            {
                // (American) barbecue: "roast chicken" and "fried chicken" are "BBQ chicken"; any other name keeps its start
                foreach (string start in new[] { "roast ", "fried ", "baked " })
                    if (lower.StartsWith(start) && !lower.StartsWith("fried rice")) { name = name.Substring(start.Length); break; }
                name = "BBQ " + name;
            }
            else if (Has("chilli", "dried_chillies", "chilli_oil", "chilli_bean_paste") && !lower.Contains("kung pao") && !lower.Contains("mapo") && !lower.Contains("dan dan") && !lower.Contains("chilli") && !lower.Contains("curry"))
                name = "spicy " + name;
            else if (Has("garlic") && (lower.Contains("stir-fry") || lower.StartsWith("fried ") || lower.Contains("in oyster sauce")) && !lower.Contains("garlic"))
                name = "garlic " + name;
            else if (Has("five_spice") && lower.StartsWith("roast ")) name = "five-spice " + name;
            else if (Has("rosemary", "thyme", "sage") && lower.StartsWith("roast ") && !lower.Contains("herb")) name = "herby " + name;
            return name;
        }

        /// <summary>Seasoning makes a dish better, up to a point: one to three of them are good, too many is a muddle.</summary>
        public static float SeasoningBonus(VesselState s)
        {
            var seasonings = s.bits.Select(b => Food.Get(b.id)).Where(i => i != null && i.Seasoning).Select(i => i.id).ToList();
            if (seasonings.Count == 0) return 0;
            int kinds = seasonings.Distinct().Count();
            int splashes = seasonings.Count;
            if (kinds >= 6 || splashes >= 10) return -0.12f;       // over-seasoned
            float bonus = Mathf.Min(kinds, 3) * 0.035f;
            if (seasonings.Contains("salt") && seasonings.Contains("black_pepper")) bonus += 0.02f;
            return bonus;
        }

        // ------------------------------------------------------------------ plates with several helpings

        static bool PortionHas(VesselState s, int p, System.Func<Bit, Ingredient, bool> f)
            => s.bits.Any(b => b.p == p && Food.Get(b.id) is Ingredient i && f(b, i));

        static bool AnyPortion(VesselState s, System.Func<Bit, Ingredient, bool> f, out int which)
        {
            which = -1;
            for (int p = 0; p < s.portions.Count; p++) if (PortionHas(s, p, f)) { which = p; return true; }
            return false;
        }

        static bool Roasted(Bit b) => b.Had('R') || b.m == "R";

        /// <summary>What a plate with several helpings on it is, taken together.</summary>
        public static string PlateName(VesselState s)
        {
            var names = s.portions.Select(p => p.dish ?? "").ToList();
            string Lower(int i) => names[i].ToLowerInvariant();
            bool Named(string part, out int i) { i = names.FindIndex(n => n.ToLowerInvariant().Contains(part)); return i >= 0; }

            bool turkey = AnyPortion(s, (b, i) => (i.id == "turkey" || i.id == "turkey_crown") && Roasted(b), out int ti);
            bool roastPotato = AnyPortion(s, (b, i) => (i.id == "potato" || i.id == "roast_potatoes_frozen") && Roasted(b), out _);
            int veg = s.bits.Where(b => Food.Get(b.id) is Ingredient i && Groups["xveg"].Contains(i.id) && b.cook >= 0.6f).Select(b => b.id).Distinct().Count();
            bool gravy = Named("gravy", out _);
            var trimmings = new List<string>();
            if (Named("pigs in blankets", out _)) trimmings.Add("pigs in blankets");
            if (Named("stuffing", out _)) trimmings.Add("stuffing");
            if (Named("cranberry sauce", out _) || s.bits.Any(b => b.id == "cranberry_sauce")) trimmings.Add("cranberry sauce");
            if (Named("bread sauce", out _)) trimmings.Add("bread sauce");
            if (Named("parsnip", out _)) trimmings.Add("parsnips");
            if (Named("yorkshire", out _)) trimmings.Add("Yorkshire puddings");

            // (American) a Thanksgiving plate: roast turkey with the sides that say so (cornbread, mac and cheese, sweet
            // potato, pumpkin pie), and gravy or cranberry sauce; looked for first, since a Christmas plate has none of those
            var fixings = new List<string>();
            if (Named("cornbread", out _)) fixings.Add("cornbread");
            if (Named("mac and cheese", out _)) fixings.Add("mac and cheese");
            if (s.bits.Any(b => b.id == "sweet_potato" && b.cook >= 0.6f)) fixings.Add("sweet potato");
            if (Named("pumpkin pie", out _)) fixings.Add("pumpkin pie");
            bool cranberry = Named("cranberry sauce", out _) || s.bits.Any(b => b.id == "cranberry_sauce");
            if (turkey && fixings.Count > 0 && (gravy || cranberry))
            {
                int sides = fixings.Count + (gravy ? 1 : 0) + (cranberry ? 1 : 0) + (Named("stuffing", out _) ? 1 : 0) + (veg > 0 ? 1 : 0) + (roastPotato || Named("mashed", out _) ? 1 : 0);
                return sides >= 5 ? "Thanksgiving dinner with all the fixings" : "Thanksgiving dinner";
            }

            if (turkey && roastPotato && veg >= 2 && gravy)
                return trimmings.Count >= 3 ? "Christmas dinner with all the trimmings" : "Christmas dinner";

            bool joint = AnyPortion(s, (b, i) => i.Joint && Roasted(b), out int ji);
            if (joint && roastPotato && veg >= 1 && gravy)
            {
                var j = s.bits.Where(b => b.p == ji).Select(b => Food.Get(b.id)).FirstOrDefault(i => i != null && i.Joint);
                return "roast " + (j != null ? j.tag : "meat") + " dinner" + (Named("yorkshire", out _) ? " with Yorkshire puddings" : "");
            }
            bool pudding = Named("christmas pudding", out int pi);
            if (pudding)
            {
                var with = new List<string>();
                if (Named("custard", out _) || s.bits.Any(b => b.id == "custard")) with.Add("custard");
                if (s.bits.Any(b => b.id == "brandy_butter")) with.Add("brandy butter");
                if (s.bits.Any(b => b.id == "double_cream")) with.Add("cream");
                if (with.Count > 0) return "Christmas pudding with " + Join(with);
            }
            bool rice = AnyPortion(s, (b, i) => Groups["rice"].Contains(i.id) && b.Had('B'), out int ri);
            bool beans = Named("feijão", out _) || Named("feijoada", out _);
            if (rice && beans)
            {
                bool meat = s.bits.Any(b => Food.Get(b.id)?.kind == "meat" || Food.Get(b.id)?.kind == "fish");
                if (Named("feijoada", out _)) return "feijoada with rice" + (Named("farofa", out _) ? " and farofa" : "") + (Named("couve", out _) ? " and couve" : "");
                return meat || Named("farofa", out _) || Named("salad", out _) ? "prato feito" : "arroz e feijão";
            }
            // (American) a cooked frank in a bun, and what was put on it
            if (s.bits.Any(b => b.id == "hot_dog_buns") && s.bits.Any(b => b.id == "hot_dogs" && (b.HadHeat || b.cook >= 0.6f)))
            {
                bool chili = Named("chili", out _);
                var on = s.bits.Where(b => b.id == "yellow_mustard" || b.id == "ketchup" || b.id == "bbq_sauce" || b.id == "onion" || b.id == "sauerkraut" || Groups["cheese"].Contains(b.id))
                               .Select(b => Groups["cheese"].Contains(b.id) ? "cheese" : Food.Get(b.id)?.tag ?? b.id).Distinct().ToList();
                string dog = chili ? "chili dog" : "hot dog";
                return on.Count > 0 ? dog + " with " + Join(on) : dog;
            }
            // a bagel and what is spread on it (a toasted bagel is not "toast")
            if (Named("bagel", out int bagelAt) && !Lower(bagelAt).Contains(" with "))
            {
                bool Spread(string id) => s.bits.Any(b => b.id == id);
                string bagel = s.bits.Any(b => b.id == "bagels" && (b.HadHeat || b.cook >= 0.6f)) ? "toasted bagel" : "bagel";
                if (Spread("cream_cheese")) return bagel + " with cream cheese" + (Spread("smoked_salmon") ? " and smoked salmon" : "");
                var spreads = new List<string>();
                if (Spread("butter")) spreads.Add("butter");
                if (Spread("peanut_butter")) spreads.Add("peanut butter");
                spreads.AddRange(s.bits.Where(b => Groups["jam"].Contains(b.id)).Select(b => Food.Get(b.id)?.tag ?? b.id));
                if (Spread("egg")) spreads.Add("egg");
                if (s.bits.Any(b => Groups["cheese"].Contains(b.id))) spreads.Add("cheese");
                if (spreads.Count > 0) return bagel + " with " + Join(spreads.Distinct().ToList());
            }
            // peanut butter and jelly on bread, put on the plate one after the other
            if (s.bits.Any(b => b.id == "peanut_butter") && s.bits.Any(b => Groups["bread"].Contains(b.id) && b.id != "bagels" && b.id != "hot_dog_buns")
                && s.bits.Any(b => b.id == "grape_jelly" || b.id == "strawberry_jam" || b.id == "varenye"))
                return Named("toast", out _) ? "toasted PB&J sandwich" : "PB&J sandwich";
            // a toasted marshmallow and chocolate between graham crackers
            if (s.bits.Any(b => b.id == "graham_crackers") && s.bits.Any(b => b.id == "marshmallows") && s.bits.Any(b => b.id == "chocolate")) return "s'mores";
            if (Named("pelmeni", out _) && s.bits.Any(b => b.id == "smetana")) return "pelmeni with smetana";
            if (Named("pancakes", out int bi) || Named("oladyi", out bi))
            {
                if (s.bits.Any(b => b.id == "maple_syrup") && !Lower(bi).Contains("maple"))
                    return names[bi] + " with " + (s.bits.Any(b => b.id == "butter") ? "butter and " : "") + "maple syrup";
                var top = s.bits.Where(b => b.id == "red_caviar" || b.id == "smetana" || b.id == "varenye" || b.id == "honey" || b.id == "condensed_milk").Select(b => Food.Get(b.id).tag).Distinct().ToList();
                if (top.Count > 0) return "blini with " + Join(top);
            }
            bool Toast(out int at) { at = names.FindIndex(n => { string l = n.ToLowerInvariant(); return l.Contains("toast") && !l.Contains("toasted"); }); return at >= 0; }
            if (Toast(out _) && s.bits.Any(b => b.id == "baked_beans")) return "beans on toast";
            if (Toast(out int toastAt) && !Lower(toastAt).Contains("french") && !Lower(toastAt).Contains("cheese on"))
            {
                // toast with something on it
                bool Has(string id) => s.bits.Any(b => b.id == id);
                if (s.bits.Any(b => b.id == "egg")) return "egg on toast";
                if (s.bits.Any(b => Groups["cheese"].Contains(b.id))) return "cheese on toast";
                if (Has("peanut_butter")) return "peanut butter on toast";
                var spread = s.bits.Select(b => Food.Get(b.id)).FirstOrDefault(i => i != null && Groups["jam"].Contains(i.id));
                if (spread != null) return (Has("butter") ? "toast with butter and " : "toast and ") + spread.tag;
                if (Has("butter")) return "buttered toast";
                if (Has("red_caviar")) return "buterbrod with red caviar";
                if (Has("smetana")) return "toast with smetana";
            }
            bool egg = s.bits.Any(b => b.id == "egg"), bacon = s.bits.Any(b => b.id == "bacon"), sausage = s.bits.Any(b => b.id == "sausage" || b.id == "chipolatas");
            if (egg && bacon && sausage && s.bits.Any(b => b.id == "baked_beans" || b.id == "tomato" || b.id == "mushroom")) return "full breakfast";
            if (Named("fish", out _) && (Named("chips", out _) || Named("fries", out _))) return "fish and chips";
            if (rice && s.portions.Count == 2)
            {
                int other = ri == 0 ? 1 : 0;
                if (!Lower(other).Contains("rice")) return names[other] + " with " + names[ri];
            }
            // otherwise: the first (the main) with the rest
            var main = names[0];
            var rest = names.Skip(1).Where(n => n != main).Distinct().ToList();
            return rest.Count == 0 ? main : main + " with " + Join(rest);
        }

        public static float PlateQuality(VesselState s)
        {
            if (s.portions.Count == 0) return 0;
            float q = s.portions.Average(p => p.quality);
            string name = PlateName(s);
            if (name.StartsWith("Christmas dinner")) q += name.Contains("trimmings") ? 0.12f : 0.07f;
            else if (name.StartsWith("Thanksgiving dinner")) q += name.Contains("fixings") ? 0.12f : 0.07f;
            else if (name.StartsWith("roast ") && name.Contains("dinner")) q += 0.05f;
            else if (name != s.portions[0].dish + " with " + string.Join(", ", s.portions.Skip(1).Select(p => p.dish))) q += 0.03f;      // a known plate
            return Mathf.Clamp01(q);
        }

        /// <summary>How good something just out of the mixer or the pilão is, eaten as it is: whipped cream, buttercream,
        /// paçoca are good; a batter or a dough is raw (licking the bowl); raw meat pounded is not something to eat.</summary>
        public static float BlendQuality(VesselState s)
        {
            var all = s.bits.Select(b => (b, i: Food.Get(b.id))).Where(x => x.i != null).ToList();
            if (all.Count == 0) return 0;
            string name = Name(s);
            bool known = !name.StartsWith("a mix of") && !name.StartsWith("pounded ") && !name.StartsWith("whisked ");
            float q = known ? 0.88f : 0.6f;
            foreach (var (b, i) in all)
            {
                bool cooked = b.HadHeat || (!string.IsNullOrEmpty(b.m) && b.cook >= 0.6f);
                if (cooked || i.rawOk || i.Seasoning) continue;
                if (i.kind == "meat" || i.kind == "fish") q = Mathf.Min(q, 0.15f);                                // raw meat
                else if (i.form == "powder" && i.kind == "carb" || name.Contains("batter") || name.Contains("dough")) q = Mathf.Min(q, 0.4f);      // raw flour, a batter
            }
            return Mathf.Clamp01(q + SeasoningBonus(s) * 0.5f);
        }

        /// <summary>For tests and talk: how many dishes the table knows by name.</summary>
        /// <summary>For the test: every line of the table made out of the first things that fit it, and what that is then called. (line, what went in, the name it should have, the name it got)</summary>
        public static IEnumerable<(string line, List<string> with, string want, string got)> Tried()
        {
            var pool = Food.All.Concat(Together.World.WildFood.Ids.Select(Food.Get)).Where(i => i != null).ToList(); var letter = new Dictionary<string, string> { ["fry"] = "F", ["boil"] = "B", ["bake"] = "R", ["steam"] = "S", ["soak"] = "K" };
            for (int k = 0; k < Rules().Count; k++)
            {
                var r = Rules()[k]; if (r.way != "raw" && !letter.ContainsKey(r.way)) continue; string m = r.way == "raw" ? "" : letter[r.way]; var s = new VesselState { method = r.way == "raw" ? "" : r.way }; bool Water(Need n) => n.alts.Count == 1 && n.alts[0].kind == "id" && n.alts[0].value == "water";
                bool Barred(Ingredient i) => r.needs.Any(n => n.not && !Water(n) && n.alts.Any(a => Is(i, a))); if (r.way == "soak" || r.needs.Any(n => Water(n) && !n.not) || r.way == "boil" && !r.needs.Any(n => Water(n) && n.not)) s.water = 0.5f;
                foreach (var n in r.needs)
                {
                    if (n.not || Water(n)) continue; int had = 0;
                    foreach (var a in n.alts) foreach (var i in (a.kind == "id" ? pool.Where(i => i.id == a.value) : a.kind == "group" && Groups.TryGetValue(a.value, out var g) ? g.Select(Food.Get).Where(i => i != null) : pool.Where(i => Is(i, a) && i.like == null)))
                        { if (had >= n.min || Barred(i) || s.bits.Any(b => b.id == i.id)) continue; had++; s.bits.Add(new Bit { id = i.id, cook = r.way == "raw" ? 0 : 1, m = m, how = a.hist == '\0' || a.hist.ToString() == m ? "" : a.hist.ToString() }); }
                }
                var all = s.bits.Select(b => (b, i: Food.Get(b.id))).Where(x => x.i != null).ToList(); if (all.Count == 0) { yield return (Table[k], new List<string>(), r.name, "(nothing fits it)"); continue; } yield return (Table[k], s.bits.Select(b => b.id).ToList(), Fill(r.name, all, r), Name(s));
            }
        }
        public static int Known => Rules().Select(r => r.name).Distinct().Count() + 8;
    }
}
