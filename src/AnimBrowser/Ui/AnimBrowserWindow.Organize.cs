using System.Collections.Generic;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;
using UnityEngine;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    public sealed partial class AnimBrowserWindow
    {
        internal OrganizeView Organize = null!;

        partial void InitOrganize() => Organize = new OrganizeView(this);

        partial void DrawOrganize(Rect r, ref bool drawn)
        {
            Organize.Draw(r);
            drawn = MiddleView == Middle.Organize;
        }

        internal void OpenOrganize(string? focusId = null, bool rename = false)
        {
            if (C.Loading)
            {
                C.Message("The library is still loading.");
                return;
            }
            Organize.Open(focusId, rename);
        }

        partial void MainMenuOrganize(List<MenuItem> items)
        {
            items.Insert(0, new MenuItem("Organize library…", "folder-tree", () => OpenOrganize(C.SelectedNode?.Id)));
            items.Insert(1, MenuItem.Sep());
        }

        partial void NodeMenuOrganize(LibraryNode n, List<MenuItem> items)
        {
            bool library = !C.Options.OriginalView;
            items.Add(new MenuItem("Rename…", "pencil", () => OpenOrganize(n.Id, rename: true), library));
            items.Add(new MenuItem("Organize library…", "folder-tree", () => OpenOrganize(library ? n.Id : null)));
        }
    }
}
