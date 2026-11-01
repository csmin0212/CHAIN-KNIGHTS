using System.Linq;

namespace ChainKnights.Core.Battle
{
    /// <summary>
    /// 의뢰 결과 평가 (보여 주기만 하고 보상에는 영향이 없다).
    /// 추가 목표 세 개(체인 3 이상, 아무도 쓰러지지 않기, 6턴 안에)를 몇 개 이뤘는지로 C·B·A·S를 매기고,
    /// 셋 다 이루고 3턴 안에 끝내면 S+.
    /// </summary>
    public static class ResultGrade
    {
        public const int ChainGoal = 3;
        public const int TurnGoal = 6;
        public const int SwiftTurns = 3;

        public static readonly string[] Letters = { "C", "B", "A", "S", "S+" };

        /// <summary>추가 목표를 이뤘는지: [체인, 생존, 턴].</summary>
        public static bool[] Missions(int turns, bool allAlive, int bestChain)
            => new[] { bestChain >= ChainGoal, allAlive, turns <= TurnGoal };

        /// <summary>0(C) ~ 4(S+). 졌으면 -1.</summary>
        public static int Grade(bool victory, int turns, bool allAlive, int bestChain)
        {
            if (!victory)
                return -1;
            int met = Missions(turns, allAlive, bestChain).Count(m => m);
            return met == 3 && turns <= SwiftTurns ? 4 : met;
        }
    }
}
