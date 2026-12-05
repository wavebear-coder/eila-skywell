using System.Collections.Generic;
using ProjectJ.Core.Growth;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Unlock levels moved (3 / 5 / 8 / 12 / 20 → 5 / 10 / 15 / 20 / 60, 상태이상 50 → 40). Skills a character had learned
    /// and could already use stay usable: their ids go to <see cref="CharacterProgress.LevelExempt"/>.
    /// </summary>
    public static class SkillUnlockMigration
    {
        // Skills that existed before the move, by their old unlock level. Skills added later are not listed.
        private static readonly Dictionary<string, int> OldLevels = new Dictionary<string, int>
        {
            { "bw_bastion", 3 }, { "bd_whirl_dance", 3 }, { "as_meteor", 3 }, { "tr_snare", 3 }, { "wk_well", 3 },
            { "bw_retribution", 5 }, { "bd_falling_petal", 5 }, { "as_constellation", 5 }, { "tr_pierce", 5 }, { "wk_tide_spear", 5 },
            { "bw_earthquake", 8 }, { "bd_wind_cleave", 8 }, { "as_comet_tail", 8 }, { "tr_rapid_fire", 8 }, { "wk_blessing", 8 },
            { "bw_rampart_charge", 12 }, { "bd_heaven_storm", 12 }, { "as_supernova", 12 }, { "tr_arrow_rain", 12 }, { "wk_abyss_whirl", 12 },
            { "bw_taunt", 20 },
            { "bw_subjugate", 50 }, { "bd_blade_prison", 50 }, { "as_gravity_nebula", 50 }, { "tr_binding_snare", 50 }, { "wk_judgement_chain", 50 },
        };

        /// <summary>Unlock level before the move; 0 for Lv.1 skills and skills that did not exist then.</summary>
        public static int OldUnlockLevel(string skillId) =>
            skillId != null && OldLevels.TryGetValue(skillId, out int level) ? level : 0;

        /// <summary>
        /// Exempts every learned skill whose old level the character reached but whose new level they have not.
        /// A book bought before reaching the old level follows the new level.
        /// </summary>
        public static void KeepUsableSkills(CharacterProgress progress, IEnumerable<SkillData> skills)
        {
            if (progress == null || skills == null) return;
            foreach (var skill in skills)
            {
                if (skill == null) continue;
                int old = OldUnlockLevel(skill.Id);
                if (old <= 0 || progress.Level < old || progress.Level >= skill.UnlockLevel || !progress.Knows(skill.Id)) continue;
                progress.LevelExempt ??= new List<string>();
                if (!progress.LevelExempt.Contains(skill.Id)) progress.LevelExempt.Add(skill.Id);
            }
        }
    }
}
