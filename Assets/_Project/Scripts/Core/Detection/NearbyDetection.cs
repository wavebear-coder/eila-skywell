using System;
using System.Collections.Generic;

namespace ProjectJ.Core.Detection
{
    /// <summary>What a nearby thing is, for 근처 탐지 (each kind can be switched off in 설정).</summary>
    public enum DetectKind
    {
        Monster = 0,
        Boss = 1,
        /// <summary>적대 플레이어 (PvP 이후; 지금은 없음).</summary>
        HostilePlayer = 2,
        /// <summary>호의 플레이어 (다른 유저; 지금은 없음).</summary>
        FriendlyPlayer = 3,
        /// <summary>동료 (같이 다니는 AI 캐릭터).</summary>
        Companion = 4,
        Npc = 5,
    }

    /// <summary>자동: re-scan every <see cref="DetectRules.AutoInterval"/> s while on. 수동: scan only when the button is tapped.</summary>
    public enum DetectMode
    {
        Auto = 0,
        Manual = 1,
    }

    /// <summary>One thing in the world that could be listed (position on the ground plane).</summary>
    public struct DetectCandidate
    {
        public DetectKind Kind;
        public string Name;
        public float X, Z;
        /// <summary>The scene object behind it (opaque to Core).</summary>
        public object Source;

        public DetectCandidate(DetectKind kind, string name, float x, float z, object source = null)
        {
            Kind = kind;
            Name = name;
            X = x;
            Z = z;
            Source = source;
        }
    }

    /// <summary>One listed result: nearest first.</summary>
    public struct DetectEntry
    {
        public DetectKind Kind;
        public string Name;
        public float Distance;
        public object Source;
    }

    public static class DetectRules
    {
        /// <summary>The list shows this many (2 × 5 next to the minimap).</summary>
        public const int MaxEntries = 10;
        /// <summary>근처 = within this many metres.</summary>
        public const float Range = 30f;
        /// <summary>자동 탐지 re-scan period (s).</summary>
        public const float AutoInterval = 3f;

        public static readonly DetectKind[] AllKinds =
            { DetectKind.Monster, DetectKind.Boss, DetectKind.HostilePlayer, DetectKind.FriendlyPlayer, DetectKind.Companion, DetectKind.Npc };

        public static string KindName(DetectKind kind)
        {
            switch (kind)
            {
                case DetectKind.Monster: return "몬스터";
                case DetectKind.Boss: return "보스";
                case DetectKind.HostilePlayer: return "적대 플레이어";
                case DetectKind.FriendlyPlayer: return "호의 플레이어";
                case DetectKind.Companion: return "동료";
                default: return "NPC";
            }
        }

        /// <summary>
        /// The nearest <paramref name="max"/> candidates within <paramref name="range"/> of (<paramref name="x"/>, <paramref name="z"/>)
        /// whose kind is <paramref name="enabled"/>, nearest first (ties: kind order, then name).
        /// </summary>
        public static List<DetectEntry> Select(IEnumerable<DetectCandidate> candidates, float x, float z, Func<DetectKind, bool> enabled,
            float range = Range, int max = MaxEntries)
        {
            var list = new List<DetectEntry>();
            if (candidates == null || max <= 0) return list;
            float rangeSq = range * range;
            foreach (var c in candidates)
            {
                if (enabled != null && !enabled(c.Kind)) continue;
                float dx = c.X - x, dz = c.Z - z;
                float sq = dx * dx + dz * dz;
                if (sq > rangeSq) continue;
                list.Add(new DetectEntry { Kind = c.Kind, Name = c.Name, Distance = (float)Math.Sqrt(sq), Source = c.Source });
            }
            list.Sort((a, b) =>
            {
                int d = a.Distance.CompareTo(b.Distance);
                if (d != 0) return d;
                d = a.Kind.CompareTo(b.Kind);
                return d != 0 ? d : string.CompareOrdinal(a.Name, b.Name);
            });
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }
    }

    /// <summary>
    /// When to scan. 자동 + ON: every <see cref="DetectRules.AutoInterval"/> s. 자동 + OFF: never (list cleared).
    /// 수동: only on <see cref="ScanNow"/> (the button tap).
    /// </summary>
    public sealed class DetectScanner
    {
        public DetectMode Mode { get; private set; }
        public bool AutoOn { get; private set; }
        public float Interval { get; }
        private float _next;
        private bool _pending = true;

        public DetectScanner(DetectMode mode, bool autoOn, float interval = DetectRules.AutoInterval)
        {
            Mode = mode;
            AutoOn = autoOn;
            Interval = interval;
        }

        /// <summary>True when the list is live (자동 ON or 수동).</summary>
        public bool Active => Mode == DetectMode.Manual || AutoOn;

        public void SetMode(DetectMode mode)
        {
            Mode = mode;
            if (mode == DetectMode.Auto) AutoOn = true; // choosing 자동 turns it on
            _pending = true;
        }

        public void SetAutoOn(bool on)
        {
            AutoOn = on;
            if (on) _pending = true;
        }

        /// <summary>Scan on the next <see cref="ShouldScan"/> (수동 tap, filter change, first frame).</summary>
        public void ScanNow() => _pending = true;

        /// <summary>Call every frame; true when a scan should run now.</summary>
        public bool ShouldScan(float now)
        {
            if (!Active)
            {
                _pending = false;
                return false;
            }
            if (_pending || (Mode == DetectMode.Auto && now >= _next))
            {
                _pending = false;
                _next = now + Interval;
                return true;
            }
            return false;
        }
    }
}
