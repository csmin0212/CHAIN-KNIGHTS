using System.Collections.Generic;
using System.Globalization;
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
            object amount = value.ToString("N0", CultureInfo.InvariantCulture);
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

        /// <summary>
        /// 효과 문구 속 수치만 (부호 포함, 천 단위 쉼표): 강화 미리보기의 「→ 새 값」에 쓴다.
        /// 확률로 정해지는 효과(크리티컬 · 행동 정지 · 흡혈 · 회복량)와 드로우는 레벨로 바뀌지 않으므로 null.
        /// </summary>
        public static string Amount(SkillEffect effect, int value)
        {
            switch (effect.Kind)
            {
                case EffectKind.Draw:
                case EffectKind.CritRateUp:
                case EffectKind.Stun:
                case EffectKind.Lifesteal:
                case EffectKind.HealBoost:
                    return null;
                case EffectKind.DamageUp:
                case EffectKind.DefenseUp:
                    return "+" + value.ToString("N0", CultureInfo.InvariantCulture);
                case EffectKind.DamageDown:
                case EffectKind.DefenseDown:
                    return "−" + value.ToString("N0", CultureInfo.InvariantCulture);
                default:
                    return value.ToString("N0", CultureInfo.InvariantCulture);
            }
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
