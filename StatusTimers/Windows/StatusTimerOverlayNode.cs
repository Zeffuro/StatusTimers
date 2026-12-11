using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Overlays.UiOverlay;
using Newtonsoft.Json;
using StatusTimers.Config;
using StatusTimers.Enums;
using StatusTimers.Helpers;
using StatusTimers.Logic;
using StatusTimers.Models;
using StatusTimers.Nodes.LayoutNodes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using GlobalServices = StatusTimers.Services.Services;
using Util = StatusTimers.Helpers.Util;

namespace StatusTimers.Windows;

[JsonObject(MemberSerialization.OptIn)]
public class StatusTimerOverlayNode<TKey> : OverlayNode where TKey : notnull {
    public override OverlayLayer OverlayLayer => OverlayLayer.BehindUserInterface;

    private readonly NodeKind _nodeKind;
    private readonly ResNode _rootContainer;
    private readonly HybridDirectionalFlexNode _statusContainer;
    private readonly Dictionary<StatusKey, StatusTimerNode<TKey>> _activeStatusNodes = new();
    private readonly List<StatusTimerNode<TKey>> _allStatusNodes = [];
    private readonly Queue<StatusTimerNode<TKey>> _inactiveStatusNodes = new();
    private readonly HashSet<StatusKey> _currentKeys = [];
    private readonly List<StatusTimerNode<TKey>> _nodesToAttach = [];

    private readonly Comparison<NodeBase> _layoutComparison;
    private Comparison<StatusTimerNode<TKey>> _statusComparison = null!;

    private bool _isInitialized;
    private bool _isDisposed;
    private bool _isLocked = true;
    private bool _suppressConfigEvents;

    private Func<IReadOnlyList<StatusInfo>>? _statusProvider;

    private StatusTimerNode<TKey>.StatusNodeActionHandler? _nodeActionHandler;

    [JsonProperty]
    public StatusTimerOverlayConfig OverlayConfig {
        get;
        private set;
    }

    public Vector2 CalculatedOverlaySize { get; private set; }

    public bool IsLocked {
        get => _isLocked;
        set => _isLocked = value;
    }

    public bool IsPreviewEnabled {
        get;
        set {
            if (field == value) {
                return;
            }

            field = value;
        }
    }

    public StatusTimerOverlayNode(NodeKind nodeKind) {
        _nodeKind = nodeKind;
        _layoutComparison = CompareForLayout;
        OverlayConfig = new StatusTimerOverlayConfig(nodeKind);
        OverlayConfigRegistry.Register(nodeKind, OverlayConfig);
        OverlayConfig.OnPropertyChanged += HandleConfigPropertyChanged;

        _rootContainer = new ResNode {
            IsVisible = true
        };
        _rootContainer.AttachNode(this);

        _statusContainer = new HybridDirectionalFlexNode {
            IsVisible = true
        };
        _statusContainer.AttachNode(_rootContainer);

        OnMoveComplete = _ => SaveConfig();
    }

    public void Initialize() {
        if (_isInitialized) {
            return;
        }

        _suppressConfigEvents = true;
        LoadConfig();
        _suppressConfigEvents = false;

        ApplyLayoutSettings();
        ApplySortSettings();
        Scale = new Vector2(OverlayConfig.ScaleInt * 0.01f);
        Util.ApplyConfigProps(OverlayConfig, this);

        _isInitialized = true;
    }

    protected override void OnUpdate() {
        Initialize();
        if (EnableMoving == _isLocked) {
            EnableMoving = !_isLocked;
        }

        if (_statusProvider != null) {
            UpdateStatuses(_statusProvider());
        }
        else {
            _statusContainer.UpdateLayout();
        }
    }

    public void SetNodeActionHandler(StatusTimerNode<TKey>.StatusNodeActionHandler? handler) {
        var previousHandler = _nodeActionHandler;
        _nodeActionHandler = handler;
        foreach (var node in _allStatusNodes) {
            if (previousHandler != null) {
                node.OnStatusNodeActionTriggered -= previousHandler;
            }
            if (handler != null) {
                node.OnStatusNodeActionTriggered += handler;
            }
        }
    }

    public void SetStatusProvider(Func<IReadOnlyList<StatusInfo>> provider) {
        _statusProvider = provider;
    }

    public void UpdateStatuses(IReadOnlyList<StatusInfo> statuses) {
        Initialize();

        var nodesChanged = ReconcileStatusNodes(statuses);
        var orderChanged = SortStatusNodes();

        if (nodesChanged && !orderChanged) {
            _statusContainer.UpdateLayout();
        }
    }

    public void UpdateAllNodesDisplay(string changedProperty) {
        foreach (var node in _allStatusNodes) {
            node.ApplyOverlayConfig(changedProperty);
        }
    }

    private bool ReconcileStatusNodes(IReadOnlyList<StatusInfo> statuses) {
        var anythingChanged = false;
        _currentKeys.Clear();
        foreach (var status in statuses) {
            _currentKeys.Add(status.Key);
        }

        foreach (var (key, node) in _activeStatusNodes) {
            if (_currentKeys.Contains(key)) {
                continue;
            }

            node.ClearStatus();
            _activeStatusNodes.Remove(key);
            _inactiveStatusNodes.Enqueue(node);
            anythingChanged = true;
        }

        try {
            foreach (var status in statuses) {
                var key = status.Key;
                if (_activeStatusNodes.TryGetValue(key, out var node)) {
                    node.ActivateStatus(status);
                    continue;
                }

                node = AcquireStatusNode(status);
                _activeStatusNodes[key] = node;
                anythingChanged = true;
            }
        }
        finally {
            if (_nodesToAttach.Count != 0) {
                try {
                    _statusContainer.AddNode(_nodesToAttach);
                }
                finally {
                    _nodesToAttach.Clear();
                }
            }
        }

        return anythingChanged;
    }

    private StatusTimerNode<TKey> AcquireStatusNode(StatusInfo status) {
        if (_inactiveStatusNodes.TryPeek(out var pooledNode)) {
            try {
                pooledNode.ActivateStatus(status);
            }
            catch {
                pooledNode.ClearStatus();
                throw;
            }
            _inactiveStatusNodes.Dequeue();
            return pooledNode;
        }

        var node = CreateStatusNode(status);
        _allStatusNodes.Add(node);
        _nodesToAttach.Add(node);
        return node;
    }

    private StatusTimerNode<TKey> CreateStatusNode(StatusInfo info) {
        var node = new StatusTimerNode<TKey>(() => OverlayConfig);
        try {
            node.Width = OverlayConfig.RowWidth;
            node.Height = OverlayConfig.RowHeight;
            node.Kind = _nodeKind;
            node.ActivateStatus(info);
            if (_nodeActionHandler != null) {
                node.OnStatusNodeActionTriggered += _nodeActionHandler;
            }
            return node;
        }
        catch {
            node.Dispose();
            throw;
        }
    }

    private void ApplySortSettings() {
        _statusComparison = StatusSorter.GetNodeComparison<TKey>(
            OverlayConfig.PrimarySort,
            OverlayConfig.PrimarySortOrder,
            OverlayConfig.SecondarySort,
            OverlayConfig.SecondarySortOrder,
            OverlayConfig.TertiarySort,
            OverlayConfig.TertiarySortOrder);
    }

    private int CompareForLayout(NodeBase a, NodeBase b) {
        if (a.IsVisible != b.IsVisible) {
            return a.IsVisible ? -1 : 1;
        }

        return a.IsVisible ? _statusComparison((StatusTimerNode<TKey>)a, (StatusTimerNode<TKey>)b) : 0;
    }

    private bool SortStatusNodes() {
        var nodes = _statusContainer.Nodes;
        for (var index = 1; index < nodes.Count; index++) {
            if (_layoutComparison(nodes[index - 1], nodes[index]) > 0) {
                _statusContainer.ReorderNodes(_layoutComparison);
                return true;
            }
        }

        return false;
    }

    private void HandleConfigPropertyChanged(string propertyName, bool updateNodes) {
        if (_suppressConfigEvents) {
            return;
        }

        GlobalServices.Framework.RunOnFrameworkThread(() => {
            if (_isDisposed) {
                return;
            }

            if (propertyName == nameof(StatusTimerOverlayConfig.ScaleInt)) {
                Scale = new Vector2(OverlayConfig.ScaleInt * 0.01f);
            }

            if (propertyName == nameof(StatusTimerOverlayConfig.Enabled) ||
                propertyName == nameof(StatusTimerOverlayConfig.Position)) {
                Util.ApplyConfigProps(OverlayConfig, this);
            }

            if (propertyName is nameof(StatusTimerOverlayConfig.RowWidth) or
                nameof(StatusTimerOverlayConfig.RowHeight) or
                nameof(StatusTimerOverlayConfig.ItemsPerLine) or
                nameof(StatusTimerOverlayConfig.MaxStatuses) or
                nameof(StatusTimerOverlayConfig.StatusHorizontalPadding) or
                nameof(StatusTimerOverlayConfig.StatusVerticalPadding) or
                nameof(StatusTimerOverlayConfig.GrowDirection) or
                nameof(StatusTimerOverlayConfig.FillRowsFirst)) {
                ApplyLayoutSettings();
            }

            if (propertyName is nameof(StatusTimerOverlayConfig.PrimarySort) or
                nameof(StatusTimerOverlayConfig.PrimarySortOrder) or
                nameof(StatusTimerOverlayConfig.SecondarySort) or
                nameof(StatusTimerOverlayConfig.SecondarySortOrder) or
                nameof(StatusTimerOverlayConfig.TertiarySort) or
                nameof(StatusTimerOverlayConfig.TertiarySortOrder)) {
                ApplySortSettings();
            }

            if (updateNodes) {
                UpdateAllNodesDisplay(propertyName);
            }

            SaveConfig();
        });
    }

    private void ApplyLayoutSettings() {
        CalculatedOverlaySize = OverlayLayoutHelper.CalculateOverlaySize(OverlayConfig);

        _rootContainer.Size = CalculatedOverlaySize;
        Size = CalculatedOverlaySize;

        foreach (var node in _allStatusNodes) {
            node.Size = new Vector2(OverlayConfig.RowWidth, OverlayConfig.RowHeight);
        }
        _statusContainer.ApplySettings(OverlayConfig, CalculatedOverlaySize);
    }

    private void LoadConfig() {
        string configPath = Path.Combine(
            GlobalServices.PluginInterface.GetPluginConfigDirectory(),
            $"{_nodeKind}.json");

        if (!File.Exists(configPath)) {
            return;
        }

        try {
            string json = File.ReadAllText(configPath);
            if (!ConfigTransfer.TryImportOverlay(json, _nodeKind, out var loaded, out var error)) {
                GlobalServices.Logger.Error($"Failed to load overlay '{_nodeKind}': {error}");
                return;
            }

            OverlayConfig.OnPropertyChanged -= HandleConfigPropertyChanged;
            OverlayConfig = loaded!;
            OverlayConfig.OnPropertyChanged += HandleConfigPropertyChanged;
            OverlayConfigRegistry.Register(_nodeKind, OverlayConfig);

            Util.ApplyConfigProps(OverlayConfig, this);
        }
        catch (Exception ex) {
            GlobalServices.Logger.Error($"Failed to load overlay '{_nodeKind}': {ex.Message}");
        }
    }

    private void SaveConfig() {
        if (!_isInitialized) {
            return;
        }

        string configPath = Path.Combine(
            GlobalServices.PluginInterface.GetPluginConfigDirectory(),
            $"{_nodeKind}.json");

        try {
            Util.SaveOverlayProps(OverlayConfig, this);
            string json = JsonConvert.SerializeObject(OverlayConfig, Formatting.Indented);
            File.WriteAllText(configPath, json);
            GlobalServices.Logger.Verbose($"Saved overlay '{_nodeKind}' to {configPath}");
        }
        catch (Exception ex) {
            GlobalServices.Logger.Error($"Failed to save overlay '{_nodeKind}': {ex.Message}");
        }
    }

    internal void SaveConfiguration() => SaveConfig();

    internal void ReplaceConfiguration(StatusTimerOverlayConfig config) {
        _statusContainer.Clear();
        _activeStatusNodes.Clear();
        _allStatusNodes.Clear();
        _inactiveStatusNodes.Clear();
        OverlayConfig.OnPropertyChanged -= HandleConfigPropertyChanged;
        OverlayConfig = config;
        OverlayConfig.OnPropertyChanged += HandleConfigPropertyChanged;
        OverlayConfigRegistry.Register(_nodeKind, OverlayConfig);
        IsPreviewEnabled = false;
        IsLocked = true;
        ApplyLayoutSettings();
        ApplySortSettings();
        Scale = new Vector2(OverlayConfig.ScaleInt * 0.01f);
        Util.ApplyConfigProps(OverlayConfig, this);
    }

    protected override void Dispose(bool isNativeDestructor) {
        if (_isDisposed) {
            return;
        }

        _isDisposed = true;

        OverlayConfig.OnPropertyChanged -= HandleConfigPropertyChanged;
        SetNodeActionHandler(null);
        _statusProvider = null;

        base.Dispose(isNativeDestructor);

        _activeStatusNodes.Clear();
        _allStatusNodes.Clear();
        _inactiveStatusNodes.Clear();
    }
}
