using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using System;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>
    /// <see cref="ClassHuntPaceSimTests"/> 원자료(CSV)를 표(markdown)로 요약한다.
    /// 명령줄: CHP_IN=원자료 CHP_OUT=표 파일 [CHP_WIDE=추적 범위 비교 자료].
    /// </summary>
    [Explicit("class hunting pace report")]
    public class ClassHuntPaceReport
    {
        private static readonly string[] Classes = { "Bulwark", "BladeDancer", "Astromancer", "Tracker", "Wellkeeper" };
        private static readonly string[] Parts = { "combatS", "approachS", "travelS", "respawnWaitS", "outOfRangeIdleS", "restS", "deadS" };
        private const double Goal = 75.0;

        private sealed class Data
        {
            /// <summary>(레벨, 직업) 칸별 seed 행들. 수치는 seed 평균.</summary>
            public readonly Dictionary<(int, string), List<Dictionary<string, string>>> Rows = new Dictionary<(int, string), List<Dictionary<string, string>>>();
            public List<int> Levels;
            public double Num(int level, string cls, string key) => Rows[(level, cls)].Average(r => double.Parse(r[key], CultureInfo.InvariantCulture));
            public double Percent(int level, string cls) =>
                Num(level, cls, "expPerHour") / Classes.Max(c => Num(level, c, "expPerHour")) * 100.0;
            public double Sum(IEnumerable<int> levels, string cls, string key) => levels.Sum(l => Num(l, cls, key));
        }

        private static Data Load(string path)
        {
            var lines = File.ReadAllLines(path).Where(l => l.Length > 0).ToArray();
            var head = lines[0].Split(',');
            var data = new Data();
            foreach (var line in lines.Skip(1))
            {
                var cells = line.Split(',');
                var row = head.Select((h, i) => (h, v: cells[i])).ToDictionary(p => p.h, p => p.v);
                var key = (int.Parse(row["level"]), row["class"]);
                if (!data.Rows.TryGetValue(key, out var seeds)) data.Rows.Add(key, seeds = new List<Dictionary<string, string>>());
                seeds.Add(row);
            }
            data.Levels = data.Rows.Keys.Select(k => k.Item1).Distinct().OrderBy(l => l).ToList();
            return data;
        }

        private static string Ranges(Data d, string cls)
        {
            var spans = new List<(int from, int to)>();
            foreach (int level in d.Levels.Where(l => d.Percent(l, cls) < Goal))
            {
                if (spans.Count > 0 && spans[spans.Count - 1].to == level - 1) spans[spans.Count - 1] = (spans[spans.Count - 1].from, level);
                else spans.Add((level, level));
            }
            return spans.Count == 0 ? "없음" : string.Join(", ", spans.Select(s =>
            {
                double min = Enumerable.Range(s.from, s.to - s.from + 1).Min(l => d.Percent(l, cls));
                return (s.from == s.to ? $"{s.from}" : $"{s.from}~{s.to}") + $"({min:0}%)";
            }));
        }

        private static string Arg(string name)
        {
            var arg = Environment.GetCommandLineArgs().FirstOrDefault(a => a.StartsWith(name + "=", StringComparison.Ordinal));
            Assert.IsNotNull(arg, name + " missing");
            return arg.Substring(name.Length + 1);
        }

        [Test]
        public void WriteReport()
        {
            var d = Load(Arg("CHP_IN"));
            var wideArg = Environment.GetCommandLineArgs().Any(a => a.StartsWith("CHP_WIDE=", StringComparison.Ordinal));
            var wide = wideArg ? Load(Arg("CHP_WIDE")) : null;
            var sb = new StringBuilder();
            var bands = Enumerable.Range(0, 9).Select(i => Enumerable.Range(i * 10 + 1, 10).ToList()).ToList();

            sb.AppendLine($"## 요약 (칸 {d.Rows.Count}개)\n");
            sb.AppendLine("| 직업 | 75% 미달 레벨 수 | 평균 % | 최저 % | 1위 레벨 수 | 사망 | 물약/h | 대상 없어 정지 % |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|");
            foreach (var c in Classes)
                sb.AppendLine($"| {c} | {d.Levels.Count(l => d.Percent(l, c) < Goal)} | {d.Levels.Average(l => d.Percent(l, c)):0.0} | " +
                              $"{d.Levels.Min(l => d.Percent(l, c)):0} | {d.Levels.Count(l => d.Percent(l, c) >= 99.999)} | " +
                              $"{d.Sum(d.Levels, c, "deaths"):0} | {d.Sum(d.Levels, c, "potions") / d.Sum(d.Levels, c, "seconds") * 3600:0.0} | " +
                              $"{d.Sum(d.Levels, c, "outOfRangeIdleS") / d.Sum(d.Levels, c, "seconds") * 100:0.0} |");

            sb.AppendLine("\n## 참고: 정지 시간(범위 밖 정지 + 리스폰 대기)을 뺀 경우의 75% 미달\n");
            sb.AppendLine("| 직업 | 미달 레벨 수 | 평균 % | 최저 % |\n|---|---|---|---|");
            double Busy(int l, string c) => d.Num(l, c, "exp") / (d.Num(l, c, "seconds") - d.Num(l, c, "outOfRangeIdleS") - d.Num(l, c, "respawnWaitS"));
            double BusyPercent(int l, string c) => Busy(l, c) / Classes.Max(x => Busy(l, x)) * 100.0;
            foreach (var c in Classes)
                sb.AppendLine($"| {c} | {d.Levels.Count(l => BusyPercent(l, c) < Goal)} | {d.Levels.Average(l => BusyPercent(l, c)):0.0} | {d.Levels.Min(l => BusyPercent(l, c)):0} |");

            sb.AppendLine("\n## 75% 미달 구간 (괄호 = 구간 최저 %)\n");
            sb.AppendLine("| 직업 | 레벨 구간 |\n|---|---|");
            foreach (var c in Classes) sb.AppendLine($"| {c} | {Ranges(d, c)} |");

            sb.AppendLine("\n## 10레벨 구간 평균 (1위 대비 %)\n");
            sb.AppendLine("| Lv | " + string.Join(" | ", Classes) + " |\n|---|---|---|---|---|---|");
            foreach (var band in bands)
                sb.AppendLine($"| {band[0]}~{band[9]} | " + string.Join(" | ", Classes.Select(c => $"{band.Average(l => d.Percent(l, c)):0}")) + " |");

            sb.AppendLine("\n## 처치 1마리당 시간(초) 분해\n");
            sb.AppendLine("| Lv | 직업 | 합계 | 전투 | 접근 | 이동 | 리스폰 대기 | 범위 밖 정지 | 휴식 | 사망 |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            foreach (var band in bands.Concat(new[] { d.Levels }))
            foreach (var c in Classes)
            {
                double kills = d.Sum(band, c, "kills");
                sb.AppendLine($"| {band[0]}~{band[band.Count - 1]} | {c} | {d.Sum(band, c, "seconds") / kills:0.00} | " +
                              string.Join(" | ", Parts.Select(p => $"{d.Sum(band, c, p) / kills:0.00}")) + " |");
            }

            sb.AppendLine("\n## 사망 · 휴식 · 물약이 발생한 칸의 구간 합계\n");
            sb.AppendLine("| Lv | 직업 | 사망 | 물약 | 휴식 초 | 최저 MP% 평균 |\n|---|---|---|---|---|---|");
            foreach (var band in bands)
            foreach (var c in Classes)
            {
                if (d.Sum(band, c, "deaths") + d.Sum(band, c, "potions") + d.Sum(band, c, "restS") <= 0) continue;
                sb.AppendLine($"| {band[0]}~{band[9]} | {c} | {d.Sum(band, c, "deaths"):0} | {d.Sum(band, c, "potions"):0} | " +
                              $"{d.Sum(band, c, "restS"):0} | {d.Sum(band, c, "minMpPct") / band.Count:0} |");
            }

            if (wide != null)
            {
                sb.AppendLine("\n## 추적 범위 7m(기본) → 20m(최대) 비교\n");
                sb.AppendLine("1위 대비 % (7m → 20m), 괄호 = 자기 EXP/h 배율\n");
                sb.AppendLine("| Lv | " + string.Join(" | ", Classes) + " |\n|---|---|---|---|---|---|");
                foreach (int l in wide.Levels)
                    sb.AppendLine($"| {l} | " + string.Join(" | ", Classes.Select(c =>
                        $"{d.Percent(l, c):0} → {wide.Percent(l, c):0} (×{wide.Num(l, c, "expPerHour") / d.Num(l, c, "expPerHour"):0.00})")) + " |");
            }

            if (Environment.GetCommandLineArgs().Any(a => a.StartsWith("PACK_IN=", StringComparison.Ordinal)))
            {
                var pack = File.ReadAllLines(Arg("PACK_IN")).Where(l => l.Length > 0).Select(l => l.Split(',')).ToList();
                int Col(string name) => Array.IndexOf(pack[0], name);
                sb.AppendLine("\n## 4마리 생존\n");
                sb.AppendLine("| 직업 | 판 | 사망 판 | 최저 HP% | 평균 받은 피해% | 물약 |\n|---|---|---|---|---|---|");
                foreach (var c in Classes)
                {
                    var rows = pack.Skip(1).Where(r => r[Col("class")] == c).ToList();
                    double[] Values(string key) => rows.Select(r => double.Parse(r[Col(key)], CultureInfo.InvariantCulture)).ToArray();
                    sb.AppendLine($"| {c} | {rows.Count} | {Values("died").Count(v => v > 0)} | {Values("minHpPct").Min():0} | " +
                                  $"{Values("takenPct").Average():0.0} | {Values("potions").Sum():0} |");
                }
            }

            sb.AppendLine("\n## 레벨별 시간당 EXP (1위 대비 %, ▼ = 75% 미달)\n");
            sb.AppendLine("| Lv | " + string.Join(" | ", Classes) + " |\n|---|---|---|---|---|---|");
            foreach (int l in d.Levels)
                sb.AppendLine($"| {l} | " + string.Join(" | ", Classes.Select(c =>
                    $"{d.Num(l, c, "expPerHour"):N0} ({d.Percent(l, c):0}%{(d.Percent(l, c) < Goal ? " ▼" : "")})")) + " |");

            sb.AppendLine($"\n처치자 불명 사망 {d.Levels.Sum(l => Classes.Sum(c => d.Num(l, c, "uncredited"))):0}마리 · " +
                          $"지점 밖(15m 초과) 처치 {d.Levels.Sum(l => Classes.Sum(c => d.Num(l, c, "offSpotKills"))):0}마리 / " +
                          $"전체 {d.Levels.Sum(l => Classes.Sum(c => d.Num(l, c, "kills"))):0}마리");
            File.WriteAllText(Arg("CHP_OUT"), sb.ToString());
        }
    }
}
