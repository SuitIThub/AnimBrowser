using System;
using System.Collections.Generic;
using System.Linq;
using HS2SandboxPlugin.AnimBrowserNext.Integration;
using HS2SandboxPlugin.AnimBrowserNext.Model;
using HS2SandboxPlugin.AnimBrowserNext.Model.Capture;
using HS2SandboxPlugin.AnimBrowserNext.Model.Library;

namespace HS2SandboxPlugin.AnimBrowserNext.Ui
{
    /// <summary>Dev-job commands (unattended in-game checks, scripts/run-studio.ps1): state, views, one Smart Capture.</summary>
    public sealed partial class AnimBrowserWindow
    {
        private void RegisterDevCommands()
        {
            DevJob.Handlers["ab-reload"] = _ =>
            {
                C.ReloadCatalog();
                return C.Reloading ? "reload started" : "reload not started";
            };
            DevJob.Handlers["ab-preview"] = _ =>
                (C.CapturePreviewActive ? "active" : "inactive") + (C.CapturePreviewBusy ? " busy" : "") + " | " + C.CapturePreviewCaption +
                " | image " + (C.CapturePreviewImage != null ? C.CapturePreviewImage.width + "x" + C.CapturePreviewImage.height : "none");
            DevJob.Handlers["ab-dialog"] = arg =>
            {
                switch ((arg ?? "").Trim())
                {
                    case "settings": Dialogs.ShowSettings(); break;
                    case "tags": Dialogs.ShowTagCategories(); break;
                    case "capture": OpenSmartCapture(); break;
                    default: Dialogs.Close(); break;
                }
                return Dialogs.Open ? "open" : "closed";
            };
            DevJob.Handlers["ab-status"] = _ =>
            {
                C.RefreshCharacters();
                var tree = C.Library;
                int cards = C.Entries.Count(e => e.Card != null);
                return (C.Loading ? "LOADING " + C.LoadingText : C.LoadInfo) +
                       " | view " + C.Entries.Count + " tiles (" + cards + " cards) | top nodes " + (tree?.Root.Children.Count ?? 0) +
                       " | selected chars " + C.SelectedChars.Count + " | middle " + MiddleView + " | minimized " + Minimized +
                       " | capture " + (C.SmartCaptureActive ? "running " + C.SmartProgressText : C.LastSmartSummary != null ? "last: " + C.LastSmartSummary.Captured + " ok, " + C.LastSmartSummary.Failed + " failed " + string.Join("; ", C.LastSmartSummary.Lines.ToArray()) : "idle") +
                       (C.ImportNote != null ? " | import: " + C.ImportNote : "");
            };
            DevJob.Handlers["ab-middle"] = arg =>
            {
                switch (arg.ToLowerInvariant())
                {
                    case "organize": OpenOrganize(null, false); break;
                    case "capture": OpenSmartCapture(); break;
                    case "help": OpenHelp(); break;
                    case "review": ToggleReview(); break;
                    default: MiddleView = Middle.Gallery; break;
                }
                return MiddleView.ToString();
            };
            DevJob.Handlers["ab-minimize"] = arg =>
            {
                SetMinimized(arg != "off");
                return Minimized.ToString();
            };
            DevJob.Handlers["ab-tab"] = arg =>
            {
                int i = Array.FindIndex(InspectorTabs.Names, n => string.Equals(n, arg, StringComparison.OrdinalIgnoreCase));
                if (i < 0) return "unknown tab (" + string.Join(", ", InspectorTabs.Names) + ")";
                C.Options.InspectorTab = i;
                return InspectorTabs.Names[i];
            };
            // the first node whose view has a card with at most as many roles as selected characters
            DevJob.Handlers["ab-find-card"] = _ =>
            {
                var tree = C.Library;
                if (tree == null) return "not loaded";
                C.RefreshCharacters();
                foreach (var n in Walk(tree.Root))
                {
                    C.SelectNode(n);
                    var card = C.Entries.FirstOrDefault(e => e.Card != null && e.Card.Members.Count >= 2);
                    if (card.Card != null)
                    {
                        C.Selected.Clear();
                        C.Selected.Add(card.Key);
                        C.Anchor = card.Key;
                        return n.Name + " / " + C.NameOf(card) + " (" + card.Card.Members.Count + " members)";
                    }
                }
                return "no card";
            };
            DevJob.Handlers["ab-smart"] = _ =>
            {
                var scope = C.CaptureScope();
                var plan = C.PlanCapture(scope);
                C.StartSmartCapture(scope, new HashSet<CaptureClass> { CaptureClass.NoImage, CaptureClass.OldImage, CaptureClass.AutoCaptured });
                return scope.Count + " tiles, " + plan.Jobs.Count + " jobs, skipped: " + string.Join("; ", plan.Skipped.Select(s => s.Name + ": " + s.Reason).ToArray());
            };
            // "phases": the first card with several phases that the selected characters can play; a name: that tile;
            // else the first plain tile
            DevJob.Handlers["ab-select"] = arg =>
            {
                var tree = C.Library;
                if (tree == null) return "not loaded";
                C.RefreshCharacters();
                string want = (arg ?? "").Trim();
                bool phases = want == "phases";
                bool byName = want.Length > 0 && !phases;
                foreach (var n in Walk(tree.Root))
                {
                    C.SelectNode(n);
                    foreach (var e in C.Entries)
                    {
                        bool ok = byName ? C.NameOf(e).Equals(want, StringComparison.OrdinalIgnoreCase)
                            : phases
                            ? e.Card != null && RoleAssign.Phases(e.Card).Count > 1 && C.PlanCapture(new[] { e }).Jobs.Count == 1
                            : e.Card == null;
                        if (!ok) continue;
                        C.Selected.Clear();
                        C.Selected.Add(e.Key);
                        C.Anchor = e.Key;
                        return n.Name + " / " + C.NameOf(e) + (e.Card != null ? " (" + string.Join(",", RoleAssign.Phases(e.Card).Select(p => p.ToString()).ToArray()) + ")" : "");
                    }
                }
                return "none";
            };
            DevJob.Handlers["ab-sheet"] = _ =>
            {
                if (C.Anchor == null || C.EntryByKey(C.Anchor) is not { } e) return "nothing selected";
                string mp = ThumbPaths.SheetMetaPathFor(e), sp = ThumbPaths.SheetPathFor(e);
                if (!System.IO.File.Exists(mp)) return "no sheet for " + C.NameOf(e);
                return C.NameOf(e) + " | " + System.IO.File.ReadAllText(mp) + " | " + new System.IO.FileInfo(sp).Length / 1024 + " KB | " + sp;
            };
            DevJob.Handlers["ab-hover"] = arg =>
            {
                DevHoverKey = (arg ?? "").Trim() == "off" ? null : C.Anchor;
                return DevHoverKey ?? "off";
            };
            DevJob.Handlers["ab-apply"] = _ =>
            {
                if (C.Anchor == null || C.EntryByKey(C.Anchor) is not { } e) return "nothing selected";
                C.Apply(e);
                return C.NameOf(e);
            };
        }

        private static IEnumerable<LibraryNode> Walk(LibraryNode n)
        {
            foreach (var c in n.Children)
            {
                yield return c;
                foreach (var d in Walk(c)) yield return d;
            }
        }
    }
}
