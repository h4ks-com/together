using System.Linq;
using Together.Items;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Build mode's drawer and the things people make themselves (Items/UserItems.cs): each is listed under its
    /// category with its picture, as soon as its file is in the Items folder; "Your own" lists them all together. "Add your own…"
    /// asks for a .glb file, copies it into the Items folder and puts the thing in your hand, ready to set down; files
    /// can also be dropped in the folder itself.
    /// </summary>
    public partial class BuildMode
    {
        bool _itemsHooked;

        /// <summary>The things from the Items folder (and those sent by friends), in the catalogue's list.</summary>
        void MergeUserItems()
        {
            if (_catalogue == null) return;
            MergeRest();      // what only the host finds (Build/BuildMode.Rest.cs)
            if (!_itemsHooked)
            {
                _itemsHooked = true;
                UserItems.Changed += () =>
                {
                    if (this == null || !_active || _tabs == null || _mode != "things") return;
                    FillTabs();
                    FillTiles();
                };
            }
            _catalogue.RemoveAll(c => UserItems.Is(c.id));
            foreach (var e in UserItems.Listed)
            {
                string id = e.Id, cat = UserItems.CategoryOf(e);
                _catalogue.Add((id, cat, e.facts.name + (e.facts.about != "" ? ": " + e.facts.about : "")));
                _meta[id] = new Meta { about = e.facts.name, size = new Vector3(e.facts.size.x, e.facts.size.z, e.facts.size.y) };
                if (e.facts.recolour.Count > 0) _recolourable.Add(id); else _recolourable.Remove(id);
            }
        }

        /// <summary>A thing's picture for the drawer: the catalogue's own, or one drawn for a thing someone made.</summary>
        static Texture Thumb(string id) => UserItems.Is(id) ? UserItems.Thumb(id) : RestThumb(id) ?? Resources.Load<Texture2D>("CatalogueThumbs/" + id);

        /// <summary>Under the categories: everything of your own, a way to add to it, and the folder it is kept in.</summary>
        void UserItemsButton()
        {
            if (UserItems.Listed.Any()) SideButton(CatLabel(UserItems.OwnCategory), "Tab_" + UserItems.OwnCategory, () => OpenCategory(UserItems.OwnCategory));
            SideButton("Add your own…", "Items_add", () => UserItems.Pick(Added));
            SideButton("Items folder", "Items_folder", () =>
            {
                UserItems.OpenFolder();
                Say("Your things are kept in this folder. A .glb file put in it appears here by itself.");
            });
        }

        void OpenCategory(string cat)
        {
            _category = cat;
            if (_search != null && _search.text != "") _search.text = "";
            FillTiles();
            if (_drawerScroll != null) _drawerScroll.verticalNormalizedPosition = 1;
        }

        /// <summary>A file was chosen and is in: its thing is shown under "Your own" and put in the hand.</summary>
        void Added(UserItems.Entry e)
        {
            if (this == null || !_active) return;
            if (_mode != "things") SetMode("things");
            FillTabs();
            OpenCategory(UserItems.OwnCategory);
            StartPlacing(e.Id);
        }

        public bool IsCarrying(Placed p) => p != null && _carrying == p;

        /// <summary>For the test: how many of the drawer's things are someone's own, and in which categories.</summary>
        public string UserItemsInDrawer()
        {
            MergeUserItems();
            var mine = _catalogue.Where(c => UserItems.Is(c.id)).ToList();
            return $"{mine.Count} in the drawer: " + string.Join(", ", mine.Select(c => $"{c.name.Split(':')[0]} ({CatLabel(c.cat)})"));
        }
    }
}
