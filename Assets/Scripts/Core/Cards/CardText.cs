using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Text;

namespace ChainKnights.Core.Cards
{
    /// <summary>카드와 효과를 화면에 보여줄 한국어 문구.</summary>
    public static class CardText
    {
        public static string JobName(Job job) => L.T("job." + job.ToString().ToLowerInvariant());

        public static string ElementName(Element element) => L.T("element." + element.ToString().ToLowerInvariant());

        /// <summary>카드 모서리의 속성 한 글자 (한국어는 화·빙·풍·광·암, 영어는 F·I·W·L·D).</summary>
        public static string ElementGlyph(Element element) => L.T("glyph." + element.ToString().ToLowerInvariant());

        public static string CategoryName(SkillCategory category) => L.T("category." + category.ToString().ToLowerInvariant());

        public static string Stars(int rarity) => new string('★', rarity);

        public static string Describe(SkillEffect effect, int value)
        {
            string target = TargetName(effect.Target);
            string stat = StatName(effect.Stat);
            string turns = effect.Turns > 0 ? L.F("effect.turns", effect.Turns) : "";
            string key = "effect." + char.ToLowerInvariant(effect.Kind.ToString()[0]) + effect.Kind.ToString().Substring(1);
            object amount = value;
            switch (effect.Kind)
            {
                case EffectKind.Draw: amount = effect.BaseValue; break;
                case EffectKind.CritRateUp:
                case EffectKind.Stun:
                case EffectKind.Lifesteal:
                case EffectKind.HealBoost: amount = effect.Chance.ToString("P0"); break;
            }
            if (!L.Has(key))
                return effect.Kind.ToString();
            // {0} 대상 {1} 수치 종류 {2} 수치 {3} 지속
            return L.F(key, target, stat, amount, turns).Replace("  ", " ").Trim();
        }

        public static IEnumerable<string> DescribeSkill(CardSkill skill, int level, int maxLevel)
        {
            return skill.Effects.Select(e => Describe(e, e.ValueAt(level, maxLevel)));
        }

        private static string TargetName(EffectTarget target)
        {
            switch (target)
            {
                case EffectTarget.Self: return L.T("target.self");
                case EffectTarget.AllySingle: return L.T("target.ally");
                case EffectTarget.AllAllies: return L.T("target.allies");
                case EffectTarget.EnemySingle: return L.T("target.enemy");
                default: return L.T("target.enemies");
            }
        }

        private static string StatName(StatType stat)
        {
            switch (stat)
            {
                case StatType.Physical: return L.T("stat.physical");
                case StatType.Magic: return L.T("stat.magic");
                case StatType.All: return L.T("stat.all");
                default: return "";
            }
        }
    }
}
