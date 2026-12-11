using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using StatusTimers.Helpers;
using System;
using System.Globalization;
using System.Numerics;

namespace StatusTimers.Nodes.FunctionalNodes;

internal sealed record FilterStatus(uint Id, string Name, uint IconId) {
    public string IdText { get; } = Id.ToString(CultureInfo.InvariantCulture);
}

internal sealed class StatusFilterRowNode : ListItemNode<FilterStatus>, IListItemNode {
    public static float ItemHeight => 32;

    private const float NameX = 34;
    private const float IdWidth = 48;
    private const float ActionWidth = 24;
    private const float Gap = 6;

    private readonly IconImageNode _icon;
    private readonly TextNode _name;
    private readonly TextNode _id;
    private readonly CircleButtonNode _action;
    private FilterStatus? _status;

    public StatusFilterRowNode() {
        DisableInteractions();

        _icon = new IconImageNode {
            Size = new Vector2(24, 28),
            Position = new Vector2(3, 2),
            FitTexture = true,
        };
        _icon.AttachNode(this);

        _name = new TextNode {
            X = NameX,
            Height = ItemHeight,
            FontSize = TextStyles.Defaults.FontSize,
            TextFlags = TextStyles.Defaults.Flags | TextFlags.Ellipsis,
            AlignmentType = AlignmentType.Left,
        };
        _name.AttachNode(this);

        _id = new TextNode {
            Size = new Vector2(IdWidth, ItemHeight),
            AlignmentType = AlignmentType.Right,
        };
        _id.AttachNode(this);

        _action = new CircleButtonNode {
            Size = new Vector2(ActionWidth),
            Y = 4,
            OnClick = () => OnStateChanged?.Invoke(this),
        };
        _action.AttachNode(this);
    }

    protected override void SetNodeData(FilterStatus status) {
        if (ReferenceEquals(status, _status)) {
            return;
        }

        if (_status == null) {
            var remove = ReferenceData is true;
            _action.Icon = remove ? CircleButtonIcon.CrossSmall : CircleButtonIcon.Add;
            _action.TextTooltip = remove ? "Remove status" : "Add status";
        }
        _status = status;

        _icon.IsVisible = status.IconId != 0;
        if (status.IconId != 0) {
            _icon.IconId = status.IconId;
        }

        _name.String = status.Name;
        _id.String = status.IdText;
    }

    protected override void OnSizeChanged() {
        base.OnSizeChanged();
        _action.X = Math.Max(NameX, Width - ActionWidth - 2);
        _id.X = Math.Max(NameX, _action.X - IdWidth - Gap);
        _name.Width = Math.Max(0, _id.X - NameX - Gap);
    }
}
