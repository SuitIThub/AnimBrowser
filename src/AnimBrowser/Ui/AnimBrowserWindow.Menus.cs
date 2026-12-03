using System.Collections.Generic;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    public sealed partial class AnimBrowserWindow
    {
        /// <summary>Right-click menu of a gallery tile.</summary>
        internal List<MenuItem> TileMenu(Entry e)
        {
            bool fav = C.IsFavorite(e);
            var items = new List<MenuItem>
            {
                new MenuItem("Apply", "play", () => C.Apply(e)),
            };
            if (e.Card != null)
                foreach (var p in RoleAssign.Phases(e.Card))
                    if (RoleAssign.Phases(e.Card).Count > 1)
                        items.Add(new MenuItem("Apply " + GalleryView.PhaseLabel(p), null, () => C.Apply(e, p)));
            items.Add(MenuItem.Sep());
            items.Add(new MenuItem(fav ? "Remove from favourites" : "Add to favourites", "star", () => C.ToggleFavorite(e)));
            items.Add(new MenuItem("Show in the tree", "folder-tree", () => RevealInTree(e)));
            TileMenuExtra(e, items);
            return items;
        }

        partial void TileMenuExtra(Entry e, List<MenuItem> items);

        /// <summary>Right-click menu of a tree node; the organize part adds rename, move, unite, …</summary>
        internal List<MenuItem> NodeMenu(LibraryNode n)
        {
            var items = new List<MenuItem>
            {
                new MenuItem("Open", "folder-open", () => C.SelectNode(n)),
            };
            NodeMenuOrganize(n, items);
            NodeMenuExtra(n, items);
            return items;
        }

        partial void NodeMenuExtra(LibraryNode n, List<MenuItem> items);
        partial void NodeMenuOrganize(LibraryNode n, List<MenuItem> items);

        partial void UndoRedoHotkeys()
        {
            if (AnimBrowserConfig.HotkeyUndo is { } u && u.Value.IsDown()) C.Undo();
            if (AnimBrowserConfig.HotkeyRedo is { } r && r.Value.IsDown()) C.Redo();
        }

        internal void RevealInTree(Entry e)
        {
            var node = C.Tree?.NodeOfCategory(e.Primary.Group, e.Primary.Category);
            if (node == null) return;
            TreeView.ClearSearch();
            C.SelectNode(node);
            C.Selected.Clear();
            C.Selected.Add(e.Key);
            C.Anchor = e.Key;
        }
    }
}
