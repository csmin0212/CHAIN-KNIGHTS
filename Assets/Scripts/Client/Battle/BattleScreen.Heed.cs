using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using UnityEngine;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 신호 양방향 (솔로). 내가 부탁 신호(체인 · 부위 · 회복 · 방어)를 보내면 동료가 한마디로 답하고 카드를 바꾼다.
    /// 따를 확률은 성격대로: 이사 0.95 · 셀린 0.9 · 가렌 0.85 · 뤼미에르 0.7. 꿈 · 첫 전투 안내 중에는 모두 따른다.
    /// 맞출 카드가 없으면 「없다」고 답한다 (회복 · 방어 부탁은 그 카드를 쥔 동료만 답한다).
    /// 협력에서는 호스트(CoopRoom)가 사람 동료의 마지막 부탁을 따르게 한다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        // 이번 턴 동료가 따르기로 한 신호 (턴마다 비운다)
        private readonly BattleSignal[] aiHeed = new BattleSignal[BattleRules.MaxArthurs];

        private static float FollowChance(Job job)
        {
            switch (job)
            {
                case Job.Guardian: return 0.95f;
                case Job.Priest: return 0.9f;
                case Job.Warrior: return 0.85f;
                default: return 0.7f;
            }
        }

        private static string JobKey(Job job)
        {
            switch (job)
            {
                case Job.Warrior: return "warrior";
                case Job.Guardian: return "guardian";
                case Job.Mage: return "mage";
                default: return "priest";
            }
        }

        /// <summary>내 부탁 신호를 동료가 듣는다: 따를지 바로 정하고 (이미 냈으면 다시 고른다), 답은 차례로 띄운다.</summary>
        private void AlliesHear(BattleSignal signal)
        {
            if (coop != null || signal.ArthurIndex != Me || !BattleAI.IsRequest(signal.Kind))
                return;
            var answers = new List<(int index, string key)>();
            for (int i = 0; i < session.Arthurs.Count; i++)
            {
                var arthur = session.Arthurs[i];
                if (i == Me || !arthur.IsAlive)
                    continue;
                bool can = BattleAI.CanHeed(session, i, signal);
                if (!can && (signal.Kind == SignalKind.NeedHeal || signal.Kind == SignalKind.NeedDefense))
                    continue;
                bool follow = can && (tutorialActive || Random.value < FollowChance(arthur.Job));
                if (follow)
                {
                    aiHeed[i] = signal;
                    if (session.HasSubmitted(i))
                        session.Submit(i, BattleAI.ChoosePlays(session, i, signal));
                    // 아직 안 냈으면 신호를 듣고 고를 틈을 준다
                    else if (aiSubmitAt[i] < planElapsed + 0.8f)
                        aiSubmitAt[i] = planElapsed + 0.8f;
                }
                answers.Add((i, !can ? "cant" : follow ? "yes" : "no"));
            }
            if (answers.Count > 0)
                StartCoroutine(ShowAnswers(answers, session.Turn));
        }

        private IEnumerator ShowAnswers(List<(int index, string key)> answers, int turn)
        {
            float wait = 0.45f;
            foreach (var (index, key) in answers.OrderBy(a => a.key == "yes" ? 0 : 1))
            {
                yield return new WaitForSeconds(wait);
                wait = 0.35f;
                if (session == null || session.Turn != turn || resolving || session.Phase != BattlePhase.Planning)
                    yield break;
                string text = L.T($"signal.reply.{key}.{JobKey(session.Arthurs[index].Job)}");
                Log($"<color=#7A6A50>{session.Arthurs[index].Name} › {text}</color>");
                bubbleLabels[index].text = text;
                bubbleIcons[index].enabled = false;
                bubbleLabels[index].rectTransform.offsetMin = new Vector2(12, 0);
                bubbles[index].gameObject.SetActive(true);
                Sound.Play("sfx_memo", "sfx_button", 0.35f);
                StartCoroutine(Pop(bubbles[index]));
            }
        }
    }
}
