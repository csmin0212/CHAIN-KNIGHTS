using System.Collections.Generic;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;

namespace ChainKnights.Core.Town
{
    /// <summary>
    /// 프롤로그 대사 (Docs/설계_프롤로그.md): 네 사람의 아침 → 게시판의 쪽지 한 장 → 접수대 등록 → 첫 정찰 → 귀환.
    /// 글은 키로 둔다 ("@pro.board.1" → StoryKorean / strings.en.json). 대표마다 다른 줄은 같은 키 뒤에 .warrior 등.
    /// 말하는 사람: "narr"(내레이션), "hero"(대표), 네 영웅의 직업 키("warrior" 등, 대표면 왼쪽 자리), NPC 키.
    /// 다음 노드 "?조건|참|거짓"은 화면 쪽이 판단한다 (job:warrior · won · warmth>=2 · flag:표식, 앞에 !는 아님, &로 잇는다). "!askname"은 파티 이름 칸.
    /// </summary>
    public static partial class TownScript
    {
        private static readonly Job[] HeroJobs = { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };

        private static Dictionary<Job, string> Variants(string key)
        {
            Dictionary<Job, string> map = null;
            foreach (var job in HeroJobs)
            {
                string variant = key + "." + job.ToString().ToLowerInvariant();
                if (StoryKorean.Table.ContainsKey(variant))
                    (map ??= new Dictionary<Job, string>())[job] = "@" + variant;
            }
            return map;
        }

        /// <summary>키로 쓴 한 줄. only를 주면 그 직업이 대표일 때만 나온다.</summary>
        private static DialogueNode K(this DialogueNode node, string speaker, string key, string expression = "", Job? only = null)
        {
            node.Lines.Add(new DialogueLine { Speaker = speaker, Text = "@" + key, Expression = expression, ByHero = Variants(key), Only = only });
            return node;
        }

        private static DialogueNode PickK(this DialogueNode node, string key, string next, string effect = null)
        {
            node.Choices.Add(new DialogueChoice { Text = "@" + key, Next = next, Effect = effect });
            return node;
        }

        private static void BuildPrologue()
        {
            // ───────── 아침의 대화 (아침의 글 다음, 그 자리 사람과) ─────────
            N("pro.m.warrior", null, "flag:pro:morning")
                .K("olga", "pro.m.warrior.1").K("olga", "pro.m.warrior.2").K("hero", "pro.m.warrior.3")
                .K("olga", "pro.m.warrior.4").K("olga", "pro.m.warrior.5").K("olga", "pro.m.warrior.6").K("hero", "pro.m.warrior.7");
            N("pro.m.guardian", null, "flag:pro:morning")
                .K("born", "pro.m.guardian.1").K("hero", "pro.m.guardian.2").K("born", "pro.m.guardian.3")
                .K("born", "pro.m.guardian.4").K("born", "pro.m.guardian.5").K("born", "pro.m.guardian.6").K("hero", "pro.m.guardian.7");
            N("pro.m.mage", null, "flag:pro:morning")
                .K("innkeeper", "pro.m.mage.1").K("hero", "pro.m.mage.2").K("innkeeper", "pro.m.mage.3")
                .K("hero", "pro.m.mage.4").K("innkeeper", "pro.m.mage.5").K("innkeeper", "pro.m.mage.6").K("hero", "pro.m.mage.7");
            N("pro.m.priest", null, "flag:pro:morning")
                .K("granny", "pro.m.priest.1").K("granny", "pro.m.priest.2").K("granny", "pro.m.priest.3")
                .K("hero", "pro.m.priest.4").K("granny", "pro.m.priest.5").K("granny", "pro.m.priest.6");

            // ───────── 게시판 앞: 쪽지 한 장에 손 넷 ─────────
            N("pro.board", "pro.names")
                .K("narr", "pro.board.1").K("narr", "pro.board.2").K("narr", "pro.board.3")
                // 꿈의 「약속」 잔향 (얼굴은 기억 못 한다)
                .K("narr", "pro.board.3b").K("hero", "pro.board.3c")
                .K("warrior", "pro.board.4").K("guardian", "pro.board.5").K("mage", "pro.board.6").K("priest", "pro.board.7")
                .K("clerk", "pro.board.8").K("clerk", "pro.board.9").K("mage", "pro.board.10")
                .K("clerk", "pro.board.11").K("clerk", "pro.board.12", "smile")
                .K("narr", "pro.board.13").K("priest", "pro.board.14");
            N("pro.names", "?job:warrior|pro.desk.g|pro.desk.o")
                .K("warrior", "pro.names.1").K("guardian", "pro.names.2").K("mage", "pro.names.3").K("priest", "pro.names.4")
                .K("mage", "pro.names.5").K("guardian", "pro.names.6").K("priest", "pro.names.7");

            // ───────── 접수대 ─────────
            N("pro.desk.g")
                .K("clerk", "pro.desk.g.1").K("clerk", "pro.desk.g.2", "smile").K("hero", "pro.desk.g.3")
                .K("clerk", "pro.desk.g.4").K("clerk", "pro.desk.g.5")
                .PickK("pro.desk.g.c1", "pro.reg")
                .PickK("pro.desk.g.c2", "pro.desk.g.f", "warmth");
            N("pro.desk.g.f", "pro.reg").K("clerk", "pro.desk.g.f1").K("clerk", "pro.desk.g.f2");
            N("pro.desk.o")
                .K("clerk", "pro.desk.o.1").K("clerk", "pro.desk.o.2", "smile")
                .PickK("pro.desk.o.c1", "pro.reg")
                .PickK("pro.desk.o.c2", "pro.desk.n", "warmth");
            N("pro.desk.n", "pro.reg").K("clerk", "pro.desk.n.1").K("clerk", "pro.desk.n.2", "trouble");

            // ───────── 등록: 파티 이름 → 도장 ─────────
            N("pro.reg", "!askname")
                .K("clerk", "pro.reg.1").K("clerk", "pro.reg.2").K("narr", "pro.reg.3").K("clerk", "pro.reg.4");
            N("pro.reg.again", "!askname").K("clerk", "pro.reg.again");
            N("pro.name.clerk", "pro.reg.again").K("clerk", "pro.name.clerk.1", "trouble").K("clerk", "pro.name.clerk.2", "trouble");
            N("pro.name.master", "pro.reg.again").K("clerk", "pro.name.master.1");
            N("pro.name.plain", "pro.stamp").K("clerk", "pro.name.plain.1").K("clerk", "pro.name.plain.2", "smile");
            N("pro.name.hero", "pro.stamp").K("mage", "pro.name.hero.1").K("clerk", "pro.name.hero.2", "smile");
            N("pro.stamp", "pro.stamp2").K("clerk", "pro.stamp.1").K("clerk", "pro.stamp.2");
            N("pro.stamp2", "pro.follow", "stamp:reg|flag:pro:registered")
                .K("narr", "pro.stamp2.1").K("clerk", "pro.stamp2.2").K("clerk", "pro.stamp2.3")
                .K("hero", "pro.stamp2.4").K("clerk", "pro.stamp2.5", "smile");

            // ───────── 따라나서기 · 보급 → 출격 ─────────
            N("pro.follow")
                .K("clerk", "pro.follow.1").K("clerk", "pro.follow.2")
                .PickK("pro.follow.c1", "pro.follow.new", "warmth")
                .PickK("pro.follow.c2", "pro.follow.short", "flag:pro:short")
                .PickK("pro.follow.c3", "pro.follow.tease", "warmth");
            N("pro.follow.new", "pro.supply").K("clerk", "pro.follow.new.1").K("clerk", "pro.follow.new.2", "smile");
            N("pro.follow.short", "pro.supply").K("clerk", "pro.follow.short.1").K("clerk", "pro.follow.short.2");
            N("pro.follow.tease", "pro.supply").K("clerk", "pro.follow.tease.1").K("clerk", "pro.follow.tease.2", "smile").K("clerk", "pro.follow.tease.3", "smile");
            N("pro.supply", null, "accept:clerk-0|sortie:start-1|flag:pro:board")
                .K("clerk", "pro.supply.1").K("clerk", "pro.supply.2").K("hero", "pro.supply.3").K("clerk", "pro.supply.4", "smile");

            // ───────── 귀환 (정산 뒤 길드 홀) ─────────
            N("pro.return", "?won|pro.ret.w|pro.ret.l");
            N("pro.ret.w", "pro.ret.w2")
                .K("clerk", "pro.ret.w.1").K("clerk", "pro.ret.w.2").K("clerk", "pro.ret.w.3", "smile")
                .K("hero", "pro.ret.w.4", only: Job.Priest).K("hero", "pro.ret.w.5", only: Job.Mage);
            N("pro.ret.w2", "?warmth>=2|pro.ret.warm|pro.ret.plain", "stamp:return")
                .K("narr", "pro.ret.w2.1").K("clerk", "pro.ret.w2.2").K("hero", "pro.ret.w2.3")
                .K("clerk", "pro.ret.w2.4", only: Job.Warrior);
            N("pro.ret.plain", "pro.ret.born").K("clerk", "pro.ret.plain.1");
            N("pro.ret.warm", "pro.gift").K("clerk", "pro.ret.warm.1", "smile");
            N("pro.gift", "pro.gift2").K("clerk", "pro.gift.1", "trouble").K("narr", "pro.gift.2");
            N("pro.gift2", "pro.ret.born", "item:bookmark")
                .K("clerk", "pro.gift2.1").K("hero", "pro.gift2.2").K("clerk", "pro.gift2.3", "trouble").K("clerk", "pro.gift2.4", "smile");
            N("pro.ret.born", null, "report:clerk-0|flag:q:born-1:done|flag:pro:done").K("clerk", "pro.ret.born.1");
            N("pro.ret.l", "pro.ret.l2").K("clerk", "pro.ret.l.1").K("clerk", "pro.ret.l.2");
            N("pro.ret.l2", null, "stamp:return|flag:pro:returned").K("clerk", "pro.ret.l2.1").K("clerk", "pro.ret.l2.2", "smile");

            // ───────── 접수원 의뢰 「길목 정찰」 (clerk-0) ─────────
            // 프롤로그 중이면 게시판 장면으로, 아니면(프롤로그 없이 시작한 저장) 짧게 권한다
            N("clerk-0.offer", "?flag:pro:start|pro.board|clerk-0.offer.plain");
            N("clerk-0.offer.plain")
                .K("clerk", "clerk0.offer.1").K("clerk", "clerk0.offer.2")
                .PickK("clerk0.wait.c1", "clerk-0.go", "accept:clerk-0")
                .PickK("clerk0.wait.c2", "clerk-0.later");
            N("clerk-0.wait")
                .K("clerk", "clerk0.wait.1")
                .PickK("clerk0.wait.c1", "clerk-0.go")
                .PickK("clerk0.wait.c2", "clerk-0.later");
            N("clerk-0.go", null, "sortie:start-1").K("clerk", "pro.supply.4", "smile");
            N("clerk-0.later").K("clerk", "clerk0.later.1");
            // 이기고 돌아와 접수대에 먼저 말을 걸면 귀환 장면 그대로
            N("clerk-0.report", "?won|pro.ret.w|pro.ret.l");

            // ───────── 보른: 귀환 뒤 처음이면 접수원 얘기부터 ─────────
            N("born-2.offer", "?flag:pro:start&!flag:born:met|born-2.meet|born-2.offer.plain");
            N("born-2.meet", "born-2.offer.plain", "flag:born:met")
                .K("born", "pro.born.1").K("born", "pro.born.2").K("born", "pro.born.3")
                .K("born", "pro.born.4", only: Job.Guardian).K("born", "pro.born.5");

            // ───────── 할머니 (우물가) ─────────
            N("granny.talk").K("granny", "granny.talk.1").K("granny", "granny.talk.2");
            N("granny.if.q:clerk-0:done", null, "flag:seen:q:clerk-0:done:granny")
                .K("granny", "granny.done.1").K("granny", "granny.done.2").K("granny", "granny.done.3");
        }
    }
}
