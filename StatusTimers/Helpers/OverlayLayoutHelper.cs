using StatusTimers.Config;
using StatusTimers.Enums;
using System;
using System.Linq;
using System.Numerics;

namespace StatusTimers.Helpers;

public static class OverlayLayoutHelper {
    public static Vector2 CalculateOverlaySize(StatusTimerOverlayConfig config) {

        float totalWidth;
        float totalHeight;

        int maxItems = config.MaxStatuses;
        int itemsPerLine = Math.Min(config.ItemsPerLine, maxItems);

        if (config.FillRowsFirst) {
            int numRows = (int)Math.Ceiling(maxItems / (double)itemsPerLine);

            int itemsInLastRow = maxItems % itemsPerLine;
            if (itemsInLastRow == 0 && maxItems > 0) {
                itemsInLastRow = itemsPerLine;
            }

            float widestRowWidth = Math.Max(
                itemsPerLine * config.RowWidth + (itemsPerLine - 1) * config.StatusHorizontalPadding,
                itemsInLastRow * config.RowWidth + Math.Max(0, (itemsInLastRow - 1)) * config.StatusHorizontalPadding
            );

            float allRowsHeight = numRows * config.RowHeight +
                                  (numRows - 1) * config.StatusVerticalPadding;

            totalWidth = widestRowWidth;
            totalHeight = allRowsHeight;
        }
        else {
            int numCols = (int)Math.Ceiling(maxItems / (double)itemsPerLine);

            int itemsInLastCol = maxItems % itemsPerLine;
            if (itemsInLastCol == 0 && maxItems > 0) {
                itemsInLastCol = itemsPerLine;
            }

            float tallestColHeight = Math.Max(
                itemsPerLine * config.RowHeight + (itemsPerLine - 1) * config.StatusVerticalPadding,
                itemsInLastCol * config.RowHeight + Math.Max(0, (itemsInLastCol - 1)) * config.StatusVerticalPadding
            );

            float allColsWidth = numCols * config.RowWidth +
                                 (numCols - 1) * config.StatusHorizontalPadding;

            totalWidth = allColsWidth;
            totalHeight = tallestColHeight;
        }

        return new Vector2(Math.Max(0, totalWidth), Math.Max(0, totalHeight));
    }

    internal static void PlaceOverlays(OverlaySetup setup, Vector2 screen) {
        const float spacing = 24;
        var overlays = new[] { NodeKind.Combined, NodeKind.Buffs, NodeKind.Debuffs, NodeKind.MultiDoT }
            .Select(kind => setup.Overlays[kind])
            .Where(config => config.Enabled)
            .Select(config => (Config: config, Size: CalculateOverlaySize(config) * (config.ScaleInt * 0.01f)))
            .ToArray();
        if (overlays.Length == 0) {
            return;
        }

        var origin = setup.Overlays[NodeKind.Combined].Position;
        if (origin == Vector2.Zero) {
            origin = new Vector2(40, 100);
        }

        var width = overlays.Sum(overlay => overlay.Size.X) + spacing * (overlays.Length - 1);
        var height = overlays.Max(overlay => overlay.Size.Y);
        if (width > screen.X) {
            for (var i = 0; i < overlays.Length; i++) {
                var (config, size) = overlays[i];
                var limit = Vector2.Max(Vector2.Zero, screen - size);
                var bottom = i >= 2 || (i == 1 && overlays.Length == 2);
                config.Position = new Vector2(i % 2 == 0 ? 0 : limit.X, bottom ? limit.Y : 0);
            }
            return;
        }

        origin = Vector2.Clamp(origin, Vector2.Zero, Vector2.Max(Vector2.Zero, screen - new Vector2(width, height)));
        var offset = 0f;
        foreach (var overlay in overlays) {
            overlay.Config.Position = origin + new Vector2(offset, 0);
            offset += overlay.Size.X + spacing;
        }
    }
}
