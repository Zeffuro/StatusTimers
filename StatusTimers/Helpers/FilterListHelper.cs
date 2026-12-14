using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Interface.ImGuiNotification;
using System;
using System.Collections.Generic;
using GlobalServices = StatusTimers.Services.Services;

namespace StatusTimers.Helpers;

public static class FilterListHelper {
    public static void TryExportFilterListToClipboard(HashSet<uint> filterList)
    {
        var exportString = Util.SerializeFilterList(filterList);
        ImGui.SetClipboardText(exportString);
        Notification notification = new() {
            Content = "Filter list exported to clipboard.",
            Type = NotificationType.Success,
        };
        GlobalServices.NotificationManager.AddNotification(notification);
        GlobalServices.Logger.Info("Filter list exported to clipboard.");
    }

    public static void TryImportFilterListFromClipboard(HashSet<uint> filterList, Action onChanged)
    {
        if (!GlobalServices.KeyState[VirtualKey.SHIFT]) {
            return;
        }
        if (!TryReadFilterList(ImGui.GetClipboardText(), out var imported)) {
            GlobalServices.NotificationManager.AddNotification(new Notification {
                Content = "Clipboard data was invalid or could not be imported.",
                Type = NotificationType.Error,
            });
            GlobalServices.Logger.Warning("Clipboard is empty or invalid for import.");
            return;
        }

        filterList.Clear();
        filterList.UnionWith(imported);
        onChanged();
        GlobalServices.NotificationManager.AddNotification(new Notification {
            Content = $"Imported {imported.Count} filter IDs from clipboard.",
            Type = NotificationType.Success,
        });
        GlobalServices.Logger.Info($"Imported {imported.Count} filter IDs from clipboard.");
    }

    private static bool TryReadFilterList(string? clipboard, out HashSet<uint> imported) {
        imported = [];
        if (string.IsNullOrWhiteSpace(clipboard)) {
            return false;
        }

        string decoded;
        try {
            decoded = Util.DecompressFromBase64(clipboard);
        }
        catch {
            return false;
        }

        if (decoded.Length == 0) {
            return true;
        }

        foreach (var part in decoded.Split(',')) {
            if (!uint.TryParse(part, out var id)) {
                return false;
            }

            imported.Add(id);
        }

        return true;
    }
}
