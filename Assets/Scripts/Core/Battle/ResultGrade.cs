using System.Linq;

namespace ChainKnights.Core.Battle
{
    /// <summary>
    /// 의뢰 결과 평가 (보여 주기만 하고 보상에는 영향이 없다).
    /// 추가 목표 세 개(체인 3 이상, 아무도 쓰러지지 않기, 제한 턴 안에)를 몇 개 이뤘는지로 C·B·A·S를 매기고,
    /// 셋 다 이루고 제한 턴의 절반 안에 끝내면 S+.
    /// 제한 턴은 의뢰마다 다르다 (QuestDef.TurnGoal: 정찰 6, 기사 보스 9, 레이드 12). 기본은 6턴·3턴.
    /// </summary>
    public static class ResultGrade
    {
        public const int ChainGoal = 3;
        public const int TurnGoal = 6;
        public const int SwiftTurns = 3;

        public static readonly string[] Letters = { "C", "B", "A", "S", "S+" };

        /// <summary>S+에 필요한 턴: 제한 턴의 절반(올림). 6 → 3, 9 → 5, 12 → 6.</summary>
        public static int SwiftFor(int turnGoal) => (turnGoal + 1) / 2;

        /// <summary>추가 목표를 이뤘는지: [체인, 생존, 턴].</summary>
        public static bool[] Missions(int turns, bool allAlive, int bestChain, int turnGoal = TurnGoal)
            => new[] { bestChain >= ChainGoal, allAlive, turns <= turnGoal };

        /// <summary>0(C) ~ 4(S+). 졌으면 -1.</summary>
        public static int Grade(bool victory, int turns, bool allAlive, int bestChain, int turnGoal = TurnGoal)
        {
            if (!victory)
                return -1;
            int met = Missions(turns, allAlive, bestChain, turnGoal).Count(m => m);
            return met == 3 && turns <= SwiftFor(turnGoal) ? 4 : met;
        }
    }
}
