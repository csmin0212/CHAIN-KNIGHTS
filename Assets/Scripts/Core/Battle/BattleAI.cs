using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Cards;

namespace ChainKnights.Core.Battle
{
    /// <summary>
    /// 솔로 모드의 AI 동료. 공개된 정보(적, 아군 HP, 자기 손패)만 보고 고른다.
    /// 다른 아군이 무엇을 냈는지는 사람 플레이어처럼 모른다.
    /// 다만 동료의 부탁 신호(체인 · 부위 · 회복 · 방어)는 듣는다: heed로 넘긴 신호에 맞춰 카드와 대상을 바꾼다.
    /// 따를지 말지(성격)는 부르는 쪽이 정한다 (솔로: BattleScreen, 협력: 호스트의 CoopRoom).
    /// </summary>
    public static class BattleAI
    {
        /// <summary>동료가 답하고 맞춰 줄 수 있는 부탁 신호 (공격 · 버프는 알림이라 답하지 않는다).</summary>
        public static bool IsRequest(SignalKind kind) =>
            kind == SignalKind.Chain || kind == SignalKind.FocusPart || kind == SignalKind.NeedHeal || kind == SignalKind.NeedDefense;

        /// <summary>이 신호에 맞출 카드가 이번 턴 코스트 안에 있는가.</summary>
        public static bool CanHeed(BattleSession session, int arthurIndex, BattleSignal signal)
        {
            var arthur = session.Arthurs[arthurIndex];
            if (!arthur.IsAlive || signal == null)
                return false;
            return arthur.Hand.Any(c => c.Card.Cost <= session.Cost && Fits(c.Card.SkillFor(arthur.Job), c.Card, signal));
        }

        /// <summary>카드 하나가 신호에 맞는가 (체인: 같은 속성 / 부위: 적 하나 공격 / 회복 · 방어: 그 효과).</summary>
        private static bool Fits(CardSkill skill, CardDefinition card, BattleSignal signal)
        {
            switch (signal.Kind)
            {
                case SignalKind.Chain:
                    return signal.Element.HasValue && card.Element == signal.Element.Value;
                case SignalKind.FocusPart:
                    return skill.Effects.Any(e => e.Kind == EffectKind.Damage && e.Target == EffectTarget.EnemySingle);
                case SignalKind.NeedHeal:
                    return skill.Effects.Any(e => e.Kind == EffectKind.Heal || e.Kind == EffectKind.HealOverTime);
                case SignalKind.NeedDefense:
                    return skill.Effects.Any(e => e.Kind == EffectKind.DefenseUp || e.Kind == EffectKind.DamageDown);
                default:
                    return false;
            }
        }

        public static IReadOnlyList<CardPlay> ChoosePlays(BattleSession session, int arthurIndex, BattleSignal heed = null)
        {
            var arthur = session.Arthurs[arthurIndex];
            if (!arthur.IsAlive)
                return Array.Empty<CardPlay>();
            if (heed != null && (heed.ArthurIndex == arthurIndex || !IsRequest(heed.Kind)))
                heed = null;

            var enemyTarget = ChooseEnemyTarget(session, heed);
            var allyTarget = session.Arthurs.Where(a => a.IsAlive).OrderBy(a => a.Hp / (double)a.MaxHp).First();
            // 회복 · 방어 부탁: 부탁한 동료에게 건다
            if (heed != null && (heed.Kind == SignalKind.NeedHeal || heed.Kind == SignalKind.NeedDefense)
                && session.Arthurs[heed.ArthurIndex].IsAlive)
                allyTarget = session.Arthurs[heed.ArthurIndex];

            bool Heeds(CardInstance c) => heed != null && Fits(c.Card.SkillFor(arthur.Job), c.Card, heed);
            var scored = arthur.Hand
                .Select(card => (card, score: Score(session, arthur, card) * (Heeds(card) ? 2.5 : 1)))
                .Where(x => x.score > 0)
                .OrderByDescending(x => x.score / x.card.Card.Cost)
                .ToList();

            var plays = new List<CardPlay>();
            int budget = session.Cost;
            // 첫 전투 안내: 1턴엔 개막 체인 속성 카드를 먼저 낸다 (신호와 같은 속성이 실제로 나와야 체인이 보인다)
            var lead = session.Turn == 1 && session.OpeningChainElement.HasValue
                ? arthur.Hand.FirstOrDefault(c => c.Card.Element == session.OpeningChainElement.Value && c.Card.Cost <= budget)
                : null;
            // 동료의 부탁: 맞는 카드 중 점수가 가장 높은 것을 먼저 낸다 (그래야 반드시 한 장은 맞춰 나간다)
            if (lead == null && heed != null)
                lead = scored.Select(x => x.card).Concat(arthur.Hand).FirstOrDefault(c => c.Card.Cost <= budget && Heeds(c));
            if (lead != null)
            {
                budget -= lead.Card.Cost;
                var leadSkill = lead.Card.SkillFor(arthur.Job);
                plays.Add(new CardPlay(lead.InstanceId, leadSkill.Effects.Any(e => e.Target == EffectTarget.EnemySingle) ? enemyTarget
                    : leadSkill.Effects.Any(e => e.Target == EffectTarget.AllySingle) ? TargetRef.Ally(allyTarget.Index) : TargetRef.None));
            }
            foreach (var (card, _) in scored)
            {
                if (card == lead || card.Card.Cost > budget)
                    continue;
                budget -= card.Card.Cost;

                var skill = card.Card.SkillFor(arthur.Job);
                var target = skill.Effects.Any(e => e.Target == EffectTarget.EnemySingle) ? enemyTarget
                    : skill.Effects.Any(e => e.Target == EffectTarget.AllySingle) ? TargetRef.Ally(allyTarget.Index)
                    : TargetRef.None;
                plays.Add(new CardPlay(card.InstanceId, target));
            }
            return plays;
        }

        /// <summary>
        /// 남은 부위가 있으면 부위를 노린다 (부위를 부수면 그 부위의 공격이 사라진다). 없으면 HP가 가장 낮은 적.
        /// 「○○ 노리자」 신호를 따르면 그 부위.
        /// </summary>
        private static TargetRef ChooseEnemyTarget(BattleSession session, BattleSignal heed = null)
        {
            var alive = session.Enemies.Where(e => e.IsAlive).ToList();
            if (heed != null && heed.Kind == SignalKind.FocusPart)
            {
                var named = alive.FirstOrDefault(e => e.Part(heed.PartIndex) != null && !e.Part(heed.PartIndex).IsDestroyed);
                if (named != null)
                    return TargetRef.Enemy(named.Index, heed.PartIndex);
            }
            foreach (var enemy in alive)
            {
                var part = enemy.Parts.FirstOrDefault(p => !p.IsDestroyed);
                if (part != null)
                    return TargetRef.Enemy(enemy.Index, part.Index);
            }
            var weakest = alive.OrderBy(e => e.Hp).First();
            return TargetRef.Enemy(weakest.Index);
        }

        private static double Score(BattleSession session, Arthur arthur, CardInstance card)
        {
            var skill = card.Card.SkillFor(arthur.Job);
            int aliveEnemies = session.Enemies.Count(e => e.IsAlive);
            bool allyInDanger = session.Arthurs.Any(a => a.IsAlive && a.Hp < a.MaxHp * 0.5);
            bool allyHurt = session.Arthurs.Any(a => a.IsAlive && a.Hp < a.MaxHp * 0.85);

            double score = 0;
            foreach (var effect in skill.Effects)
            {
                double value = card.ValueOf(effect);
                switch (effect.Kind)
                {
                    case EffectKind.Damage:
                        score += value * (effect.Target == EffectTarget.AllEnemies ? aliveEnemies : 1);
                        break;
                    case EffectKind.Heal:
                    case EffectKind.HealOverTime:
                        score += value * (allyInDanger ? 2.0 : allyHurt ? 0.6 : 0.05) * Math.Max(1, effect.Turns);
                        break;
                    case EffectKind.DamageUp:
                    case EffectKind.DefenseUp:
                    case EffectKind.DamageDown:
                    case EffectKind.DefenseDown:
                        score += value * 0.8 * Math.Max(1, effect.Turns) * (effect.Target == EffectTarget.AllAllies ? 2 : 1);
                        break;
                    case EffectKind.Poison:
                        score += value * effect.Turns * 0.7;
                        break;
                    case EffectKind.Draw:
                        score += 150 * effect.BaseValue;
                        break;
                    default:
                        score += 50;
                        break;
                }
            }
            return score;
        }
    }
}
