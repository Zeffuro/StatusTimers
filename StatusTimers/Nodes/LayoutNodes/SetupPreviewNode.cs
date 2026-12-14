using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Layout;
using KamiToolKit.UI.Nodes;
using StatusTimers.Config;
using StatusTimers.Enums;
using StatusTimers.Helpers;
using StatusTimers.Models;
using StatusTimers.Windows;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace StatusTimers.Nodes.LayoutNodes;

internal sealed class SetupPreviewNode : ResNode, ILayoutFiller {
    private const float GroupGap = 8;
    private readonly List<(TextNode Label, HybridDirectionalFlexNode Sample)> _groups = [];
    private readonly List<(StatusTimerNode<StatusKey> Timer, float Start)> _timers = [];
    private readonly Stopwatch _clock = new();
    private ResNode? _content;
    private long _nextTick;

    public LayoutFill LayoutFill { get; set; } = LayoutFill.Vertical;

    public void Clear() {
        _groups.Clear();
        _timers.Clear();
        _content?.Dispose();
        _content = null;
    }

    public void Show(OverlaySetup draft) {
        Clear();
        _content = new ResNode { Size = Size };
        _content.AttachNode(this);

        var labelWidth = MathF.Round(Width * SettingsBuilderExtensions.LabelRatio);
        AddGroup(NodeKind.Combined, DummyStatusTemplate.Embolden.Create(15), DummyStatusTemplate.VulnerabilityUp.Create(12, false));
        AddGroup(NodeKind.Buffs, DummyStatusTemplate.Embolden.Create(15));
        AddGroup(NodeKind.Debuffs, DummyStatusTemplate.VulnerabilityUp.Create(12, false));
        AddGroup(NodeKind.MultiDoT, DummyStatusTemplate.CausticBite.Create(25, actorName: "Striking Dummy"));

        FitSamples(draft.Overlays[NodeKind.Combined].ScaleInt);
        _clock.Restart();
        _nextTick = 100;

        void AddGroup(NodeKind kind, params StatusInfo[] samples) {
            var config = draft.Overlays[kind];
            if (!config.Enabled) {
                return;
            }

            config.MaxStatuses = samples.Length;
            config.AllowTargetActor = false;
            config.ShowActorLetter = false;
            var label = new TextNode {
                String = kind.ToString(),
                FontSize = TextStyles.Defaults.FontSize,
                Size = new Vector2(labelWidth, SettingsBuilderExtensions.RowHeight)
            };
            label.AttachNode(_content);
            var group = new HybridDirectionalFlexNode { X = labelWidth };
            group.AttachNode(_content);
            group.ApplySettings(config, OverlayLayoutHelper.CalculateOverlaySize(config));
            _groups.Add((label, group));
            foreach (var sample in samples) {
                var timer = new StatusTimerNode<StatusKey>(() => config) {
                    Kind = kind,
                    Size = new Vector2(config.RowWidth, config.RowHeight)
                };
                group.AddNode(timer);
                timer.ActivateStatus(sample);
                _timers.Add((timer, sample.RemainingSeconds));
            }
        }
    }

    public void FitSamples(int percent) {
        if (_groups.Count == 0) {
            return;
        }

        var scale = percent / 100f;
        var totalHeight = 0f;
        foreach (var (_, sample) in _groups) {
            scale = Math.Min(scale, (Width - sample.X) / sample.Width);
            totalHeight += sample.Height;
        }

        var availableHeight = Height - GroupGap * (_groups.Count - 1);
        scale = Math.Min(scale, availableHeight / totalHeight);

        var y = (availableHeight - totalHeight * scale) / 2;
        foreach (var (label, sample) in _groups) {
            var height = sample.Height * scale;
            sample.Scale = new Vector2(scale);
            sample.Y = MathF.Round(y);
            label.Y = MathF.Round(y + (height - label.Height) / 2);
            y += height + GroupGap;
        }
    }

    public void Tick() {
        var elapsed = _clock.ElapsedMilliseconds;
        if (elapsed < _nextTick) {
            return;
        }
        _nextTick = elapsed + 100;
        var seconds = elapsed / 1000f;
        foreach (var (timer, start) in _timers) {
            var sample = timer.StatusInfo;
            var remaining = start - seconds % sample.MaxSeconds;
            sample.RemainingSeconds = remaining > 0 ? remaining : remaining + sample.MaxSeconds;
            timer.UpdateValues();
        }
    }
}
