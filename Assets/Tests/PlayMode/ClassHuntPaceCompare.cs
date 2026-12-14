using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>Two <see cref="ClassHuntPaceSimTests"/> CSVs (before / after) → per-zone and per-level change of EXP per hour. CHP_A, CHP_B = files.</summary>
    [Explicit("class hunting pace comparison")]
    public class ClassHuntPaceCompare
    {
        private static string Arg(string name) =>
            Environment.GetCommandLineArgs().First(a => a.StartsWith(name + "=", StringComparison.Ordinal)).Substring(name.Length + 1);

        private static Dictionary<(int, string), double> Load(string path)
        {
            var sums = new Dictionary<(int, string), List<double>>();
            var lines = File.ReadAllLines(path).Where(l => l.Length > 0).ToArray();
            var head = lines[0].Split(',').ToList();
            int iLevel = head.IndexOf("level"), iClass = head.IndexOf("class"), iExp = head.IndexOf("expPerHour");
            foreach (var line in lines.Skip(1))
            {
                var c = line.Split(',');
                var key = (int.Parse(c[iLevel]), c[iClass]);
                if (!sums.TryGetValue(key, out var list)) sums[key] = list = new List<double>();
                list.Add(double.Parse(c[iExp], CultureInfo.InvariantCulture));
            }
            return sums.ToDictionary(p => p.Key, p => p.Value.Average());
        }

        [Test]
        public void Compare()
        {
            var a = Load(Arg("CHP_A"));
            var b = Load(Arg("CHP_B"));
            var lines = new List<string>();
            foreach (var zone in new[] { (1, 1, 30), (2, 31, 50), (3, 51, 70), (4, 71, 90) })
            {
                var changes = a.Keys.Where(k => k.Item1 >= zone.Item2 && k.Item1 <= zone.Item3).Select(k => (b[k] / a[k] - 1.0) * 100.0).ToList();
                lines.Add($"zone{zone.Item1}: mean {changes.Average():+0.0;-0.0}% min {changes.Min():+0.0;-0.0}% max {changes.Max():+0.0;-0.0}% (n={changes.Count})");
            }
            foreach (var level in a.Keys.Select(k => k.Item1).Distinct().OrderBy(l => l))
            {
                var changes = a.Keys.Where(k => k.Item1 == level).Select(k => (b[k] / a[k] - 1.0) * 100.0).ToList();
                lines.Add($"Lv{level}: {changes.Average():+0.0;-0.0}%");
            }
            lines.Add($"all: {a.Keys.Average(k => (b[k] / a[k] - 1.0) * 100.0):+0.0;-0.0}%");
            Debug.Log("[ExpCompare]\n" + string.Join("\n", lines));
        }
    }
}
