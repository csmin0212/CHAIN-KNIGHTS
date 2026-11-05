using System;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;

namespace ChainKnights.Core.Town
{
    /// <summary>대사 한 줄. Speaker는 NPC 키 또는 "hero"(대표 캐릭터). ByHero에 있으면 그 직업의 대표에게는 그 줄을 쓴다.</summary>
    public sealed class DialogueLine
    {
        public string Speaker;
        public string Expression = "";
        public string Text;
        public Dictionary<Job, string> ByHero;

        public string For(Job hero) => ByHero != null && ByHero.TryGetValue(hero, out var t) ? t : Text;
    }

    public sealed class DialogueChoice
    {
        public string Text;
        public string Next;
        public string Effect;
        public Dictionary<Job, string> ByHero;
        /// <summary>이 직업의 대표에게만 보이는 선택지 (null이면 모두).</summary>
        public Job? Only;

        public string For(Job hero) => ByHero != null && ByHero.TryGetValue(hero, out var t) ? t : Text;
    }

    /// <summary>대화 노드: 줄 몇 개 → 선택지 또는 다음 노드. Effect는 노드에 들어올 때 적용한다.</summary>
    public sealed class DialogueNode
    {
        public string Id;
        public List<DialogueLine> Lines = new List<DialogueLine>();
        public List<DialogueChoice> Choices = new List<DialogueChoice>();
        public string Next;
        public string Effect;
    }

    /// <summary>
    /// 마을 대사. 규칙은 Docs/대사_지침.md: 입말, 사람마다 걱정 하나, 설명 대신 반응, 대표별 덮어쓰기는 첫인사·마지막·선택지 반응만.
    /// 효과 문자열: accept:&lt;townQuest&gt; · report:&lt;townQuest&gt; · gold:N · mat:N · token:N · flag:&lt;name&gt; · trade:matN:goldN · spar:&lt;npc&gt; · hint:&lt;map&gt; · shake
    /// </summary>
    public static class TownScript
    {
        private static readonly Dictionary<string, DialogueNode> nodes = new Dictionary<string, DialogueNode>();

        public static DialogueNode Get(string id) => nodes.TryGetValue(id, out var n) ? n : null;
        public static IEnumerable<DialogueNode> All => nodes.Values;

        private static DialogueNode N(string id, string next = null, string effect = null)
        {
            var node = new DialogueNode { Id = id, Next = next, Effect = effect };
            nodes[id] = node;
            return node;
        }

        private static DialogueNode Say(this DialogueNode node, string speaker, string text, string expression = "")
        {
            node.Lines.Add(new DialogueLine { Speaker = speaker, Text = text, Expression = expression });
            return node;
        }

        /// <summary>NPC 줄인데 대표에 따라 말이 바뀌는 것 (호칭 등).</summary>
        private static DialogueNode SayTo(this DialogueNode node, string speaker, string fallback, params (Job job, string text)[] byHero)
        {
            node.Lines.Add(new DialogueLine { Speaker = speaker, Text = fallback, ByHero = byHero.ToDictionary(x => x.job, x => x.text) });
            return node;
        }

        private static DialogueNode Hero(this DialogueNode node, string fallback, params (Job job, string text)[] byHero)
        {
            node.Lines.Add(new DialogueLine { Speaker = "hero", Text = fallback, ByHero = byHero.ToDictionary(x => x.job, x => x.text) });
            return node;
        }

        private static DialogueNode Pick(this DialogueNode node, string text, string next, string effect = null, Job? only = null)
        {
            node.Choices.Add(new DialogueChoice { Text = text, Next = next, Effect = effect, Only = only });
            return node;
        }

        /// <summary>NPC에게 「말 걸기」를 했을 때 시작할 노드.</summary>
        public static string StartFor(TownNpc npc, PlayerProfile profile, Job hero)
        {
            var q = TownProgress.CurrentQuest(profile, npc.Key);
            if (q != null)
            {
                if (!TownProgress.Accepted(profile, q)) return q.OfferNode;
                if (TownProgress.Cleared(profile, q)) return q.ReportNode;
                return q.WaitNode;
            }
            var reaction = PendingReaction(npc, profile);
            if (reaction != null)
                return reaction;
            bool allDone = TownData.Quests.Where(x => x.Npc == npc.Key).All(x => TownProgress.Reported(profile, x));
            if (allDone && TownData.Quests.Any(x => x.Npc == npc.Key) && nodes.ContainsKey(npc.Key + ".after"))
                return npc.Key + ".after";
            return npc.Key + ".talk";
        }

        /// <summary>「{npc}.if.{표식}」 노드: 그 표식이 있고 아직 안 들은 사람이면 한 번 (노드 효과로 seen:{표식}:{npc}를 찍는다). 없으면 null.</summary>
        public static string PendingReaction(TownNpc npc, PlayerProfile profile)
        {
            foreach (var node in nodes.Values)
                if (node.Id.StartsWith(npc.Key + ".if."))
                {
                    string flag = node.Id.Substring(npc.Key.Length + 4);
                    if (TownProgress.Has(profile, flag) && !TownProgress.Has(profile, "seen:" + flag + ":" + npc.Key))
                        return node.Id;
                }
            return null;
        }

        /// <summary>마을 이야기 한 토막 (도감 페이지): 대표의 한마디와 그 자리의 한 줄.</summary>
        public static (string hero, string place) EggLines(TownThing egg, Job hero)
        {
            var node = egg?.Node != null ? Get(egg.Node) : null;
            if (node == null) return ("", "");
            var mine = node.Lines.FirstOrDefault(l => l.Speaker == "hero");
            var there = node.Lines.FirstOrDefault(l => l.Speaker != "hero");
            return (mine?.For(hero) ?? "", there?.For(hero) ?? "");
        }

        /// <summary>「살펴보기」 한 줄 (대표 캐릭터의 눈으로).</summary>
        public static string Observe(string npcKey, Job hero)
        {
            switch (npcKey)
            {
                case "clerk": return hero == Job.Mage ? "도장 찍는 손이 빠르다. 하루에 몇 번이나 찍을까." : "접수대 뒤 서류가 산처럼 쌓였는데, 손은 쉬지 않는다.";
                case "harley": return hero == Job.Guardian ? "값표가 지워진 자리가 있다. 흥정하라는 뜻이다." : "앞치마 주머니가 두둑하다. 장사가 잘되나 보다.";
                case "olga": return hero == Job.Priest ? "숄 끝이 닳았다. 오래 둘렀나 보다." : "지팡이를 짚고도 등이 꼿꼿하다.";
                case "pip": return "나무칼 손잡이에 끈을 감아 놨다. 누가 해 준 걸까.";
                case "born": return hero == Job.Warrior ? "창을 쥔 손에 굳은살. 쓸 줄 아는 사람이다." : "흉갑에 긁힌 자국이 많다. 전부 오래된 거다.";
                case "ines": return hero == Job.Mage ? "화살 깃이 셋 다 색이 다르다. 주운 걸 쓰는구나." : "활시위를 자꾸 만진다. 손이 심심한 사람.";
                case "farmer": return hero == Job.Guardian ? "장화에 흙이 마르지 않았다. 매일 나가는 사람이다." : "밭을 자꾸 돌아본다.";
                case "guard": return hero == Job.Warrior ? "창 잡은 손이 떨린다. 첫 임무구나." : "관문 쪽을 자꾸 본다.";
                case "innkeeper": return hero == Job.Mage ? "장부를 외우고 있다. 글자보다 사람을 기억하는 쪽." : "카운터 밑에 담요가 있다. 밤새 손님을 기다리나 보다.";
                case "shopkeeper": return hero == Job.Priest ? "상자를 열 때마다 조금 긴장한다." : "증표를 세는 손이 빠르다.";
                case "smith": return hero == Job.Warrior ? "팔뚝 흉터가 화상이다. 오래된 것." : "말보다 망치가 많다.";
                case "hermit": return hero == Job.Priest ? "찻잔이 둘이다. 누굴 기다리나." : "무릎을 자꾸 문지른다.";
                case "scholar": return hero == Job.Mage ? "필기가 세 권째다. 하루 종일 쓰는 사람." : "손끝이 잉크투성이다.";
                case "hunter": return hero == Job.Warrior ? "활시위가 새것이다. 요즘 많이 쏘는 중." : "언덕 위 나무를 자꾸 올려다본다.";
                default: return "별다른 건 없다.";
            }
        }

        static TownScript()
        {
            // 호흡: 창 하나에 한 호흡 (20자 안팎). 외침·머뭇거림은 따로 한 줄. 대표별 목소리는 Docs/대사_지침.md 4절.

            // ───────── 마르그리트 (접수원) ─────────
            N("clerk.talk")
                .Say("clerk", "오늘 할 일요?")
                .Say("clerk", "게시판에 새 의뢰가 붙었어요.")
                .Say("clerk", "접수대에서 보여 드릴게요.")
                .Hero("응, 볼게.", (Job.Warrior, "바로 가지."), (Job.Guardian, "고맙습니다. 바로 보죠."), (Job.Mage, "또 구골이겠죠. 뭐, 금방 끝낼게요."), (Job.Priest, "네. 고마워요."));
            N("clerk-boss.offer")
                .Say("clerk", "돌아오셨네요. 다친 데는요?")
                .Say("clerk", "…네, 됐어요.")
                .Say("clerk", "보른 씨 말로는, 성문 밖 구골 뒤에 기사가 하나 있대요.")
                .Say("clerk", "보어스라고. 길드에서 토벌 의뢰를 냈어요.")
                .Hero("기사가 왜 구골을 끌고 다녀?", (Job.Warrior, "기사? 그럼 넷이 가면 되겠네."), (Job.Guardian, "기사가 구골을 부린다… 기사의 도리가 아니군요."), (Job.Mage, "구골이 내려온 이유가 그거였군요. 역시 제 짐작대로."), (Job.Priest, "다친 분은 없죠? …다행이에요."))
                .Pick("받을게요.", "clerk-boss.accepted", "accept:clerk-boss")
                .Pick("준비 좀 하고 올게요.", "clerk-boss.later");
            N("clerk-boss.accepted")
                .Say("clerk", "접수할게요. 「기사 토벌」에 올려 두었어요.")
                .Say("clerk", "3턴마다 전체 공격이 온대요.")
                .Say("clerk", "방어 카드 한 장은 꼭요.")
                .Hero("알았어.", (Job.Warrior, "방어는 이사한테 맡기지."), (Job.Guardian, "방어는 제 몫입니다."), (Job.Mage, "전체 공격 정도야. 제가 있잖아요."), (Job.Priest, "회복은 제가 맡을게요."));
            N("clerk-boss.later")
                .Say("clerk", "그러세요. 의뢰서는 안 도망가요.");
            N("clerk-boss.wait")
                .Say("clerk", "보어스 의뢰, 아직이시죠?")
                .Say("clerk", "덱은 여관에서 다시 짤 수 있어요.");
            N("clerk-boss.report")
                .Say("clerk", "……돌아오셨네요.", "smile")
                .Say("clerk", "전부요?")
                .Say("clerk", "기사 보어스 토벌, 접수 완료로 올릴게요.")
                .Say("clerk", "길드장이 보수를 더 얹으라고 하셨어요.")
                .Say("clerk", "받으세요.")
                .Hero("…고마워.", (Job.Warrior, "다음엔 더 센 놈으로."), (Job.Guardian, "과분합니다. 길드장께 전해 주세요."), (Job.Mage, "당연한 결과죠. 제가 있었으니까."), (Job.Priest, "다들 무사해서 다행이에요."))
                .Say("clerk", "해안 쪽에서도 연락이 왔어요.", "smile")
                .Say("clerk", "다음은 거기예요.", "smile");
            nodes["clerk-boss.report"].Effect = "report:clerk-boss";
            N("clerk.after")
                .Say("clerk", "해안 쪽 의뢰가 올라와 있어요.", "smile")
                .Say("clerk", "게시판 보고 가세요.");

            // ───────── 할리 (상인) ─────────
            N("harley.talk")
                .Say("harley", "어, 길드 쪽 사람이구먼.")
                .Say("harley", "재료 남으면 들고 와. 골드로 쳐 줄게.")
                .Say("harley", "…비싸게는 못 쳐 주고.")
                .Hero("알았어요.", (Job.Warrior, "재료보다 칼 갈 데는 없어?"), (Job.Guardian, "값은 정직하게만 매겨 주세요."), (Job.Mage, "비싸게 못 쳐 준다니. 보는 눈이 없으시네."), (Job.Priest, "네. 생기면 들를게요."));
            N("harley.trade")
                .Say("harley", "뭐 바꿀래?")
                .Say("harley", "강화 재료 다섯에 골드 사백. 딱 그 값이야.")
                .Pick("재료 5 → 골드 400", "harley.trade.done", "trade:mat5:gold400")
                .Pick("(흥정) 사백은 좀… 육백.", "harley.haggle", null, Job.Guardian)
                .Pick("다음에.", "harley.trade.no");
            N("harley.trade.done")
                .Say("harley", "자, 받아.")
                .Say("harley", "또 생기면 들고 오고.");
            N("harley.trade.no")
                .Say("harley", "에이, 구경만 하고 가네.");
            N("harley.haggle")
                .Say("harley", "육백? 이사 너…")
                .Say("harley", "아버지 닮았다. 오백오십. 더는 안 돼.")
                .Hero("…오백오십. 좋아.", (Job.Guardian, "오백오십. 정당한 값입니다. 다음엔 육백이고요."))
                .Pick("재료 5 → 골드 550", "harley.trade.done", "trade:mat5:gold550")
                .Pick("됐어, 그냥 둘게.", "harley.trade.no");

            // ───────── 올가 (촌장) ─────────
            N("olga.talk")
                .Say("olga", "왔구나. 밥은 먹었니.")
                .Say("olga", "…성문 밖이 시끄럽단다.")
                .Say("olga", "보른이가 밤낮으로 서 있어.")
                .Hero("보른 아저씨한테 가 볼게요.", (Job.Warrior, "제가 가면 돼요."), (Job.Guardian, "문지기 혼자 두면 안 되죠. 제가 가겠습니다."), (Job.Mage, "밤낮으로요? 제가 가면 금방 끝날 텐데."), (Job.Priest, "촌장님은 좀 쉬세요. 제가 가 볼게요."));
            N("olga.comfort")
                .Say("olga", "……셀린이구나.")
                .Say("olga", "늙은이 걱정은 하지 말거라.")
                .Say("olga", "……그래, 잠을 못 잤다.", "smile")
                .Say("olga", "성문 밖 소리가 밤마다 들려서.")
                .Say("olga", "네가 그리 말해 주니 좀 낫구나.")
                .Say("olga", "이거, 받아 두거라.")
                .Say("olga", "길드에서 쓰는 증표란다.")
                .Say("olga", "옛날 것이지만 아직 통할 게야.");
            nodes["olga.comfort"].Effect = "flag:comfort:olga|token:1";
            N("olga.comfort.again")
                .Say("olga", "오늘은 잘 잤단다.", "smile")
                .Say("olga", "고맙다, 셀린.");
            N("olga.inquire")
                .Say("olga", "뤼미에르, 네가 묻는 건 늘 엉뚱하구나.")
                .Say("olga", "…광장 돌 사이에 뭐가 있냐고?")
                .Say("olga", "옛날에 아이들이 거기다 뭘 숨기곤 했지.")
                .Say("olga", "계단 아래 자갈이 색이 다른 데가 있을 게다.");
            nodes["olga.inquire"].Effect = "hint:plaza";

            // ───────── 핍 (아이) ─────────
            N("pip.talk")
                .SayTo("pip", "형! 아니 누나! 아니…", (Job.Warrior, "형!"), (Job.Guardian, "기사님!"), (Job.Mage, "누나!"), (Job.Priest, "누나!"))
                .Say("pip", "고양이 봤어? 노란 거.")
                .Say("pip", "아까 저쪽으로 갔는데.")
                .Hero("고양이? 못 봤는데.", (Job.Warrior, "고양이보다 칼 연습이나 해."), (Job.Guardian, "고양이는 못 봤다. 찾으면 데려오마."), (Job.Mage, "노란 고양이. 시장 쪽이겠네. 척 보면 알지."), (Job.Priest, "못 봤어. 찾으면 알려 줄게."));
            N("pip.comfort")
                .Say("pip", "…그 고양이 우리 집 거였단 말이야.")
                .Say("pip", "아빠가 성문 밖 나간 다음부터 안 들어와.")
                .Say("pip", "셀린 누나…")
                .Say("pip", "아빠 돌아오겠지?")
                .Hero("응. 돌아올 거야.", (Job.Priest, "응. 꼭."))
                .Hero("……", (Job.Priest, "그때까지 고양이는 누나가 같이 찾아 줄게."))
                .Say("pip", "……응!", "smile");
            nodes["pip.comfort"].Effect = "flag:comfort:pip";
            N("pip.comfort.again")
                .Say("pip", "누나!", "smile")
                .Say("pip", "고양이 시장 쪽에서 봤어!", "smile");

            // ───────── 보른 (문지기) ─────────
            N("born.talk")
                .Say("born", "…또 나가게?")
                .Say("born", "요즘 성문 밖이 영 시끄러워.")
                .Say("born", "구골 녀석들이 길목까지 내려왔다니까.");
            N("born-1.offer")
                .Say("born", "…또 나가게?")
                .Say("born", "요즘 성문 밖이 영 시끄러워.")
                .Say("born", "구골 녀석들이 길목까지 내려왔다니까.")
                .Say("born", "가려면 둘 이상 데리고 가. 아니, 넷이면 더 좋고.")
                .Say("born", "길목 정찰이나 한 번 돌아 줘.")
                .Hero("정찰이라.", (Job.Warrior, "둘 이상? 넷이면 되겠네. 가자."), (Job.Guardian, "길목이라면 마을 사람들이 다니는 길이죠. 맡겠습니다."), (Job.Mage, "구골이 괜히 내려왔겠어요? 위에서 뭔가 밀어낸 거죠."), (Job.Priest, "다친 분은 없죠? …저희가 보고 올게요."))
                .Pick("맡을게.", "born-1.accepted", "accept:born-1")
                .Pick("보수부터 얘기하자.", "born-1.pay")
                .Pick("(이사를 본다) 네가 말해 봐.", "born-1.isa", null, Job.Warrior);
            N("born-1.pay")
                .Say("born", "보수? 흠.")
                .Say("born", "길드 보수는 길드가 주고, 나는 내 주머니에서 조금 얹지.")
                .Say("born", "됐어?")
                .Pick("됐어. 맡을게.", "born-1.accepted", "accept:born-1")
                .Pick("생각해 볼게.", "born-1.later");
            N("born-1.isa")
                .Say("born", "이사? 그 녀석은 말이 너무 바르지.")
                .Say("born", "…알았다, 알았어.")
                .Say("born", "길 그려 줄 테니 정찰이나 해 와.")
                .Pick("맡을게.", "born-1.accepted", "accept:born-1");
            N("born-1.accepted")
                .Say("born", "흠. 게시판에 「구골 정찰」로 올려 뒀을 거야.")
                .Say("born", "끝나면 나한테 와. 길드 말고 나한테.");
            N("born-1.later")
                .Say("born", "그러든가.")
                .Say("born", "구골은 안 기다려 주지만.");
            N("born-1.wait")
                .Say("born", "정찰은?")
                .Say("born", "…아직이군. 게시판에 「구골 정찰」 그대로 있어.");
            N("born-1.report")
                .Say("born", "돌아왔군.")
                .Say("born", "…둘 다 멀쩡해? 셋? 넷? 흠.")
                .Say("born", "길목이 조용해졌어. 약속한 거다, 받아.")
                .Hero("고마워.", (Job.Warrior, "다음은?"), (Job.Guardian, "약속을 지키시는군요. 저도 지키겠습니다."), (Job.Mage, "뒤에 뭐가 있어요. …저니까 알아낸 거죠."), (Job.Priest, "아저씨도 좀 쉬세요."))
                .Say("born", "…본진이 있다.")
                .Say("born", "소탕까지 해 줄 거면 다시 와.");
            nodes["born-1.report"].Effect = "report:born-1";
            N("born-2.offer")
                .Say("born", "구골 본진 말이야. 세 무리쯤 돼.")
                .Say("born", "마지막 놈들은 단단하고.")
                .Say("born", "할 거면 지금이 좋아. 놈들이 더 내려오기 전에.")
                .Pick("소탕하지.", "born-2.accepted", "accept:born-2")
                .Pick("준비하고 올게.", "born-1.later");
            N("born-2.accepted")
                .Say("born", "「구골 소탕」이다.")
                .Say("born", "…셋째 무리는 조심해. 내가 봤어.");
            N("born-2.wait")
                .Say("born", "소탕은 아직이지.")
                .Say("born", "서두르진 마. 죽으면 소탕이고 뭐고 없어.");
            N("born-2.report")
                .Say("born", "……조용하군.", "smile")
                .Say("born", "진짜로.")
                .Say("born", "이네스가 널 찾더라. 들판 쪽에 있을 거야.")
                .Say("born", "사냥꾼인데, 말은 없어도 쓸모는 있는 녀석이야.")
                .Hero("이네스?", (Job.Warrior, "사냥꾼이면 대련 상대로 좋겠는데."), (Job.Guardian, "찾아뵙겠습니다. 부탁이면 들어야죠."), (Job.Mage, "말이 없는 사람이 쓸모가 있다라. 아저씨 얘기 같네요."), (Job.Priest, "들판이요. 가 볼게요."));
            nodes["born-2.report"].Effect = "report:born-2";
            N("born.after")
                .Say("born", "성문 밖은 이제 됐어.")
                .Say("born", "…고맙다는 말은 한 번만 한다.")
                .Say("born", "고맙다.");
            N("born.spar")
                .Say("born", "대련? 나하고?")
                .Say("born", "…흠. 창은 안 쓴다. 진짜로 하면 네가 다쳐.")
                .Pick("해 보자.", "born.spar.go", "spar:born")
                .Pick("다음에.", "born.spar.no");
            N("born.spar.go")
                .Say("born", "좋아. 봐주는 건 없다.");
            N("born.spar.no")
                .Say("born", "그래. 그게 현명하지.");

            // ───────── 이네스 (사냥꾼) ─────────
            N("ines.talk")
                .Say("ines", "……보른이 보냈나.")
                .Say("ines", "…그래.");
            N("ines-1.offer")
                .Say("ines", "……보른이 보냈나.")
                .Say("ines", "숲에 요정이 는다. 강화 재료를 떨구는 놈들.")
                .Say("ines", "몇 마리 잡아 와라.")
                .Say("ines", "내가 쓸 게 아니다. 네 카드에 쓸 거다.")
                .Hero("요정 사냥이라.", (Job.Warrior, "요정? 그런 것도 때려?"), (Job.Guardian, "해를 끼치는 것이라면. 알겠습니다."), (Job.Mage, "요정이 왜 느는지는 제가 가 보면 알겠죠."), (Job.Priest, "…다치게 하고 싶진 않은데요."))
                .Pick("가지.", "ines-1.accepted", "accept:ines-1")
                .Pick("나중에.", "ines-1.later");
            N("ines-1.accepted")
                .Say("ines", "……「경험치 던전 초급」.")
                .Say("ines", "게시판에 있다.");
            N("ines-1.later")
                .Say("ines", "…그래.");
            N("ines-1.wait")
                .Say("ines", "……아직이군.");
            N("ines-1.report")
                .Say("ines", "……잡았군.")
                .Say("ines", "재료는 네 거다. 이것도.")
                .Say("ines", "…접수원한테 가 봐라. 기사 얘기가 있다.")
                .Hero("기사?", (Job.Warrior, "드디어 제대로 된 상대네."), (Job.Guardian, "기사라면 제가 상대하죠. 도리에 어긋난 기사라면 더더욱."), (Job.Mage, "구골 뒤에 있던 게 그거군요. 제 추리대로."), (Job.Priest, "기사가… 네. 가 볼게요."));
            nodes["ines-1.report"].Effect = "report:ines-1";
            N("ines.after")
                .Say("ines", "……잘 싸웠다.")
                .Say("ines", "그 말 하려고.");
            N("ines.spar")
                .Say("ines", "……활은 안 쓴다.")
                .Say("ines", "그래도 할 건가.")
                .Pick("하자.", "ines.spar.go", "spar:ines")
                .Pick("아니.", "ines.spar.no");
            N("ines.spar.go")
                .Say("ines", "…좋다.");
            N("ines.spar.no")
                .Say("ines", "……그래.");
            N("ines.inquire")
                .Say("ines", "……들판에 뭐가 있냐고.")
                .Say("ines", "…있다. 동상 뒤, 그리고 길 끝 바위 아래.")
                .Say("ines", "나는 손 안 댄다. 내 거 아니니까.");
            nodes["ines.inquire"].Effect = "hint:field";

            // ───────── 이스터에그 ─────────
            N("egg.cat")
                .Hero("…고양이다.", (Job.Warrior, "…뭘 봐."), (Job.Guardian, "노란 고양이. 핍이 찾던 녀석이군."), (Job.Mage, "흥. 사람 보고 안 도망가네. 보는 눈은 있어서."), (Job.Priest, "아이고, 너 여기 사니?"))
                .Say("cat", "…냐옹.");
            nodes["egg.cat"].Effect = "flag:egg:cat";
            N("egg.compass")
                .Hero("나침반 문양. 북쪽이 길드 홀이다.", (Job.Warrior, "나침반. 뭐, 길 잃을 일은 없겠네."), (Job.Guardian, "나침반. 마을이 길드를 북으로 두었군."), (Job.Mage, "북이 조금 틀어져 있어. …나 말고는 아무도 모르겠지."), (Job.Priest, "나침반이네요. 길을 잃어도 여기로 오면 되겠어요."))
                .Say("compass", "(바늘이 북쪽에서 조금 비켜 있다)");
            nodes["egg.compass"].Effect = "flag:egg:compass";
            N("egg.statue")
                .Hero("구골 동상. 「만지지 마시오」.", (Job.Warrior, "만지지 말라고? …만졌다."), (Job.Guardian, "만지지 마시오. …규칙은 규칙이지."), (Job.Mage, "「만지지 마시오」. 저한테 하는 말은 아니겠죠."), (Job.Priest, "만지지 마시오… 네, 안 만질게요. …조금만."))
                .Say("statue", "(동상이 흔들린다)");
            nodes["egg.statue"].Effect = "flag:egg:statue|shake";

            // ───────── 첫 입장 (올가) ─────────
            N("intro")
                .Say("olga", "왔구나.")
                .Say("olga", "길드 등록은 했고?")
                .Hero("네. 오늘부터예요.", (Job.Warrior, "했어요. 바로 나가도 되죠?"), (Job.Guardian, "했습니다. 이제 길드 사람입니다."), (Job.Mage, "했죠. 당연히."), (Job.Priest, "네. 오늘부터예요."))
                .Say("olga", "…성문 밖이 시끄럽단다.")
                .Say("olga", "보른이가 성문 밖에 있을 게다.")
                .Say("olga", "먼저 들러 보거라.")
                .Hero("알겠어요.", (Job.Warrior, "성문 밖. 바로 가죠."), (Job.Guardian, "알겠습니다. 촌장님은 들어가 계세요."), (Job.Mage, "보른 아저씨요? …금방 끝내고 올게요."), (Job.Priest, "네. 다녀올게요."));
            nodes["intro"].Effect = "flag:intro";

            // ───────── 테오 (농부) ─────────
            N("farmer.talk")
                .Say("farmer", "아, 길드 양반.")
                .Say("farmer", "밭 좀 봐요. 구골이 밟고 지나갔어.")
                .Say("farmer", "…올해는 글렀지 뭐.")
                .Hero("구골이 여기까지요?", (Job.Warrior, "밟은 놈 어디로 갔어요?"), (Job.Guardian, "피해는 길드에 올리세요. 제가 전하겠습니다."), (Job.Mage, "밭이 문제가 아니라, 왜 내려왔는지가 문제죠."), (Job.Priest, "다치신 데는 없고요?"));
            N("farmer-1.offer")
                .Say("farmer", "보른 양반이 정찰 다녀왔다며?")
                .Say("farmer", "그럼 본진도 알겠네.")
                .Say("farmer", "밭 또 밟히기 전에 좀 쓸어 줘요.")
                .Say("farmer", "품삯은 내가 따로 챙길게.")
                .Hero("알았어요.", (Job.Warrior, "쓸어 주지. 어디야?"), (Job.Guardian, "맡겠습니다. 밭은 지키셔야죠."), (Job.Mage, "품삯은 많이 주셔야 해요. 제가 가니까."), (Job.Priest, "네. 밭은 저희가 지킬게요."))
                .Pick("맡을게요.", "farmer-1.accepted", "accept:farmer-1")
                .Pick("보른 아저씨한테 먼저 갈게요.", "farmer-1.later");
            N("farmer-1.accepted")
                .Say("farmer", "고마워요.")
                .Say("farmer", "끝나면 우물가로 와요. 거기 있을 테니.");
            N("farmer-1.later")
                .Say("farmer", "그래요. 밭은 안 도망가지.")
                .Say("farmer", "…구골은 오지만.");
            N("farmer-1.wait")
                .Say("farmer", "아직이지?")
                .Say("farmer", "서두르진 말아요. 다치면 그게 더 손해니까.");
            N("farmer-1.report")
                .Say("farmer", "…조용하네.", "smile")
                .Say("farmer", "밭 밟는 소리가 안 들려.")
                .Say("farmer", "자, 품삯. 많진 않아요.")
                .Hero("고마워요.", (Job.Warrior, "다음에 또 밟히면 불러."), (Job.Guardian, "받겠습니다. 밭이 무사하면 됐습니다."), (Job.Mage, "많진 않다니… 뭐, 받을게요."), (Job.Priest, "밭 다시 가꾸실 수 있겠네요."));
            nodes["farmer-1.report"].Effect = "report:farmer-1";
            N("farmer.after")
                .Say("farmer", "밭에 싹이 났어요.", "smile")
                .Say("farmer", "…고마워요, 길드 양반.");

            // ───────── 말로 (토벌대원) ─────────
            N("guard.talk")
                .Say("guard", "길드분이세요?")
                .Say("guard", "여기부턴 저희 토벌대 구역입니다.")
                .Say("guard", "…관문 안쪽에 기사가 있습니다. 보어스요.")
                .Say("guard", "접수대에서 의뢰를 받으셨으면, 저 관문으로.")
                .Hero("알았어.", (Job.Warrior, "기사? 지금 들어가도 돼?"), (Job.Guardian, "토벌대를 홀로 두고 가진 않겠습니다."), (Job.Mage, "보어스. 이름부터 촌스럽네요."), (Job.Priest, "다친 분은 없으세요?"));

            // ───────── 베르타 (여관 주인) ─────────
            N("innkeeper.talk")
                .Say("innkeeper", "어서 와요.")
                .Say("innkeeper", "방은 위층. 덱은… 계단 옆에서 보지.")
                .Say("innkeeper", "길드 애들은 늘 카드 들고 밤새더라.")
                .Hero("덱 좀 볼게요.", (Job.Warrior, "밤새는 건 안 하고. 보기만."), (Job.Guardian, "폐 끼치지 않겠습니다."), (Job.Mage, "밤새 짤 필요 없어요. 제가 짜면 한 번에 되니까."), (Job.Priest, "조용히 볼게요."));
            N("innkeeper-1.offer")
                .Say("innkeeper", "해안에서 손님이 왔었어.")
                .Say("innkeeper", "구골이 거기도 나왔다더라.")
                .Say("innkeeper", "길드에 올렸는데, 가 줄 사람이 없대.")
                .Say("innkeeper", "…가 줄래?")
                .Pick("갈게요.", "innkeeper-1.accepted", "accept:innkeeper-1")
                .Pick("준비하고 올게요.", "innkeeper-1.later");
            N("innkeeper-1.accepted")
                .Say("innkeeper", "고마워.")
                .Say("innkeeper", "돌아오면 따뜻한 거 하나 내줄게.");
            N("innkeeper-1.later")
                .Say("innkeeper", "그래. 방은 비워 둘게.");
            N("innkeeper-1.wait")
                .Say("innkeeper", "해안은 아직이지?")
                .Say("innkeeper", "서두르지 마. 바다는 안 도망가.");
            N("innkeeper-1.report")
                .Say("innkeeper", "돌아왔네.", "smile")
                .Say("innkeeper", "…약속한 거.")
                .Say("innkeeper", "따뜻한 거는 저쪽 탁자에.")
                .Hero("고마워요.", (Job.Warrior, "다음 손님 오면 또 불러."), (Job.Guardian, "감사합니다. 손님께도 전해 주세요."), (Job.Mage, "해안 정도야. 당연히 끝냈죠."), (Job.Priest, "손님분은 안심하셔도 된다고 전해 주세요."));
            nodes["innkeeper-1.report"].Effect = "report:innkeeper-1";
            N("innkeeper.after")
                .Say("innkeeper", "해안 손님이 고맙다더라.", "smile")
                .Say("innkeeper", "…방값은 안 받을게. 오늘만.");

            // ───────── 니나 (보급소 점원) ─────────
            N("shopkeeper.talk")
                .Say("shopkeeper", "보급소예요.")
                .Say("shopkeeper", "증표를 주시면 상자를 열어 드려요.")
                .Say("shopkeeper", "…뭐가 나올지는 저도 몰라요.")
                .Hero("열어 볼게요.", (Job.Warrior, "뭐든 세면 돼."), (Job.Guardian, "운에 맡기죠."), (Job.Mage, "좋은 게 나오겠죠. 제가 여는데."), (Job.Priest, "조심해서 열게요."));

            // ───────── 그레그 (대장장이) ─────────
            N("smith.talk")
                .Say("smith", "뭐.")
                .Say("smith", "카드 강화면 저 작업대.")
                .Say("smith", "재료 없으면 말 걸지 마.")
                .Hero("…알았어요.", (Job.Warrior, "강화. 세게."), (Job.Guardian, "재료는 챙겨 왔습니다."), (Job.Mage, "말 걸지 말라니. 손님한테."), (Job.Priest, "네… 조용히 할게요."));
            N("smith-1.offer")
                .Say("smith", "쇠가 떨어졌다.")
                .Say("smith", "골드 던전 요정이 금을 물고 다녀.")
                .Say("smith", "몇 마리 잡아 와.")
                .Say("smith", "…강화는 공짜로 한 번 해 주지.")
                .Pick("가지.", "smith-1.accepted", "accept:smith-1")
                .Pick("나중에.", "smith-1.later");
            N("smith-1.accepted")
                .Say("smith", "「골드 던전 초급」.")
                .Say("smith", "게시판에 있어.");
            N("smith-1.later")
                .Say("smith", "…그래.");
            N("smith-1.wait")
                .Say("smith", "아직이군.")
                .Say("smith", "서두르진 마. 쇠는 안 썩어.");
            N("smith-1.report")
                .Say("smith", "…잡았군.")
                .Say("smith", "재료. 받아.")
                .Say("smith", "강화 한 번은 내가 한다. 잊지 마.")
                .Hero("고마워.", (Job.Warrior, "세게 해 줘."), (Job.Guardian, "약속, 기억하겠습니다."), (Job.Mage, "한 번이요? 제 공이면 세 번은 돼야죠."), (Job.Priest, "고맙습니다."));
            nodes["smith-1.report"].Effect = "report:smith-1";
            N("smith.after")
                .Say("smith", "쇠는 넉넉해.")
                .Say("smith", "…고맙다.");

            // ───────── 이스터에그 (새 맵) ─────────
            N("egg.oldsign")
                .Hero("옛 표지판. 글자가 지워졌다.", (Job.Warrior, "…못 읽겠다. 가자."), (Job.Guardian, "옛 글이군. 관문 쪽을 가리킨다."), (Job.Mage, "지워졌지만 보이네요. 저한텐."), (Job.Priest, "누가 세웠을까요…"))
                .Say("sign", "(화살표 하나가 남쪽을 가리킨다)");
            nodes["egg.oldsign"].Effect = "flag:egg:oldsign";
            N("egg.altar")
                .Hero("옛 제단. 나침반 문양이 여기도 있다.", (Job.Warrior, "…뭔가 나올 것 같은데."), (Job.Guardian, "길드 문양. 마을보다 오래된 것 같군."), (Job.Mage, "북이 여기도 틀어져 있어. 우연이 아니네."), (Job.Priest, "…조용하네요. 잠깐만 서 있을게요."))
                .Say("altar", "(바람이 멎는다)");
            nodes["egg.altar"].Effect = "flag:egg:altar";
            N("egg.letter")
                .Hero("책장 사이에 편지가 있다.", (Job.Warrior, "…남의 편지는 안 본다."), (Job.Guardian, "남의 편지군. 덮어 두자."), (Job.Mage, "읽어 보고 싶은데요. …참죠."), (Job.Priest, "핍 아빠 글씨…"))
                .Say("letter", "「핍에게. 고양이 밥 잊지 말고.」");
            nodes["egg.letter"].Effect = "flag:egg:letter";
            // 편지를 본 뒤 핍에게 말을 걸면 한 번만
            N("pip.if.egg:letter")
                .Say("pip", "우리 집 들어갔었어?")
                .Say("pip", "…편지 봤어?")
                .Hero("응. 고양이 밥 얘기.", (Job.Warrior, "봤다. 고양이 밥 줘라."), (Job.Guardian, "미안하다. 보고 말았어."), (Job.Mage, "봤죠. 글씨가 삐뚤던데."), (Job.Priest, "응. 핍 아빠, 핍 생각 많이 하시더라."))
                .Say("pip", "……응.", "smile")
                .Say("pip", "고양이 밥은 매일 줘!", "smile");
            nodes["pip.if.egg:letter"].Effect = "flag:seen:egg:letter:pip";

            // ───────── 로완 (은둔자, 산길) ─────────
            N("hermit.talk")
                .Say("hermit", "……길드냐.")
                .Say("hermit", "산은 위로 갈수록 험하다.")
                .Say("hermit", "…차나 한잔 하고 가.")
                .Hero("고맙습니다.", (Job.Warrior, "차는 됐고. 위에 뭐 있어?"), (Job.Guardian, "한 잔만 하겠습니다. 길이 멀어서."), (Job.Mage, "차요? …뭐, 산 공기엔 어울리네요."), (Job.Priest, "고맙습니다. 따뜻하네요."));
            N("hermit-1.offer")
                .Say("hermit", "고봉 쪽이 이상해.")
                .Say("hermit", "밤마다 불빛이 보인다.")
                .Say("hermit", "한번 올라가 봐 줄래.")
                .Say("hermit", "…나는 무릎이 안 좋아서.")
                .Pick("가 볼게요.", "hermit-1.accepted", "accept:hermit-1")
                .Pick("다음에요.", "hermit-1.later");
            N("hermit-1.accepted")
                .Say("hermit", "조심해라.")
                .Say("hermit", "산은 사람을 안 가린다.");
            N("hermit-1.later")
                .Say("hermit", "…그래.");
            N("hermit-1.wait")
                .Say("hermit", "아직이냐.")
                .Say("hermit", "서두르지 마라. 산은 안 도망가.");
            N("hermit-1.report")
                .Say("hermit", "…불빛, 봤냐.")
                .Say("hermit", "그렇군.")
                .Say("hermit", "이거. 산나물 말린 거다.")
                .Hero("고맙습니다.", (Job.Warrior, "불빛? 그냥 모닥불이던데."), (Job.Guardian, "받겠습니다. 위는 제가 지켜보죠."), (Job.Mage, "산나물… 뭐, 받을게요."), (Job.Priest, "잘 먹을게요."));
            nodes["hermit-1.report"].Effect = "report:hermit-1";
            N("hermit.after")
                .Say("hermit", "차 식는다. 앉아.", "smile")
                .Say("hermit", "…뒤쪽 풀밭에 뭐 묻어 뒀다. 가져가.");
            nodes["hermit.after"].Effect = "hint:pass";

            // ───────── 엘리아스 (학자, 옛 성터) ─────────
            N("scholar.talk")
                .Say("scholar", "아, 길드 분이시군요!", "smile")
                .Say("scholar", "여기, 옛 길드 터예요.")
                .Say("scholar", "나침반 문양, 보이시죠?")
                .Say("scholar", "마을 것보다 백 년은 앞서요!")
                .Hero("백 년이요?", (Job.Warrior, "그래서 여기 뭐가 나와?"), (Job.Guardian, "길드의 뿌리군요. …잘 보고 가겠습니다."), (Job.Mage, "백 년? 더 돼요. 돌 결이 다르잖아요."), (Job.Priest, "여기서 누가 살았을까요…"));
            N("scholar.inquire")
                .Say("scholar", "비문을 읽어 보신다고요?")
                .Say("scholar", "저… 저기 기둥이요. 오른쪽!")
                .Say("scholar", "글자가 반쯤 남았어요.")
                .Hero("…북을 잃은 자.", (Job.Mage, "…「북을 잃은 자」. 나머지는 바위 밑이네요."))
                .Say("scholar", "…바위 밑이요? 거기 상자가…", "smile");
            nodes["scholar.inquire"].Effect = "hint:ruins";
            N("scholar-1.offer")
                .Say("scholar", "부탁이 하나 있어요.")
                .Say("scholar", "고봉 위 제단을 보고 싶은데…")
                .Say("scholar", "혼자는 무서워서요.")
                .Say("scholar", "길을 좀 쓸어 주시면, 제가 올라갈게요.")
                .Pick("쓸어 드릴게요.", "scholar-1.accepted", "accept:scholar-1")
                .Pick("나중에요.", "scholar-1.later");
            N("scholar-1.accepted")
                .Say("scholar", "고마워요!", "smile")
                .Say("scholar", "기록은 제가 남길게요.");
            N("scholar-1.later")
                .Say("scholar", "네… 기다릴게요.");
            N("scholar-1.wait")
                .Say("scholar", "아직이죠? 괜찮아요.")
                .Say("scholar", "저는 비문이나 더 읽을게요.");
            N("scholar-1.report")
                .Say("scholar", "올라가셨어요?!", "smile")
                .Say("scholar", "그럼 저도…")
                .Say("scholar", "…이거, 비문 밑에서 나온 거예요.")
                .Say("scholar", "길드 거니까 드릴게요.")
                .Hero("고마워요.", (Job.Warrior, "위에 또 뭐 있으면 불러."), (Job.Guardian, "잘 쓰겠습니다. 기록, 기대하죠."), (Job.Mage, "제 공이 더 커요. 기록에 꼭 쓰세요."), (Job.Priest, "조심해서 올라가세요."));
            nodes["scholar-1.report"].Effect = "report:scholar-1";
            N("scholar.after")
                .Say("scholar", "제단, 정말 있었어요.", "smile")
                .Say("scholar", "…책이 되면 첫 장에 길드 분 이름을 쓸게요.");

            // ───────── 브람 (사냥꾼, 언덕길) ─────────
            N("hunter.talk")
                .Say("hunter", "…사냥터다. 조용히.")
                .Say("hunter", "언덕 위 나무는 건드리지 마.")
                .Say("hunter", "저긴 쉬는 자리야.")
                .Hero("알았어요.", (Job.Warrior, "사냥? 뭐 잡는데?"), (Job.Guardian, "알겠습니다. 조용히 지나가죠."), (Job.Mage, "나무 하나에 유난이네요."), (Job.Priest, "네. 조용히 할게요."));
            N("hunter-1.offer")
                .Say("hunter", "요정 숲 안쪽에 덫이 있어.")
                .Say("hunter", "구골이 다 망가뜨렸어.")
                .Say("hunter", "안쪽까지 정리해 줘.")
                .Say("hunter", "…가죽값은 나눠 주지.")
                .Pick("정리할게요.", "hunter-1.accepted", "accept:hunter-1")
                .Pick("다음에요.", "hunter-1.later");
            N("hunter-1.accepted")
                .Say("hunter", "덫은 밟지 말고.");
            N("hunter-1.later")
                .Say("hunter", "…그러든가.");
            N("hunter-1.wait")
                .Say("hunter", "숲 안쪽. 아직이지.");
            N("hunter-1.report")
                .Say("hunter", "…조용하네.")
                .Say("hunter", "가죽값. 약속한 거.")
                .Hero("고마워요.", (Job.Warrior, "덫은 안 밟았어."), (Job.Guardian, "받겠습니다. 숲은 지키세요."), (Job.Mage, "가죽값치곤 적네요."), (Job.Priest, "덫, 조심해서 놓으세요."));
            nodes["hunter-1.report"].Effect = "report:hunter-1";
            N("hunter.after")
                .Say("hunter", "덫이 다시 돈다.")
                .Say("hunter", "…고맙다.");

            // ───────── 두 번째 줄기 ─────────
            N("innkeeper-2.offer")
                .Say("innkeeper", "해안 손님이 또 왔어.")
                .Say("innkeeper", "이번엔 본진이래.")
                .Say("innkeeper", "…또 부탁해도 돼?")
                .Pick("갈게요.", "innkeeper-2.accepted", "accept:innkeeper-2")
                .Pick("준비하고 올게요.", "innkeeper-2.later");
            N("innkeeper-2.accepted")
                .Say("innkeeper", "고마워. 방은 비워 둘게.");
            N("innkeeper-2.later")
                .Say("innkeeper", "그래. 바다는 안 도망가.");
            N("innkeeper-2.wait")
                .Say("innkeeper", "본진은 아직이지?")
                .Say("innkeeper", "밥은 먹고 가.");
            N("innkeeper-2.report")
                .Say("innkeeper", "…끝냈구나.", "smile")
                .Say("innkeeper", "손님이 이걸 두고 갔어. 너한테 주라고.")
                .Say("innkeeper", "따뜻한 거는 늘 있어.")
                .Hero("고마워요.", (Job.Warrior, "본진까지 쓸었으니 한동안 조용할 거야."), (Job.Guardian, "손님께 안부 전해 주세요."), (Job.Mage, "본진 정도야. 당연하죠."), (Job.Priest, "손님분, 이제 편히 주무시겠네요."));
            nodes["innkeeper-2.report"].Effect = "report:innkeeper-2";

            N("guard-1.offer")
                .Say("guard", "길드분! 저… 부탁이 있습니다.")
                .Say("guard", "해안에 기사가 나타났답니다.")
                .Say("guard", "토벌대는 관문을 못 비워요.")
                .Say("guard", "…가 주실 수 있을까요.")
                .Pick("갈게.", "guard-1.accepted", "accept:guard-1")
                .Pick("다음에.", "guard-1.later");
            N("guard-1.accepted")
                .Say("guard", "감사합니다!", "smile")
                .Say("guard", "대장님께 보고하겠습니다.");
            N("guard-1.later")
                .Say("guard", "…네. 관문은 저희가.");
            N("guard-1.wait")
                .Say("guard", "해안 기사… 아직이죠?")
                .Say("guard", "무리하진 마세요.");
            N("guard-1.report")
                .Say("guard", "이기셨어요?!", "smile")
                .Say("guard", "…토벌대 몫이었는데.")
                .Say("guard", "이거, 대장님이 주라고 하셨어요.")
                .Hero("고마워.", (Job.Warrior, "다음 기사도 알려 줘."), (Job.Guardian, "토벌대 몫은 관문입니다. 잘 지키셨어요."), (Job.Mage, "토벌대 몫? 제가 더 빠른걸요."), (Job.Priest, "대장님께 감사하다고 전해 주세요."));
            nodes["guard-1.report"].Effect = "report:guard-1";
            N("guard.after")
                .Say("guard", "길드분 얘기, 토벌대에 다 퍼졌어요.", "smile")
                .Say("guard", "…저도 언젠가.");

            N("smith-2.offer")
                .Say("smith", "쇠가 또 떨어졌다.")
                .Say("smith", "이번엔 깊은 데 요정이야.")
                .Say("smith", "…강화는 한 번 더.")
                .Pick("가지.", "smith-2.accepted", "accept:smith-2")
                .Pick("나중에.", "smith-2.later");
            N("smith-2.accepted")
                .Say("smith", "「골드 던전 중급」.")
                .Say("smith", "게시판.");
            N("smith-2.later")
                .Say("smith", "…그래.");
            N("smith-2.wait")
                .Say("smith", "아직이군.");
            N("smith-2.report")
                .Say("smith", "…잡았군.")
                .Say("smith", "재료. 받아.")
                .Say("smith", "…고맙다. 두 번째다.")
                .Hero("고마워.", (Job.Warrior, "세게. 잊지 마."), (Job.Guardian, "약속은 기억하겠습니다."), (Job.Mage, "두 번째면 더 세게 해 주셔야죠."), (Job.Priest, "고맙습니다."));
            nodes["smith-2.report"].Effect = "report:smith-2";

            N("scholar-2.offer")
                .Say("scholar", "제단에… 기사가 있었어요.")
                .Say("scholar", "저는 그냥 도망쳤고요.")
                .Say("scholar", "…부탁드려도 될까요.")
                .Pick("맡을게요.", "scholar-2.accepted", "accept:scholar-2")
                .Pick("나중에요.", "scholar-2.later");
            N("scholar-2.accepted")
                .Say("scholar", "조심하세요!")
                .Say("scholar", "기록은 꼭 남길게요.");
            N("scholar-2.later")
                .Say("scholar", "네… 저도 더는 못 가요.");
            N("scholar-2.wait")
                .Say("scholar", "기사… 아직이죠?")
                .Say("scholar", "무리하지 마세요.");
            N("scholar-2.report")
                .Say("scholar", "기사를… 이기셨어요?", "smile")
                .Say("scholar", "…제단 밑에서 이걸 찾았어요.")
                .Say("scholar", "길드 거예요. 받으세요.")
                .Hero("고마워요.", (Job.Warrior, "기사치곤 약하던데."), (Job.Guardian, "제단은 이제 조용할 겁니다."), (Job.Mage, "기록에 꼭 쓰세요. 제 이름 크게."), (Job.Priest, "이제 올라가셔도 돼요."));
            nodes["scholar-2.report"].Effect = "report:scholar-2";

            N("harley-1.offer")
                .Say("harley", "레이드 가는 애들한테 팔 물건이 있는데.")
                .Say("harley", "…어떤 놈인지 봐야 값을 매기지.")
                .Say("harley", "한번 가서 보고 와 줘.")
                .Say("harley", "재료는 챙겨 줄게.")
                .Pick("다녀올게요.", "harley-1.accepted", "accept:harley-1")
                .Pick("다음에요.", "harley-1.later");
            N("harley-1.accepted")
                .Say("harley", "제일 만만한 데로 가.")
                .Say("harley", "비싸게 죽지 말고.");
            N("harley-1.later")
                .Say("harley", "…장사 안 되겠네.");
            N("harley-1.wait")
                .Say("harley", "글라키에스는 아직?")
                .Say("harley", "서두르진 마. 얼음은 안 녹아.");
            N("harley-1.report")
                .Say("harley", "봤어?")
                .Say("harley", "…그 크기면 값 좀 올려야겠네.", "smile")
                .Say("harley", "자. 약속한 재료.")
                .Hero("고마워요.", (Job.Warrior, "크긴 크더라. 춥고."), (Job.Guardian, "값은 정직하게 매기세요."), (Job.Mage, "제가 갔다 왔으니 값은 두 배죠."), (Job.Priest, "가는 분들한테 따뜻한 것도 파세요."));
            nodes["harley-1.report"].Effect = "report:harley-1";
            N("harley.after")
                .Say("harley", "레이드 물건, 잘 팔려.", "smile")
                .Say("harley", "…재료 값은 그대로야.");

            N("olga-1.offer")
                .Say("olga", "핍이 자꾸 숲 깊은 데를 가려고 해.")
                .Say("olga", "…거기 뭐가 있다더라.")
                .Say("olga", "네가 먼저 좀 봐 주겠니.")
                .Pick("다녀올게요.", "olga-1.accepted", "accept:olga-1")
                .Pick("나중에요.", "olga-1.later");
            N("olga-1.accepted")
                .Say("olga", "조심해라.")
                .Say("olga", "밥은 먹고 가고.");
            N("olga-1.later")
                .Say("olga", "…그래. 핍은 내가 잡아 두마.");
            N("olga-1.wait")
                .Say("olga", "숲 깊은 데… 아직이니.")
                .Say("olga", "다치지만 말아라.");
            N("olga-1.report")
                .Say("olga", "…돌아왔구나.", "smile")
                .Say("olga", "핍한테는 갔다 왔다고 안 할란다.")
                .Say("olga", "이건 네 몫이야. 받아.")
                .Hero("고마워요.", (Job.Warrior, "핍은 아직 멀었어요. 거기."), (Job.Guardian, "핍은 제가 잘 타이르겠습니다."), (Job.Mage, "핍이 가면 큰일 나요. 제가 가니까 된 거지."), (Job.Priest, "핍이 크면 그때 같이 갈게요."));
            nodes["olga-1.report"].Effect = "report:olga-1";
            N("olga.after")
                .Say("olga", "핍이 숲 얘기를 안 하더라.", "smile")
                .Say("olga", "…네 덕이다. 밥은 먹었니.");

            // ───────── 대표 캐릭터만: 브람과 대련 (가렌), 로완 위로 (셀린) ─────────
            N("hunter.spar")
                .Say("hunter", "…대련?")
                .Say("hunter", "활은 안 쓴다. 맨손이야.")
                .Say("hunter", "다치면 네 탓.")
                .Pick("해 보자.", "hunter.spar.go", "spar:hunter")
                .Pick("다음에.", "hunter.spar.no");
            N("hunter.spar.go")
                .Say("hunter", "…좋아. 언덕 아래로.");
            N("hunter.spar.no")
                .Say("hunter", "그래. 사냥이나 하자.");
            N("hermit.comfort")
                .Say("hermit", "……무릎 말이냐.")
                .Say("hermit", "산에서 오래 살면 다 이래.")
                .Say("hermit", "…그래도 물어봐 준 건 네가 처음이다.", "smile")
                .Say("hermit", "이거. 산에서 주운 거다. 길드 물건 같더군.");
            nodes["hermit.comfort"].Effect = "flag:comfort:hermit|token:1";

            // ───────── 이스터에그 (확장 2) ─────────
            N("egg.stele")
                .Hero("비문이다. 글자가 반쯤 지워졌다.", (Job.Warrior, "…글자? 못 읽겠다."), (Job.Guardian, "옛 길드의 글이군."), (Job.Mage, "지워진 글자도 보여요. 저한텐."), (Job.Priest, "누가 새겼을까요…"))
                .Say("stele", "「북을 잃은 자, 여기서 길을 찾으라」");
            nodes["egg.stele"].Effect = "flag:egg:stele|hint:ruins";
            N("egg.view")
                .Hero("…마을이 다 보인다.", (Job.Warrior, "작다. 마을이."), (Job.Guardian, "저기가 성문이군. 지켜야 할 곳."), (Job.Mage, "…나쁘지 않네요. 풍경은."), (Job.Priest, "……모두 저 안에 있구나."))
                .Say("view", "(바람이 세다)");
            nodes["egg.view"].Effect = "flag:egg:view|hint:summit";
            N("egg.poster")
                .Say("poster", "「길드 모집. 신분 불문. 접수대로.」")
                .Hero("…이걸 보고 왔지.", (Job.Warrior, "이거 보고 왔지. 그날."), (Job.Guardian, "신분 불문. …고마운 말이다."), (Job.Mage, "글씨가 삐뚤어. 그래도 왔네요."), (Job.Priest, "…저도 이걸 보고 왔어요."));
            nodes["egg.poster"].Effect = "flag:egg:poster|hint:alley";
            N("egg.cane")
                .Hero("지팡이가 하나 더 있다. 새것이다.", (Job.Warrior, "새 지팡이? 왜 안 쓰지."), (Job.Guardian, "손잡이에 글자가 있군."), (Job.Mage, "나무가 좋네요. 누가 깎았지?"), (Job.Priest, "…손잡이에 「핍」."))
                .Say("cane", "(손잡이에 「핍」이라고 새겨져 있다)");
            nodes["egg.cane"].Effect = "flag:egg:cane|hint:olgahouse";
            N("olga.if.egg:cane")
                .Say("olga", "…집에 들어왔었니.")
                .Say("olga", "지팡이 봤구나.")
                .Say("olga", "핍이 깎아 줬다. 아직 안 쓴다.")
                .Say("olga", "…아까워서.", "smile")
                .Hero("……네.", (Job.Warrior, "쓰세요. 또 깎아 줄 텐데."), (Job.Guardian, "좋은 손주입니다."), (Job.Mage, "…솜씨는 그럭저럭이던데요."), (Job.Priest, "핍이 알면 좋아하겠네요."));
            nodes["olga.if.egg:cane"].Effect = "flag:seen:egg:cane:olga";
            N("egg.ledger")
                .Say("ledger", "「외상: 보른 ─ 창 자루 셋. 아직.」")
                .Hero("보른 아저씨…", (Job.Warrior, "창 자루 셋. 많이도 부쉈네."), (Job.Guardian, "외상은 갚아야지. 전해 주자."), (Job.Mage, "…세 개. 어디서 부수는지 궁금하네요."), (Job.Priest, "보른 아저씨, 돈이 없으신 걸까…"));
            nodes["egg.ledger"].Effect = "flag:egg:ledger";
            N("born.if.egg:ledger")
                .Say("born", "…할리 장부 봤냐.")
                .Say("born", "말하지 마. 월급 나오면 갚는다.")
                .Hero("알았어요.", (Job.Warrior, "창 자루 셋? 뭘 어떻게 쓰면."), (Job.Guardian, "입 다물겠습니다. 갚으세요."), (Job.Mage, "비밀로 할게요. 비싸게."), (Job.Priest, "…네. 말 안 할게요."));
            nodes["born.if.egg:ledger"].Effect = "flag:seen:egg:ledger:born";
            N("egg.spring")
                .Hero("샘물이 맑다.", (Job.Warrior, "마실 수 있나?"), (Job.Guardian, "…손을 씻고 가자."), (Job.Mage, "이 물, 마력이 돌아요. 요정 샘이네요."), (Job.Priest, "……소원, 하나만 빌어도 될까요."))
                .Say("spring", "(물결이 한 번 일렁인다)");
            nodes["egg.spring"].Effect = "flag:egg:spring|hint:spring";

            // ───────── 마을 이야기: 이스터에그 8개를 보면 촌장이 들려준다 (표식 eggs:story는 8번째 에그에서 찍힌다) ─────────
            N("olga.if.eggs:story")
                .Say("olga", "…마을을 꽤 돌아다녔구나.")
                .Say("olga", "고양이, 지팡이, 벽보까지.")
                .Say("olga", "이 마을은 길드가 세운 게 아니야.")
                .Say("olga", "길 잃은 사람들이 모여서 된 거지.")
                .Say("olga", "나침반이 북을 조금 틀어 둔 건,")
                .Say("olga", "길드 홀이 아니라 샘을 가리키려고.")
                .Say("olga", "처음 물을 찾은 자리야.")
                .Hero("……", (Job.Warrior, "…좋은 얘기네."), (Job.Guardian, "…기억해 두겠습니다."), (Job.Mage, "북이 틀어진 이유가 그거였어요?"), (Job.Priest, "…샘에 한 번 더 가 볼게요."))
                .Say("olga", "아는 사람만 아는 얘기다.")
                .Say("olga", "자, 이건 마을이 주는 거야.");
            nodes["olga.if.eggs:story"].Effect = "flag:seen:eggs:story:olga|token:2";

            // ───────── 2일차: 의뢰가 끝날 때마다 마을 사람들이 한마디씩 (한 번만) ─────────
            N("olga.if.q:born-1:done")
                .Say("olga", "보른이가 그러더라. 길목이 조용해졌다고.", "smile")
                .Say("olga", "…고맙다. 밥은 먹었니.")
                .Hero("네. 먹었어요.", (Job.Warrior, "먹었죠. 다음은요?"), (Job.Guardian, "별말씀을요. 할 일을 했을 뿐입니다."), (Job.Mage, "조용해질 수밖에요. 제가 갔는걸요."), (Job.Priest, "네. 촌장님도 챙겨 드세요."));
            nodes["olga.if.q:born-1:done"].Effect = "flag:seen:q:born-1:done:olga";
            N("pip.if.q:clerk-boss:done")
                .SayTo("pip", "형… 아니 누나!", (Job.Warrior, "형!"), (Job.Guardian, "기사님!"), (Job.Mage, "누나!"), (Job.Priest, "누나!"))
                .Say("pip", "기사 이겼다며? 진짜?")
                .Say("pip", "나도 커서 길드 갈래!", "smile")
                .Hero("그래. 열심히 해.", (Job.Warrior, "검부터 제대로 잡아."), (Job.Guardian, "길드는 도리를 지키는 곳이다. 잘 생각해 보고."), (Job.Mage, "너도? 음… 나만큼은 어렵겠지만."), (Job.Priest, "응. 그때까지 다치지 말고."));
            nodes["pip.if.q:clerk-boss:done"].Effect = "flag:seen:q:clerk-boss:done:pip";
            N("harley.if.q:born-2:done")
                .Say("harley", "본진까지 쓸었다며?")
                .Say("harley", "장사가 좀 살겠구먼.", "smile")
                .Say("harley", "…재료 값은 그대로야. 기대 마.")
                .Hero("알았어요.", (Job.Warrior, "값 얘기는 됐고."), (Job.Guardian, "정직한 값이면 됩니다."), (Job.Mage, "제 덕이라는 건 아시죠?"), (Job.Priest, "장사 잘되시면 됐어요."));
            nodes["harley.if.q:born-2:done"].Effect = "flag:seen:q:born-2:done:harley";
            N("guard.if.q:clerk-boss:done")
                .Say("guard", "……보어스를요?")
                .Say("guard", "저희 토벌대가 한 달을 못 했는데.")
                .Say("guard", "…대장님께 보고하겠습니다.")
                .Hero("수고했어.", (Job.Warrior, "다음 기사는 어디 있어?"), (Job.Guardian, "토벌대도 애썼습니다. 그렇게 보고하세요."), (Job.Mage, "한 달이요? 저는 하루였는데."), (Job.Priest, "토벌대분들도 무사하셔서 다행이에요."));
            nodes["guard.if.q:clerk-boss:done"].Effect = "flag:seen:q:clerk-boss:done:guard";
            N("shopkeeper.if.q:ines-1:done")
                .Say("shopkeeper", "요정 숲 다녀오셨어요?")
                .Say("shopkeeper", "재료 들어오면 상자가 좀 달라져요.")
                .Say("shopkeeper", "…아마요.")
                .Hero("그래요?", (Job.Warrior, "좋은 거 나오게 해 줘."), (Job.Guardian, "운에 맡기죠."), (Job.Mage, "제가 열면 달라지겠죠."), (Job.Priest, "기대할게요."));
            nodes["shopkeeper.if.q:ines-1:done"].Effect = "flag:seen:q:ines-1:done:shopkeeper";
        }
    }
}
