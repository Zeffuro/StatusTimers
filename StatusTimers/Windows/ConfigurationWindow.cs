using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Core.Layout;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Config;
using StatusTimers.Enums;
using StatusTimers.Extensions;
using StatusTimers.Models;
using StatusTimers.Nodes.LayoutNodes;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Windows;

public class ConfigurationWindow : NativeAddon {
    private const string ProfilesTab = "Profiles";
    private const string AssignmentsTab = "Assignments";

    private static readonly Dictionary<bool, string> FilterModes = new() {
        { true, "Blacklist" },
        { false, "Whitelist" }
    };

    private readonly Dictionary<string, ScrollingNode<VerticalListNode>> _pages = new();
    private readonly Dictionary<string, float> _scrollPositions = new();
    private string _selectedTab = ProfilesTab;
    private readonly OverlayManager overlayManager;
    private readonly OverlayPreviewAddon _preview;
    private readonly Dictionary<NodeKind, CheckboxNode> _locks = [];
    private CancellationTokenSource? _filterEditorCancellation;
    private Task? _filterEditorTask;
    private bool _rebuildRequested;
    private bool _reopening;
    private bool _disposing;
    private bool _shown;

    public ConfigurationWindow(OverlayManager manager) {
        overlayManager = manager;
        _preview = new OverlayPreviewAddon(this, manager) {
            InternalName = "StatusTimersPreview",
            Title = "Preview",
            Size = new Vector2(388, 254)
        };
    }

    public void RequestRebuild() => _rebuildRequested = true;

    internal void StopPreview() => _preview.Stop();

    internal void CloseForSetup() {
        _reopening = false;
        _rebuildRequested = false;
        StopPreview();
        Close();
    }

    public void ToggleWindow() {
        if (_reopening) {
            _reopening = false;
            StopPreview();
            return;
        }
        Toggle();
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan) {
        _rebuildRequested = false;
        const float headerY = 7;
        var headerHeight = ContentStartPosition.Y - headerY;
        var start = new Vector2(ContentStartPosition.X, headerY);
        NativeUiBuilder.Create(ContentSize + new Vector2(0, headerHeight), start, builder => builder
            .HorizontalList(row => row
                .Spacer(30)
                .TextButton("Preview", _preview.TogglePreview, button => button.Width = 108),
                row => {
                    row.FitHeight = false;
                    row.Height = headerHeight;
                    row.Alignment = HorizontalListAnchor.Right;
                })
            .TabbedContent(BuildTabs, out var tabs, config => config.LayoutFill = LayoutFill.Both)
            .BuildAction(_ => tabs.SelectTab(_selectedTab))
        ).AttachNode(this);

        foreach ((string name, ScrollingNode<VerticalListNode> page) in _pages) {
            RestoreScroll(name, page);
        }
    }

    protected override void OnShow(AtkUnitBase* addon) => _shown = true;

    protected override void OnUpdate(AtkUnitBase* addon) {
        if (!_shown || _reopening || _disposing) {
            return;
        }

        if (!_rebuildRequested) {
            foreach (var (kind, checkbox) in _locks) {
                if (overlayManager.GetOverlay(kind) is { } overlay && checkbox.IsChecked != overlay.IsLocked) {
                    checkbox.SetValueSilent(overlay.IsLocked);
                }
            }
            return;
        }

        _rebuildRequested = false;
        foreach (var (name, page) in _pages) {
            _scrollPositions[name] = page.ScrollBarNode.ScrollPosition;
        }

        // Open dropdowns reparent their popups to the addon root.
        _reopening = true;
        ClosePopups();
        Close();
    }

    protected override void OnHide(AtkUnitBase* addon) {
        _shown = false;
        ClosePopups();
        if (!_reopening) {
            StopPreview();
        }
    }

    protected override void OnFinalize(AtkUnitBase* addon) {
        _shown = false;
        _locks.Clear();
        _pages.Clear();
        if (!_reopening) {
            _scrollPositions.Clear();
            return;
        }

        _ = GlobalServices.Framework.RunOnTick(() => {
            if (_reopening && !_disposing) {
                _reopening = false;
                Open();
            }
        }, delayTicks: 1);
    }

    private void BuildTabs(TabbedContentBuilder tabs) {
        AddTab(ProfilesTab, 6, content => content.AddNode(ProfileSettings.Create(overlayManager)));
        AddTab(AssignmentsTab, 6, content => content.AddNode(
            AssignmentSettings.Create(overlayManager, () => RefreshPage(_pages[AssignmentsTab]))));
        foreach (var kind in Enum.GetValues<NodeKind>()) {
            AddTab(kind.ToString(), 3, content => BuildOverlayPage(content, kind));
        }

        void AddTab(string name, float spacing, Action<NodeBuilder> buildPage) {
            tabs.AddTab(name, tab => {
                tab.Scrolling(content => {
                    var list = (VerticalListNode)content.Build();
                    list.StretchWidth = false;
                    list.ItemSpacing = spacing;
                    buildPage(content);
                }, out var page, scrolling => scrolling.ScrollSpeed = 50);
                _pages.Add(name, page);
                RefreshPage(page);
                RestoreScroll(name, page);
            }, onTabChanged: () => SelectTab(name));
        }
    }

    private void SelectTab(string name) {
        if (_selectedTab != name) {
            ClosePopups();
            _selectedTab = name;
        }
    }

    private void RestoreScroll(string tab, ScrollingNode<VerticalListNode> page) {
        if (page.Height > 0 && _scrollPositions.Remove(tab, out var scroll)) {
            page.ScrollBarNode.ScrollPosition = Math.Clamp(scroll, 0, page.ScrollBarNode.ScrollMaxPosition);
        }
    }

    private static void RefreshPage(ScrollingNode<VerticalListNode> page) {
        using var visibility = new LayoutVisibilityScope(page.ContentNode);
        page.ContentNode.UpdateLayout();
        page.UpdateLayout();
    }

    private void BuildOverlayPage(NodeBuilder content, NodeKind kind) {
        if (overlayManager.GetOverlay(kind) is not { } overlay) {
            return;
        }

        var config = overlay.OverlayConfig;
        overlay.IsVisible = config.Enabled;
        var width = ContentSize.X - 12;
        VerticalListNode settings = null!;

        void Refresh(Action change) {
            var page = _pages[kind.ToString()];
            using var visibility = new LayoutVisibilityScope(page.ContentNode);
            change();
            settings.UpdateLayout();
            page.ContentNode.UpdateLayout();
            page.ScrollBarNode.UpdateScrollParams();
        }

        content
            .AddNode(OverlayActions.Create(overlayManager, kind, width))
            .OverlayCheckbox("Enabled", config.Enabled, enabled => Refresh(() => {
                config.Enabled = enabled;
                overlay.IsVisible = enabled;
                if (!enabled) {
                    overlay.IsLocked = true;
                    overlay.Preview = PreviewMode.Live;
                }
                settings.IsVisible = enabled;
            }))
            .SettingsGroup(width, group => BuildOverlaySettings(group, overlay, kind, Refresh), out settings);
        settings.IsVisible = config.Enabled;
    }

    private void BuildOverlaySettings(NodeBuilder builder, StatusTimerOverlayNode<StatusKey> overlay, NodeKind kind,
        Action<Action> refresh) {
        var config = overlay.OverlayConfig;
        var defaults = new StatusTimerOverlayConfig(kind);
        builder.BuildVisualSettings(overlay, checkbox => _locks[kind] = checkbox);

        Part("background", config.Background, defaults.Background, nameof(config.Background));
        Part("icon", config.Icon, defaults.Icon, nameof(config.Icon));
        Part("status name", config.Name, defaults.Name, nameof(config.Name));
        Part("time remaining", config.Timer, defaults.Timer, nameof(config.Timer), list => list.BuildTimerFormat(config));
        Part("progressbar", config.Progress, defaults.Progress, nameof(config.Progress));

        if (kind == NodeKind.MultiDoT) {
            Part("enemy name", config.Actor, defaults.Actor, nameof(config.Actor));
            builder.OverlayCheckbox("Show enemy letter", config.ShowActorLetter, value => config.ShowActorLetter = value);
        }

        builder.BuildFunctionalSettings(config, kind)
            .BuildSortingSettings(config, kind);
        BuildFilterSettings(builder, overlay, refresh);

        void Part(string label, StatusTimerOverlayConfig.NodePartConfig part,
            StatusTimerOverlayConfig.NodePartConfig defaultPart, string property, Action<NodeBuilder>? extra = null) =>
            builder.BuildNodePart(label, part, defaultPart, overlayManager,
                () => config.Notify(property, updateNodes: true), refresh, extra);
    }

    private void BuildFilterSettings(NodeBuilder builder, StatusTimerOverlayNode<StatusKey> overlay, Action<Action> refresh) {
        var config = overlay.OverlayConfig;
        VerticalListNode? controls = null;
        TextButtonNode editButton = null!;

        builder
            .SectionHeading("Filter Settings")
            .Indent(section => section
                .SettingCheckbox("Enabled", config.FilterEnabled, enabled => refresh(() => {
                    if (!enabled) {
                        _filterEditorCancellation?.Cancel();
                    }
                    config.FilterEnabled = enabled;
                    controls?.IsVisible = enabled;
                    section.Build().UpdateLayout();
                }))
                .VerticalList(group => group
                    .ChoiceRow("Mode", FilterModes, config.FilterIsBlacklist, blacklist => {
                        _filterEditorCancellation?.Cancel();
                        config.FilterIsBlacklist = blacklist;
                    })
                    .SettingRow("Filter List", editor => editor
                        .TextButton(FilterButtonLabel(config), () => OpenFilterEditor(overlay, config, editButton), out editButton)),
                    out controls, group => {
                        group.FitContents = true;
                        group.Width = section.Build().Width;
                        group.ItemSpacing = 2;
                        group.LayoutFill = LayoutFill.Disabled;
                        group.IsVisible = config.FilterEnabled;
                    }));
    }

    private static string FilterButtonLabel(StatusTimerOverlayConfig config) => $"Edit List ({config.FilterList.Count})";

    private void OpenFilterEditor(StatusTimerOverlayNode<StatusKey> overlay, StatusTimerOverlayConfig config, TextButtonNode button) {
        if (_filterEditorCancellation != null || _disposing || !_shown || !config.FilterEnabled ||
            !ReferenceEquals(config, overlay.OverlayConfig) || !_pages.TryGetValue(_selectedTab, out var page)) {
            return;
        }

        var cancellation = new CancellationTokenSource();
        _filterEditorCancellation = cancellation;
        _filterEditorTask = EditFilterAsync(overlay, config, button, page, cancellation);
    }

    private async Task EditFilterAsync(StatusTimerOverlayNode<StatusKey> overlay, StatusTimerOverlayConfig config,
        TextButtonNode button, ScrollingNode<VerticalListNode> page, CancellationTokenSource cancellation) {
        try {
            var filter = await StatusFilterAddon.ShowAsync(config.FilterIsBlacklist, config.FilterList, cancellation.Token);
            await GlobalServices.Framework.RunSafely(() => {
                if (filter != null && !_disposing && ReferenceEquals(config, overlay.OverlayConfig) &&
                    !config.FilterList.SetEquals(filter)) {
                    config.FilterList = filter;
                    if (_shown && _pages.ContainsValue(page)) {
                        button.String = FilterButtonLabel(config);
                    }
                }
            });
        }
        catch (Exception exception) {
            GlobalServices.Logger.Error(exception, "Could not edit the filter list.");
        }
        finally {
            await GlobalServices.Framework.RunSafely(() => {
                _filterEditorCancellation = null;
                cancellation.Dispose();
            });
        }
    }

    internal void ClosePopups() {
        _filterEditorCancellation?.Cancel();
        overlayManager.CloseEditors();
        foreach (var page in _pages.Values) {
            CollapseDropdowns(page.ContentNode);
        }
    }

    internal static void CollapseDropdowns(NodeBase node) {
        if (node is ICollapsible collapsible && node is not CollapsingHeaderNode) {
            collapsible.Collapse(false);
        }
        if (node is ILayoutNode layout) {
            foreach (var child in layout.Nodes) {
                CollapseDropdowns(child);
            }
        }
    }

    public override async ValueTask DisposeAsync() {
        await GlobalServices.Framework.RunSafely(() => {
            _disposing = true;
            _reopening = false;
            ClosePopups();
        });
        if (_filterEditorTask != null) {
            await _filterEditorTask;
        }
        await _preview.DisposeAsync();
        await base.DisposeAsync();
    }

    private sealed class LayoutVisibilityScope : IDisposable {
        private const DrawFlags FullyClipped = (DrawFlags)0x40000;
        private readonly List<NodeBase> _clippedNodes = [];

        public LayoutVisibilityScope(NodeBase root) => Include(root);

        private void Include(NodeBase node) {
            if ((node.DrawFlags & FullyClipped) != 0) {
                _clippedNodes.Add(node);
                node.DrawFlags &= ~FullyClipped;
            }
            if (node is ILayoutNode layout) {
                foreach (var child in layout.Nodes) {
                    Include(child);
                }
            }
        }

        public void Dispose() {
            foreach (var node in _clippedNodes) {
                node.DrawFlags |= FullyClipped;
            }
        }
    }
}
