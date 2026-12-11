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
using System.Threading;
using System.Threading.Tasks;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Windows;

public class ConfigurationWindow(OverlayManager overlayManager) : NativeAddon {
    private const string ProfilesTab = "Profiles";
    private const string AssignmentsTab = "Assignments";

    private static readonly IReadOnlyDictionary<FilterMode, string> FilterModes = new Dictionary<FilterMode, string> {
        [FilterMode.Blacklist] = "Blacklist",
        [FilterMode.Whitelist] = "Whitelist",
    };

    private readonly Dictionary<string, ScrollingNode<VerticalListNode>> _pages = new();
    private readonly Dictionary<string, float> _scrollPositions = new();
    private string _selectedTab = ProfilesTab;
    private CancellationTokenSource? _filterEditorCancellation;
    private Task? _filterEditorTask;
    private bool _rebuildRequested;
    private bool _reopening;
    private bool _disposing;
    private bool _shown;

    public void RequestRebuild() => _rebuildRequested = true;

    public void ToggleWindow() {
        if (_reopening) {
            _reopening = false;
            EndPreview();
            return;
        }
        Toggle();
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan) {
        _rebuildRequested = false;
        NativeUiBuilder.Create(ContentSize, ContentStartPosition, builder => builder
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
            EndPreview();
        }
    }

    protected override void OnFinalize(AtkUnitBase* addon) {
        _shown = false;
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

    private void EndPreview() {
        foreach (var kind in Enum.GetValues<NodeKind>()) {
            if (overlayManager.GetOverlay(kind) is { } overlay) {
                overlay.IsPreviewEnabled = false;
                overlay.IsLocked = true;
            }
        }
    }

    private void BuildTabs(TabbedContentBuilder tabs) {
        AddTab(ProfilesTab, 6, (content, _) => content.AddNode(ProfileSettings.Create(overlayManager)));
        AddTab(AssignmentsTab, 6, (content, page) => content.AddNode(
            AssignmentSettings.Create(overlayManager, () => RefreshPage(page()))));
        foreach (var kind in Enum.GetValues<NodeKind>()) {
            AddTab(kind.ToString(), 3, (content, page) => BuildOverlayPage(content, kind, page));
        }

        void AddTab(string name, float spacing, Action<NodeBuilder, Func<ScrollingNode<VerticalListNode>>> buildPage) {
            tabs.AddTab(name, tab => {
                ScrollingNode<VerticalListNode> page = null!;
                tab.Scrolling(content => {
                    var list = (VerticalListNode)content.Build();
                    list.StretchWidth = false;
                    list.ItemSpacing = spacing;
                    buildPage(content, () => page);
                }, out page, scrolling => scrolling.ScrollSpeed = 50);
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

    private void BuildOverlayPage(NodeBuilder content, NodeKind kind, Func<ScrollingNode<VerticalListNode>> getPage) {
        if (overlayManager.GetOverlay(kind) is not { } overlay) {
            return;
        }

        var config = overlay.OverlayConfig;
        overlay.IsVisible = config.Enabled;
        var width = ContentSize.X - 12;
        VerticalListNode settings = null!;

        void Refresh(Action change) {
            var page = getPage();
            using var visibility = new LayoutVisibilityScope(page.ContentNode);
            change();
            settings.UpdateLayout();
            page.ContentNode.UpdateLayout();
            page.ScrollBarNode.UpdateScrollParams();
        }

        content
            .AddNode(OverlayActions.Create(overlayManager, kind, width))
            .AddNode(SettingsControls.OverlayCheckbox("Enabled", config.Enabled, enabled => Refresh(() => {
                config.Enabled = enabled;
                overlay.IsVisible = enabled;
                settings.IsVisible = enabled;
            })))
            .VerticalList(group => {
                var list = (VerticalListNode)group.Build();
                list.Width = width;
                list.StretchWidth = false;
                list.FitContents = true;
                list.LayoutFill = LayoutFill.Disabled;
                list.ItemSpacing = 3;
                list.IsVisible = config.Enabled;
                BuildOverlaySettings(group, overlay, kind, Refresh);
            }, out settings);
    }

    private void BuildOverlaySettings(NodeBuilder builder, StatusTimerOverlayNode<StatusKey> overlay, NodeKind kind,
        Action<Action> refresh) {
        var config = overlay.OverlayConfig;
        var defaults = new StatusTimerOverlayConfig(kind);
        VerticalListNode? timerFormat = null;

        builder.Spacer(10)
            .BuildVisualSettings(overlay)
            .BuildAction(Part("background", config.Background, defaults.Background, nameof(config.Background)))
            .BuildAction(Part("icon", config.Icon, defaults.Icon, nameof(config.Icon)))
            .BuildAction(Part("status name", config.Name, defaults.Name, nameof(config.Name)))
            .BuildAction(Part("time remaining", config.Timer, defaults.Timer, nameof(config.Timer), () =>
                timerFormat?.IsVisible = config.Timer.IsVisible))
            .BuildTimerFormat(config, out timerFormat)
            .BuildAction(Part("progressbar", config.Progress, defaults.Progress, nameof(config.Progress)));

        if (kind == NodeKind.MultiDoT) {
            builder.BuildAction(Part("enemy name", config.Actor, defaults.Actor, nameof(config.Actor)))
                .AddNode(SettingsControls.OverlayCheckbox("Show enemy letter", config.ShowActorLetter,
                    value => config.ShowActorLetter = value));
        }

        builder.Spacer(10)
            .BuildFunctionalSettings(config, kind)
            .BuildSortingSettings(config, kind)
            .BuildAction(content => BuildFilterSettings(content, overlay, refresh));

        Action<NodeBuilder> Part(string label, StatusTimerOverlayConfig.NodePartConfig part,
            StatusTimerOverlayConfig.NodePartConfig defaultPart, string property, Action? onVisibilityChanged = null) =>
            content => content.BuildNodePart(label, part, defaultPart, overlayManager,
                () => config.Notify(property, updateNodes: true), refresh, onVisibilityChanged);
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
                    .ChoiceRow("Mode", FilterModes, config.FilterIsBlacklist ? FilterMode.Blacklist : FilterMode.Whitelist,
                        value => {
                            _filterEditorCancellation?.Cancel();
                            config.FilterIsBlacklist = value == FilterMode.Blacklist;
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

    private static void CollapseDropdowns(NodeBase node) {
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
        await base.DisposeAsync();
    }

    private enum FilterMode {
        Blacklist,
        Whitelist,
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
