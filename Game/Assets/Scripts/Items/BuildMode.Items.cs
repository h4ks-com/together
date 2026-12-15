using System.Linq;
using Together.Items;
using UnityEngine;

namespace Together.Build
{
    /// <summary>
    /// Build mode's drawer and the things people make themselves (Items/UserItems.cs): each is listed under its
    /// category with its picture, as soon as its file is in the Items folder; "Your own" also has a button that opens
    /// the folder to drop files in.
    /// </summary>
    public partial class BuildMode
    {
        bool _itemsHooked;

        /// <summary>The things from the Items folder (and those sent by friends), in the catalogue's list.</summary>
        void MergeUserItems()
        {
            if (_catalogue == null) return;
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
        static Texture Thumb(string id) => UserItems.Is(id) ? UserItems.Thumb(id) : Resources.Load<Texture2D>("CatalogueThumbs/" + id);

        /// <summary>Under the categories: the Items folder, to add things of your own.</summary>
        void UserItemsButton()
        {
            SideButton("Add your own…", "Items_folder", () =>
            {
                UserItems.OpenFolder();
                Say("Put .glb files made with the Together items add-on for Blender (in the game's Tools folder) into this folder: they appear here, under their category.");
            });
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
