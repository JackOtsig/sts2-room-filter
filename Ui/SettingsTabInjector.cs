using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Localization.Fonts;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.CustomRun;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.addons.mega_text;
using Sts2Loc;

namespace Sts2RoomFilter.Ui;

/// <summary>
/// Adds a "Rooms" tab to the game's own Settings screen, built from the game's own nodes. Only for
/// players without SSMM, or with one from before checklists: the others have the list in SSMM.
///
/// WHY NO HARMONY: NSettingsTabManager is a Godot node, so we just watch SceneTree.NodeAdded and
/// act when one appears. Same approach ModConfig-STS2 uses.
///
/// Verified against decompiled v0.107.1:
///   * NSettingsTabManager holds `private readonly Dictionary&lt;NSettingsTab, NSettingsPanel&gt; _tabs`
///     and registers "General"/"Graphics"/"Sound"/"Input" + "%GeneralSettings" etc. in _Ready.
///   * SwitchTabTo(NSettingsTab) is PRIVATE but Godot-exposed, so we invoke it with Call().
///   * NSettingsPanel._Ready() does `Content = GetNode&lt;VBoxContainer&gt;("VBoxContainer")`, then
///     walks Content for "settings options" and wires every FocusNeighbor, ending with
///     `_firstControl = list.First()`.
///       -> That First() THROWS on an empty panel, and it is also free focus wiring for us.
///          So we must populate the duplicated panel BEFORE adding it to the tree.
///   * IsSettingsOption(c): `c is NButton b` -> returns b.IsEnabled; else true for
///     NPaginator/NTickbox/NButton/NDropdownPositioner/NSettingsSlider. NTickbox IS an NButton,
///     so our rows only get focus if their tickbox is enabled.
///   * NTickbox.IsTicked's SETTER touches _outline, which is resolved in its _Ready.
///       -> Set tick state only AFTER the node is in the tree, never before.
///
/// Everything is wrapped: a failure here must leave the stock Settings screen working.
/// </summary>
internal static class SettingsTabInjector
{
    private const string TabNodeName = "RoomFilterTab";
    private const string PanelNodeName = "RoomFilterSettings";

    /// <summary>
    /// The Custom Run screen's modifier tickbox: an NTickbox subclass with its own label and --
    /// critically -- no OnTick/OnUntick override, so toggling it writes nothing of its own.
    /// Value of NRunModifierTickbox.scenePath.
    /// </summary>
    private const string RowScenePath = "res://scenes/screens/custom_run/modifier_tickbox.tscn";

    /// <summary>Row heights, in pixels. Tuned for a one-line caption.</summary>
    private const int RowHeight = 34;
    private const int SubHeadingHeight = 34;
    private const int ActHeadingHeight = 44;

    /// <summary>The stock settings rows' label sizes: up to 28 px, never below 18 px when shrunk to fit.</summary>
    private const int MinFontSize = 18;
    private const int MaxFontSize = 28;

    private static bool _structureLogged;
    /// <summary>Suppresses the Toggled handler while we set initial tick states.</summary>
    private static bool _applyingInitialState;

    internal static void Install()
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
        {
            Main.Logger.Warn("Main loop is not a SceneTree; cannot add the settings tab.");
            return;
        }

        tree.NodeAdded += OnNodeAdded;
    }

    private static void OnNodeAdded(Node node)
    {
        // Asked here, not in Install: SSMM sets its level after every mod has loaded.
        if (node is not NSettingsTabManager manager || ModMenuPage.ShowsCheckboxes) return;

        // _tabs is populated in the manager's own _Ready, so wait for it.
        manager.Connect(
            Node.SignalName.Ready,
            Callable.From(() => TryInject(manager)),
            (uint)GodotObject.ConnectFlags.OneShot);
    }

    private static void TryInject(NSettingsTabManager manager)
    {
        try
        {
            Inject(manager);
        }
        catch (Exception ex)
        {
            Main.Logger.Error($"Could not add the Room Filter tab (stock settings are unaffected): {ex}");
        }
    }

    private static void Inject(NSettingsTabManager manager)
    {
        if (manager.GetNodeOrNull(TabNodeName) != null) return;   // already injected

        var tabsField = typeof(NSettingsTabManager)
            .GetField("_tabs", BindingFlags.Instance | BindingFlags.NonPublic);
        if (tabsField?.GetValue(manager) is not System.Collections.IDictionary tabs || tabs.Count == 0)
        {
            Main.Logger.Warn("NSettingsTabManager._tabs was missing or empty; cannot add the tab.");
            return;
        }

        // Pick a template pair, PREFERRING a panel with no NDropdownPositioner.
        // The General panel owns the language dropdown, and NDropdownPositioner keeps its
        // _dropdownNode OUTSIDE the panel (it only drives `_dropdownNode.GlobalPosition`), so
        // cloning that panel leaves a stray dropdown floating over our tab. Any other panel
        // (Graphics/Sound/Input) gives us the same theme without that baggage.
        NSettingsTab? templateTab = null;
        NSettingsPanel? templatePanel = null;
        foreach (System.Collections.DictionaryEntry entry in tabs)
        {
            if (entry.Key is not NSettingsTab t || entry.Value is not NSettingsPanel pnl) continue;

            // Skip tabs injected by mods (ours or a sibling mod's). The Modded Save Bootstrap
            // also adds a tab and loads BEFORE this mod, and its panel has no dropdown -- so
            // without this guard it would be picked as the template and its rows cloned in.
            if (IsModInjected(pnl.Name) || IsModInjected(t.Name)) continue;

            bool hasDropdown = FindDescendant<NDropdownPositioner>(pnl) != null;
            if (templateTab is null || !hasDropdown)
            {
                templateTab = t;
                templatePanel = pnl;
            }
            if (!hasDropdown) break;   // good enough; stop looking
        }

        if (templateTab is null || templatePanel is null)
        {
            Main.Logger.Warn("Could not find a template tab/panel to duplicate.");
            return;
        }

        LogStructureOnce(templatePanel);

        // --- build the panel OFF-TREE -------------------------------------------------
        // NSettingsPanel._Ready() ends with `_firstControl = list.First()` over its settings
        // options, so it THROWS on an empty panel -- and it also does all our focus wiring.
        // Both reasons to populate before AddChild.
        var panel = (NSettingsPanel)templatePanel.Duplicate();
        panel.Name = PanelNodeName;
        panel.UniqueNameInOwner = false;

        var content = panel.GetNodeOrNull<VBoxContainer>("VBoxContainer");
        if (content is null)
        {
            Main.Logger.Warn("Duplicated panel has no VBoxContainer; aborting tab injection.");
            panel.QueueFree();
            return;
        }

        // The duplicate carries copies of the stock rows (Fast Mode, Phobia Mode, ...). Those are
        // concrete setting widgets -- e.g. NFastModeTickbox.OnTick() writes
        // SaveManager.Instance.PrefsSave.FastMode and toasts -- so they must all go.
        foreach (var child in content.GetChildren().ToList())
        {
            content.RemoveChild(child);
            child.QueueFree();
        }

        var tickboxScene = GD.Load<PackedScene>(RowScenePath);
        if (tickboxScene is null)
        {
            Main.Logger.Warn($"Could not load {RowScenePath}; aborting tab injection.");
            panel.QueueFree();
            return;
        }

        // Heading/divider templates come from the ORIGINAL panel, which still has its rows.
        // (v0.2.1 bug: these were read from `content` AFTER it was cleared, so both were always
        // null and the log read "149 toggles across 0 headings".)
        var headingTemplate = FindDescendant<MegaRichTextLabel>(templatePanel);
        var dividerTemplate = FindDescendant<ColorRect>(templatePanel);
        if (headingTemplate is null)
            Main.Logger.Warn("No MegaRichTextLabel to clone for headings; sections will be unlabelled.");

        var pending = new List<(Control Node, string Text)>();                  // text set after _Ready
        var rows = new List<(string Id, NRunModifierTickbox Box)>();

        foreach (var entry in FilterConfig.BuildMenu())
        {
            switch (entry)
            {
                case FilterConfig.MenuHeading heading:
                {
                    // Act headings get a divider above them, matching the stock panel's own
                    // "<Setting>Divider : ColorRect" pattern.
                    if (heading.Level == 0 && dividerTemplate is not null && content.GetChildCount() > 0)
                        content.AddChild(dividerTemplate.Duplicate());

                    if (headingTemplate is null) break;
                    var label = (MegaRichTextLabel)headingTemplate.Duplicate();
                    label.Name = $"Heading{content.GetChildCount()}";
                    label.UniqueNameInOwner = false;

                    // A RichTextLabel collapses to ZERO height in a VBoxContainer unless it is
                    // told to size to its text, which would have made headings invisible even
                    // once they were created.
                    label.FitContent = true;
                    label.ScrollActive = false;
                    label.AutowrapMode = TextServer.AutowrapMode.Off;
                    label.MinFontSize = MinFontSize;
                    label.MaxFontSize = MaxFontSize;
                    label.CustomMinimumSize = new Vector2(
                        label.CustomMinimumSize.X,
                        heading.Level == 0 ? ActHeadingHeight : SubHeadingHeight);

                    content.AddChild(label);
                    // A label is not an NButton, so IsSettingsOption() rejects it and it is simply
                    // skipped when the panel wires focus neighbours. Headings cost no navigation.
                    pending.Add((label, heading.Level == 0
                        ? heading.Text
                        : "   " + (heading.Count > 0 ? L.F("{0} ({1})", heading.Text, heading.Count) : heading.Text)));
                    break;
                }

                case FilterConfig.MenuToggle toggle:
                {
                    var box = tickboxScene.Instantiate<NRunModifierTickbox>(PackedScene.GenEditState.Disabled);
                    // Modifier stays null on purpose: NRunModifierTickbox._Ready() guards on
                    // `if (Modifier != null)` before touching it, and leaves our label alone.
                    // The modifier tickbox is laid out for the Custom Run screen, where each row
                    // carries a multi-line description. Here the caption is one short line, so
                    // shrink it; 149 full-height rows is what made the scrollbar absurd.
                    box.CustomMinimumSize = new Vector2(box.CustomMinimumSize.X, RowHeight);

                    content.AddChild(box);
                    rows.Add((toggle.Id, box));
                    pending.Add((box, toggle.Label));
                    break;
                }
            }
        }

        if (rows.Count == 0)
        {
            Main.Logger.Warn("Built no rows; aborting so the panel's _Ready does not throw.");
            panel.QueueFree();
            return;
        }

        // --- tab ----------------------------------------------------------------------
        var tab = (NSettingsTab)templateTab.Duplicate();
        tab.Name = TabNodeName;
        tab.UniqueNameInOwner = false;
        SetTabLabel(tab, L.T("Rooms"));

        // --- attach (this runs every _Ready, which wires focus and resolves _outline) --
        templatePanel.GetParent().AddChild(panel);
        templateTab.GetParent().AddChild(tab);
        tabs.Add(tab, panel);

        tab.Connect(
            NClickableControl.SignalName.Released,
            Callable.From<NClickableControl>(_ => manager.Call("SwitchTabTo", tab)));

        // --- now that _Ready has run, state + signals are safe ------------------------
        // Group boxes by content id: NEOW and SUNKEN_STATUE appear under both Act 1 biomes, and
        // one id is one setting, so those duplicate tickboxes must move together.
        var boxesById = rows
            .GroupBy(r => r.Id, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(r => r.Box).ToList(), StringComparer.Ordinal);

        _applyingInitialState = true;
        try
        {
            // Only safe now: label nodes and NTickbox._outline are resolved in _Ready, and
            // NRunModifierTickbox._Ready() forces IsTicked = false at the very end.
            foreach (var (node, text) in pending)
            {
                if (node is NRunModifierTickbox box) SetRowLabel(box, text);
                else if (node is RichTextLabel label) label.Text = text;
            }

            _rows = rows;
            foreach (var (id, box) in rows)
            {
                box.IsTicked = !FilterConfig.IsDisabled(id);   // ticked == allowed to appear
                string captured = id;
                box.Toggled += tb => OnRowToggled(captured, tb, boxesById);
            }
        }
        finally
        {
            _applyingInitialState = false;
        }

        panel.Visible = false;
        try { tab.Deselect(); } catch { /* cosmetic only */ }

        Main.Logger.Info($"Added the Rooms tab: {rows.Count} toggles across " +
                         $"{pending.Count - rows.Count} headings; content height " +
                         $"{(int)content.GetMinimumSize().Y}px.");
    }

    /// <summary>Tabs added by this or another mod are never valid style templates.</summary>
    private static bool IsModInjected(string? name) =>
        name is not null && (name.StartsWith("RoomFilter", StringComparison.Ordinal)
                             || name.StartsWith("ModdedSave", StringComparison.Ordinal));

    private static IReadOnlyCollection<(string id, NRunModifierTickbox box)> _rows = [];

    /// <summary>Puts the ticks in line with the list after something else changed it.</summary>
    internal static void RefreshTicks()
    {
        _applyingInitialState = true;
        try
        {
            foreach (var (id, box) in _rows)
                if (GodotObject.IsInstanceValid(box)) box.IsTicked = !FilterConfig.IsDisabled(id);
        }
        finally { _applyingInitialState = false; }
    }

    private static void OnRowToggled(
        string contentId, NTickbox box, Dictionary<string, List<NRunModifierTickbox>> boxesById)
    {
        if (_applyingInitialState) return;
        try
        {
            // Ticked means "allowed", so disabled is the inverse.
            bool allowed = box.IsTicked;

            // RULE: every room type must keep at least one entry enabled, in every act.
            // Refuse the toggle rather than letting the player build a config that cannot
            // generate a run. Checked BEFORE anything is written or saved.
            if (!allowed)
            {
                var wouldBreak = PoolGuard.ViolationsIfDisabled(contentId, FilterConfig.IsDisabled);
                if (wouldBreak.Count > 0)
                {
                    _applyingInitialState = true;
                    try { box.IsTicked = true; }       // snap back; nothing was saved
                    finally { _applyingInitialState = false; }

                    foreach (var v in wouldBreak)
                        Main.Logger.Warn($"Refused: {v} At least one of every room type must stay enabled.");

                    MarkRefused(box, contentId);
                    return;
                }
            }

            FilterConfig.SetDisabled(contentId, !allowed);
            FilterConfig.Save();

            // Mirror onto any other tickbox for the same id (the dual-biome Act 1 entries),
            // suppressing their Toggled handlers so this does not recurse.
            if (boxesById.TryGetValue(contentId, out var siblings) && siblings.Count > 1)
            {
                _applyingInitialState = true;
                try
                {
                    foreach (var sibling in siblings)
                        if (sibling != box && sibling.IsTicked != allowed) sibling.IsTicked = allowed;
                }
                finally { _applyingInitialState = false; }
            }

            Main.Logger.Info($"{contentId} {(allowed ? "enabled" : "disabled")} " +
                             $"({FilterConfig.DisabledCount} disabled). Applies to your next run.");
        }
        catch (Exception ex)
        {
            Main.Logger.Error($"Could not record the toggle for {contentId}: {ex.Message}");
        }
    }

    /// <summary>
    /// Visible feedback for a refused toggle. The tick snapping back is the main signal; the
    /// tooltip explains why, since we have no safe localized string to toast with (the game's
    /// LocString resolution throws on keys we do not own).
    /// </summary>
    private static void MarkRefused(NTickbox box, string contentId)
    {
        box.TooltipText = L.F("{0} cannot be disabled: at least one of every room type must stay enabled in each act.",
                              FilterConfig.DisplayName(contentId));
        UseLocaleTooltipFont(box);
    }

    /// <summary>
    /// Godot's stock tooltip is a plain Label themed from its owner control, and the default theme
    /// font has no Chinese glyphs. Give the owner a theme that only sets the tooltip's size and font
    /// (every other theme lookup falls through to the game's theme), using the game's own locale font.
    /// </summary>
    private static void UseLocaleTooltipFont(Control control)
    {
        try
        {
            if (control.Theme is not null) return;
            var theme = new Theme();
            theme.SetFontSize("font_size", "TooltipLabel", MinFontSize);
            var font = FontManager.GetSubstituteFont(L.Lang, FontType.Regular);
            if (font is not null) theme.SetFont("font", "TooltipLabel", font);   // null: the default font covers the language
            control.Theme = theme;
        }
        catch { /* cosmetic */ }
    }

    /// <summary>
    /// Set the tickbox's own caption. NRunModifierTickbox holds a MegaRichTextLabel at the unique
    /// name "%Description" (resolved in its _Ready, so call this only after it is in the tree).
    /// MegaRichTextLabel is a RichTextLabel, NOT a Label -- searching for Label is what made every
    /// row read "Fast Mode" in v0.2.0.
    /// </summary>
    private static void SetRowLabel(NRunModifierTickbox box, string text)
    {
        var label = box.GetNodeOrNull<MegaRichTextLabel>("%Description")
                    ?? FindDescendant<RichTextLabel>(box) as RichTextLabel;
        if (label is not null) { label.Text = text; return; }

        box.TooltipText = text;
        Main.Logger.Warn($"No RichTextLabel found on the row for '{text}'; using a tooltip.");
    }

    private static void SetTabLabel(NSettingsTab tab, string text)
    {
        var field = typeof(NSettingsTab).GetField("_label", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(tab) is Label label) { label.Text = text; return; }
        foreach (var l in FindDescendants<Label>(tab)) { l.Text = text; return; }
        tab.TooltipText = text;
    }

    /// <summary>
    /// Dump the stock panel's node tree once. The .tscn layout is not in the decompiled assembly,
    /// so this is the only way to see what we are cloning.
    /// </summary>
    private static void LogStructureOnce(NSettingsPanel templatePanel)
    {
        if (_structureLogged) return;
        _structureLogged = true;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Stock settings panel structure (for row-template debugging):");
        Walk(templatePanel, 0);
        Main.Logger.Info(sb.ToString());

        void Walk(Node node, int depth)
        {
            if (depth > 4) return;
            sb.AppendLine($"  {new string(' ', depth * 2)}{node.Name} : {node.GetType().Name}");
            foreach (var child in node.GetChildren()) Walk(child, depth + 1);
        }
    }

    private static T? FindDescendant<T>(Node root) where T : Node
    {
        foreach (var child in root.GetChildren())
        {
            if (child is T hit) return hit;
            var deeper = FindDescendant<T>(child);
            if (deeper != null) return deeper;
        }
        return null;
    }

    private static IEnumerable<T> FindDescendants<T>(Node root) where T : Node
    {
        foreach (var child in root.GetChildren())
        {
            if (child is T hit) yield return hit;
            foreach (var deeper in FindDescendants<T>(child)) yield return deeper;
        }
    }
}
