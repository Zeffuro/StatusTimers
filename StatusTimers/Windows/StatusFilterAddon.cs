using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Controls.Builders;
using KamiToolKit.Controls.Modal;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.UI.Nodes.Layout;
using StatusTimers.Helpers;
using StatusTimers.Nodes.FunctionalNodes;
using StatusTimers.Nodes.LayoutNodes;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using GlobalServices = StatusTimers.Services.Services;
using LuminaStatus = Lumina.Excel.Sheets.Status;

namespace StatusTimers.Windows;

internal sealed class StatusFilterAddon : AbstractModalAddon<HashSet<uint>> {
    private const int MinimumSearchLength = 2;
    private const int MaxSearchResults = 50;

    private static readonly Lazy<Task<Dictionary<uint, FilterStatus>>> StatusIndex = new(() => Task.Run(() =>
        GlobalServices.DataManager.GetExcelSheet<LuminaStatus>()
            .Where(status => status.RowId != 0)
            .ToDictionary(status => status.RowId,
                status => new FilterStatus(status.RowId, status.Name.ToString(), status.Icon))));

    private readonly Dictionary<uint, FilterStatus> _statuses;
    private readonly HashSet<uint> _filter;
    private ListNode<FilterStatus, StatusFilterRowNode> _available = null!;
    private ListNode<FilterStatus, StatusFilterRowNode> _selected = null!;
    private string _search = string.Empty;
    private bool _refreshAvailable = true;
    private bool _refreshSelected = true;
    private bool _resetSearchScroll;

    private StatusFilterAddon(bool blacklist, HashSet<uint> filter, Dictionary<uint, FilterStatus> statuses) {
        InternalName = "StatusTimerFilterList";
        Title = blacklist ? "Blacklist" : "Whitelist";
        Size = new Vector2(720, 472);
        DepthLayer = 6;
        RememberClosePosition = false;
        _filter = filter;
        _statuses = statuses;
    }

    public static async Task<HashSet<uint>?> ShowAsync(bool blacklist, IEnumerable<uint> filter, CancellationToken cancellationToken) {
        var draft = new HashSet<uint>(filter);
        try {
            var statuses = await StatusIndex.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
            return await new StatusFilterAddon(blacklist, draft, statuses).ShowModalAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
            return null;
        }
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan) {
        NativeUiBuilder.Create(ContentSize, ContentStartPosition, builder => builder
            .Spacer(4)
            .SettingsRow([0.48f, 0.04f, 0.48f], 30,
                search => search
                    .Search(text => SetSearch(text.ToString()), out var inputNode, configure: input => {
                        input.PlaceholderString = "Search by name or ID";
                    })
                    .BuildAction(_ => inputNode.TextLimitsNode.Scale = Vector2.Zero),
                _ => { },
                filter => filter.HorizontalList(toolbar => toolbar
                    .SettingLabel("Filter List", out var label)
                    .BuildAction(_ => {
                        label.LayoutFill = LayoutFill.Horizontal;
                        label.Height = 30;
                    })
                    .ClipboardButton("upload.png", "Export Filter List",
                        () => FilterListHelper.TryExportFilterListToClipboard(_filter))
                    .Spacer(4)
                    .ClipboardButton("download.png", "Import Filter List (hold Shift)", ImportFilter), toolbar => {
                        toolbar.Height = 30;
                        toolbar.FitHeight = false;
                    }))
            .Spacer(6)
            .SettingsRow([0.48f, 0.04f, 0.48f], 320,
                available => available.List([],
                    (_, status) => ChangeFilter(status.Id, add: true), out _available,
                    list => ConfigureList(list, remove: false)),
                _ => { },
                selected => selected.List([],
                    (_, status) => ChangeFilter(status.Id, add: false), out _selected,
                    list => ConfigureList(list, remove: true)))
            .Spacer(8)
            .Separator()
            .Spacer(6)
            .SettingsRow([0.30f, 0.19f, 0.02f, 0.19f, 0.30f],
                _ => { },
                confirm => confirm.TextButton("Confirm", () => Complete(new HashSet<uint>(_filter))),
                _ => { },
                cancel => cancel.TextButton("Cancel", () => Complete(null)),
                _ => { })
            .Spacer(10))
            .AttachNode(this);

        RefreshAvailable();
        RefreshSelected();
    }

    protected override unsafe void OnUpdate(AtkUnitBase* addon) {
        if (!_refreshAvailable && !_refreshSelected) {
            return;
        }
        if (_refreshAvailable) {
            RefreshAvailable();
        }
        if (_refreshSelected) {
            RefreshSelected();
        }
        addon->UpdateCollisionNodeList(false);
    }

    private static void ConfigureList(IListNode<FilterStatus, StatusFilterRowNode> list, bool remove) {
        list.NodeReferenceData = remove;
        list.EnableSelection = false;
        list.SelectOnNavigation = false;
        list.AutoResetScroll = false;
        list.PlaceholderStringTextId = 0;
        list.PlaceholderString = remove ? "No statuses in the filter" : "No results found";
    }

    private void SetSearch(string search) {
        search = search.Trim();
        if (_search == search) {
            return;
        }
        _search = search;
        _resetSearchScroll = true;
        _refreshAvailable = true;
    }

    private void ImportFilter() =>
        FilterListHelper.TryImportFilterListFromClipboard(_filter, RefreshFilter);

    private void ChangeFilter(uint id, bool add) {
        if (add ? _filter.Add(id) : _filter.Remove(id)) {
            RefreshFilter();
        }
    }

    private void RefreshFilter() {
        _refreshAvailable = true;
        _refreshSelected = true;
    }

    private void RefreshAvailable() {
        _refreshAvailable = false;
        var available = new List<FilterStatus>(MaxSearchResults);
        var exact = uint.TryParse(_search, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : 0;
        if (_statuses.TryGetValue(exact, out var match) && !_filter.Contains(exact)) {
            available.Add(match);
        }

        if (_search.Length >= MinimumSearchLength) {
            available.AddRange(_statuses.Values
                .Where(status => status.Id != exact && !_filter.Contains(status.Id) &&
                    (status.Name.Contains(_search, StringComparison.OrdinalIgnoreCase) ||
                     status.IdText.Contains(_search, StringComparison.Ordinal)))
                .Take(MaxSearchResults - available.Count));
        }

        _available.PlaceholderString = _search.Length < MinimumSearchLength
            ? "Type at least two characters"
            : "No results found";
        SetListOptions(_available, available);
        if (_resetSearchScroll) {
            _resetSearchScroll = false;
            _available.ResetScroll();
        }
    }

    private void RefreshSelected() {
        _refreshSelected = false;
        SetListOptions(_selected, _filter.Order().Select(id => _statuses.TryGetValue(id, out var status)
            ? status
            : new FilterStatus(id, "Unknown status", 0)).ToList());
    }

    private static void SetListOptions(ListNode<FilterStatus, StatusFilterRowNode> list, List<FilterStatus> options) {
        list.Options = options;
        var rowWidth = Math.Max(0, list.Width - list.ScrollBarNode.Width - 8);
        foreach (var row in list.OptionNodes) {
            if (row.Width != rowWidth) {
                row.Width = rowWidth;
            }
        }
    }
}
