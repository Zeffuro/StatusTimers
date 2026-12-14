using Dalamud.Game.ClientState.Conditions;
using StatusTimers.Config;
using StatusTimers.Enums;
using StatusTimers.Interfaces;
using StatusTimers.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace StatusTimers.Services;

public class StatusDataSourceManager<TKey>(IStatusSource<TKey> realStatusSource, NodeKind nodeKind) {
    private readonly IReadOnlyList<DummyStatusTemplate> _templates = DummyStatusTemplate.For(nodeKind);
    private readonly List<StatusInfo> _samples = [];
    private ulong _nextActorId = 1000;
    private long _lastTick;

    internal void RefreshSamples() => _samples.Clear();

    public IReadOnlyList<StatusInfo> FetchAndProcessStatuses(StatusTimerOverlayConfig config, PreviewMode preview = PreviewMode.Live) {
        if (preview != PreviewMode.Live) {
            UpdateSamples(Math.Clamp(config.MaxStatuses, 0, 30), preview == PreviewMode.Moving);
            return _samples;
        }

        _samples.Clear();
        if (config.InCombatOnly && !Services.Condition[ConditionFlag.InCombat]) {
            return [];
        }

        IEnumerable<StatusInfo> statuses = realStatusSource.Fetch(config);
        if (realStatusSource.StatusCategoryFilter is { } category) {
            statuses = statuses.Where(status => status.StatusType == category);
        }
        if (nodeKind != NodeKind.MultiDoT && !config.ShowPermaIcons) {
            statuses = statuses.Where(status => !status.IsPermanent);
        }
        if (config.FilterEnabled && config.FilterList is { Count: > 0 } filter) {
            statuses = config.FilterIsBlacklist
                ? statuses.Where(status => !filter.Contains(status.Id))
                : statuses.Where(status => filter.Contains(status.Id));
        }
        return statuses.Take(config.MaxStatuses).ToList();
    }

    private void UpdateSamples(int count, bool moving) {
        var now = Environment.TickCount64;
        var elapsed = (now - _lastTick) / 1000f;
        _lastTick = now;

        if (_samples.Count > count) {
            _samples.RemoveRange(count, _samples.Count - count);
        }
        if (moving) {
            for (var i = 0; i < _samples.Count; i++) {
                var sample = _samples[i];
                sample.RemainingSeconds -= elapsed;
                if (sample.RemainingSeconds <= 0) {
                    _samples[i] = CreateSample(i);
                }
            }
        }
        while (_samples.Count < count) {
            _samples.Add(CreateSample(_samples.Count));
        }
    }

    private StatusInfo CreateSample(int index) {
        var template = _templates[index % _templates.Count];
        var seconds = template.MaxSeconds * (0.1f + Random.Shared.NextSingle() * 0.8f);
        var actorId = _nextActorId++;
        var own = index % 4 is 0 or 3;
        return nodeKind == NodeKind.MultiDoT
            ? template.Create(seconds, own, actorId, $"Enemy {index + 1}", (char)('\uE071' + index % 26))
            : template.Create(seconds, own, actorId);
    }

    public TKey KeyOf(StatusInfo info) => realStatusSource.KeyOf(info);
}
