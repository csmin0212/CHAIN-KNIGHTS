using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.Net;
using ChainKnights.Client.UI;
using ChainKnights.Core.Net;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using ChainKnights.Core.Town;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 화면 확인용. 명령줄에 -autoshot &lt;폴더&gt; 를 주면 메인 메뉴, 덱 편성, 준비 화면, 몇 턴의 선택과 공개 연출을 찍고 끝낸다.
    /// -raid를 같이 주면 글라키에스전 (-hard면 날개가 있는 상급)을 찍는다. 발표 자료용 스크린샷을 뽑을 때도 쓴다.
    /// 숨김 창에서는 -render-shots로 카메라에 직접 렌더링한다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        /// <summary>자동 촬영(-enemies) 중: 전투를 마지막 무리부터 연다.</summary>
        private bool autoShotLastWave;

        /// <summary>
        /// 실행 인자. 웹 빌드는 인자가 없으니 주소창 값(?autoshot=web&amp;coopmatch=host&amp;plazaname=A1 ...)을 같은 모양으로 바꾼다.
        /// 웹에서 받는 것은 자동 협동 시험에 쓰는 몇 개뿐이다.
        /// </summary>
        private static string[] LaunchArgs()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var list = new List<string> { "ChainKnights" };
            foreach (var key in new[] { "autoshot", "coopmatch", "plazaname", "coopjob", "coopsize" })
            {
                string value = Web.WebBridge.Query(key);
                if (!string.IsNullOrEmpty(value))
                {
                    list.Add("-" + key);
                    list.Add(value);
                }
            }
            return list.ToArray();
#else
            return Environment.GetCommandLineArgs();
#endif
        }

        private void StartAutoShotIfRequested()
        {
            var args = LaunchArgs();
            int index = Array.IndexOf(args, "-autoshot");
            if (index < 0 || index + 1 >= args.Length)
                return;
            // 창이 뒤로 가도 멈추지 않게 한다 (기본값이면 포커스를 잃는 순간 멈춘다).
            Application.runInBackground = true;
            var runner = new GameObject("AutoShot").AddComponent<AutoShotRunner>();
            if (args.Contains("-raid"))
                quest = QuestCatalog.Get(args.Contains("-hard") ? "raid-hard" : "raid-medium");
            int join = Array.IndexOf(args, "-coopjoin");
            if (args.Contains("-demo"))
                runner.BeginDemo(this, args[index + 1], args.Contains("-demopeer"));
            else if (args.Contains("-prologue"))
            {
                int at = Array.IndexOf(args, "-prologue");
                runner.BeginPrologue(this, args[index + 1], at + 1 < args.Length && !args[at + 1].StartsWith("-") ? args[at + 1] : "warrior", args.Contains("-festival"));
            }
            else if (args.Contains("-festival"))
                runner.BeginFestival(this, args[index + 1]);
            else if (args.Contains("-plazatest"))
                runner.BeginPlaza(this, args[index + 1]);
            else if (args.Contains("-town"))
                runner.BeginTown(this, args[index + 1]);
            else if (args.Contains("-walk"))
                runner.BeginWalk(this, args[index + 1]);
            else if (args.Contains("-desk"))
                runner.BeginDesk(this, args[index + 1]);
            else if (args.Contains("-result"))
                runner.BeginResult(this, args[index + 1]);
            else if (args.Contains("-setup"))
                runner.BeginSetup(this, args[index + 1]);
            else if (args.Contains("-counter"))
                runner.BeginCounter(this, args[index + 1]);
            else if (args.Contains("-transition"))
                runner.BeginTransition(this, args[index + 1]);
            else if (args.Contains("-fxdemo"))
                runner.BeginFxDemo(this, args[index + 1]);
            else if (args.Contains("-fxgallery"))
                runner.BeginFxGallery(this, args[index + 1]);
            else if (args.Contains("-menus"))
                runner.BeginMenus(this, args[index + 1]);
            else if (args.Contains("-chaincheck"))
                runner.BeginChainCheck(this, args[index + 1]);
            else if (args.Contains("-enemies"))
                runner.BeginEnemies(this, args[index + 1]);
            else if (args.Contains("-battle"))
                runner.BeginBattle(this, args[index + 1]);
            else if (Array.IndexOf(args, "-coopmatch") is int match && match >= 0 && match + 1 < args.Length)
                runner.BeginCoopMatch(this, args[index + 1], args[match + 1]);
            else if (args.Contains("-coophost"))
                runner.BeginCoop(this, args[index + 1], true, null);
            else if (join >= 0 && join + 1 < args.Length)
                runner.BeginCoop(this, args[index + 1], false, args[join + 1]);
            else
                runner.Begin(this, args[index + 1], args.Contains("-raid"));
        }

        // BattleScreen이 화면을 바꿀 때 자기 코루틴을 모두 멈추므로, 찍는 쪽은 따로 돈다.
        private sealed class AutoShotRunner : MonoBehaviour
        {
            private BattleScreen screen;
            private string folder;

            public void Begin(BattleScreen target, string outputFolder, bool raid)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(Run(raid));
            }

            public void BeginTown(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunTown());
            }

            public void BeginDesk(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunDesk());
            }

            public void BeginFestival(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunFestival());
            }

            public void BeginPrologue(BattleScreen target, string outputFolder, string job, bool viaFestival)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunPrologue(job, viaFestival));
            }

            /// <summary>
            /// 프롤로그 한 바퀴 (-prologue warrior|guardian|mage|priest): 누구의 아침으로 → 아침 글 → 아침 대화 → 걷기(할 일 칩)
            /// → 길드 홀 → 게시판의 쪽지 → 서로 이름 → 접수대(마음 +1) → 파티 이름 → 도장 → 따라나서기(처음이에요, 마음 +1) → 첫 정찰(안내)
            /// → 정산 → 길드로: 귀환 도장 · 선물 → 할 일 「성문 밖 보른에게」 → 보른. 대사 줄 수와 장면을 로그에 남긴다.
            /// </summary>
            /// <summary>꿈 전투: 안내를 넘기며 손에 든 카드를 코스트만큼 내고 확정, 깨어나는 글을 지나 누구의 아침으로까지.</summary>
            private IEnumerator StepDream(string tag)
            {
                while (screen.session == null || screen.introHold)
                    yield return null;
                yield return null;
                // 하얀 왕 등장 컷씬: 떠오름 · 이름 · 한마디
                if (screen.bossEventHold)
                {
                    float introStart = Time.time;
                    foreach (var (at, name) in new[] { (1.3f, "d0a_boss_rise"), (2.75f, "d0b_boss_title"), (4.9f, "d0c_boss_line") })
                    {
                        while (Time.time - introStart < at && screen.bossEventHold)
                            yield return null;
                        if (screen.bossEventHold)
                            Shot(tag + name);
                    }
                    // 컷씬이 끝나면 곧바로 1턴 대화가 이어진다: 그건 아래 턴 고리에서 찍는다
                    while (screen.bossEventHold && !(screen.bossEventName ?? "").StartsWith("talk"))
                        yield return null;
                }
                if (screen.bossEventHold && (screen.bossEventName ?? "").StartsWith("talk"))
                {
                    yield return new WaitForSeconds(1.6f);
                    Shot(tag + "d1t_talk1");
                    while (screen.bossEventHold)
                        yield return null;
                }
                yield return new WaitForSeconds(0.8f);
                Shot(tag + "d1_dream");
                yield return null;
                int turn = 0;
                bool promiseShot = false;
                while (screen.dreamActive && screen.session != null)
                {
                    // 턴 머리의 보스 연출 (깨진 결정 · 흰 숨 예고): 장면마다 한 장
                    string lastEvent = null;
                    while (screen.bossEventHold)
                    {
                        if (screen.bossEventName != null && screen.bossEventName != lastEvent)
                        {
                            lastEvent = screen.bossEventName;
                            bool talk = lastEvent.StartsWith("talk");
                            yield return new WaitForSeconds(lastEvent == "warn" ? 1.3f : talk ? 1.6f : 0.75f);
                            if (screen.bossEventName == lastEvent)
                                Shot(tag + (talk ? "d1t_" + lastEvent : lastEvent == "warn" ? "d6b_boss_warn" : "d6a_boss_break"));
                        }
                        // 3턴 대화 뒤 약속 CG (cg_dream_promise): 다 떠오른 뒤 한 장
                        if (!promiseShot && GameObject.Find("Promise") != null)
                        {
                            promiseShot = true;
                            yield return new WaitForSeconds(0.9f);
                            Shot(tag + "d1u_promise");
                        }
                        yield return null;
                    }
                    int tips = 0;
                    while (screen.tutorialHold)
                    {
                        if (tips == 2 && turn == 0)
                        {
                            Shot(tag + "d2_dream_tip");
                            yield return null;
                        }
                        // 카드 종류 안내: 1턴 공격 카드, 2턴 방어 카드를 짚는 장면
                        if (tips == 1 && (turn == 0 || turn == 1))
                        {
                            yield return new WaitForSeconds(0.3f);
                            Shot(tag + (turn == 0 ? "d2a_kind_attack" : "d2c_kind_defense"));
                            yield return null;
                        }
                        tips++;
                        screen.ShowNextTip();
                        yield return new WaitForSeconds(0.1f);
                    }
                    if (screen.session == null || screen.session.Phase != BattlePhase.Planning)
                    {
                        yield return null;
                        continue;
                    }
                    turn++;
                    // 1턴은 안내대로 창의 결정을 노린다 (2턴 머리에 깨지는 연출을 찍으려고)
                    if (turn == 1 && screen.session.Enemies.Count == 1 && screen.session.Enemies[0].Parts.Count > 0)
                        screen.enemyTarget = TargetRef.Enemy(0, 0);
                    // 3턴은 이사의 풍 체인 신호를 따른다 (풍 카드 먼저)
                    foreach (var card in screen.session.Arthurs[screen.Me].Hand.OrderBy(c => turn == 3 && c.Card.Element == Element.Wind ? 0 : 1).ToList())
                        if (screen.PickedCost + card.Card.Cost <= screen.session.Cost)
                            screen.ToggleCard(card.InstanceId);
                    yield return new WaitForSeconds(0.3f);
                    if (turn == 2)
                    {
                        // 내 부탁 신호에 동료가 답한다
                        screen.SendMySignal(SignalKind.FocusPart);
                        yield return new WaitForSeconds(1.6f);
                        Shot(tag + "d6_replies");
                        yield return null;
                    }
                    if (turn == 1)
                    {
                        Shot(tag + "d3_dream_pick");
                        yield return null;
                    }
                    if (turn == 2)
                    {
                        screen.OpenRules();
                        yield return new WaitForSeconds(0.4f);
                        Shot(tag + "d5_rules");
                        yield return null;
                        screen.CloseRules();
                    }
                    screen.Confirm();
                    while (screen.session != null && !screen.resolving && screen.session.Phase == BattlePhase.Planning)
                        yield return null;
                    bool cutShot = false;
                    while (screen.resolving && screen.dreamActive)
                    {
                        if (!cutShot && turn == 3 && GameObject.Find("FullChain") != null)
                        {
                            cutShot = true;
                            // 흐름을 네 장으로: 판이 꽂히는 중 · 번개와 로고 · 반짝 · 멈춘 장면
                            float cutStart = Time.time;
                            foreach (var (at, name) in new[] { (0.27f, "d7a_strips"), (0.66f, "d7b_strike"), (1.02f, "d7c_glint"), (1.4f, "d7_fullchain") })
                            {
                                while (Time.time - cutStart < at)
                                    yield return null;
                                Shot(tag + name);
                            }
                        }
                        yield return null;
                    }
                    yield return new WaitForSeconds(0.4f);
                }
                Debug.Log($"[prologue] 꿈 {turn}턴 · pro:dream {TownProgress.Has(screen.profile, "pro:dream")}");
                // 하얀 화면 위 왕의 마지막 말
                float lastDeadline = Time.time + 4f;
                while (screen.bossEventName != "last" && Time.time < lastDeadline)
                    yield return null;
                if (screen.bossEventName == "last")
                {
                    yield return new WaitForSeconds(1.9f);
                    Shot(tag + "d8_boss_last");
                }
                float proseDeadline = Time.time + 8f;
                while (!screen.proseOpen && Time.time < proseDeadline)
                    yield return null;
                yield return new WaitForSeconds(1.0f);
                Shot(tag + "d4_wake");
                yield return null;
                while (screen.proseOpen)
                {
                    screen.proseNudge = true;
                    yield return new WaitForSeconds(0.3f);
                }
            }

            private IEnumerator RunPrologue(string jobKey, bool viaFestival)
            {
                var job = jobKey == "guardian" ? Job.Guardian : jobKey == "mage" ? Job.Mage : jobKey == "priest" ? Job.Priest : Job.Warrior;
                string tag = "p_" + jobKey + "_";
                if (viaFestival)
                {
                    screen.ShowTitle();
                    yield return new WaitForSeconds(1.2f);
                    Shot(tag + "00_title");
                    yield return null;
                    screen.BeginFestival();
                    yield return StepDream(tag);
                }
                else
                {
                    screen.profile = PlayerProfile.CreateNew();
                    screen.ShowProloguePick();
                }
                yield return new WaitForSeconds(0.6f);
                screen.pickCursor = Array.IndexOf(PlayerProfile.Jobs.ToArray(), job);
                yield return new WaitForSeconds(0.6f);
                Shot(tag + "01_pick");
                yield return null;
                screen.PickMorning(job);
                yield return new WaitForSeconds(1.0f);
                for (int i = 0; i < 6 && screen.proseOpen; i++)
                {
                    // 한 줄이 다 찍힐 만큼 기다렸다가 넘긴다 (넷째 줄에서 한 장)
                    yield return new WaitForSeconds(2.6f);
                    if (i == 3)
                    {
                        Shot(tag + "02_prose");
                        yield return null;
                    }
                    screen.proseNudge = true;
                }
                while (screen.proseOpen)
                {
                    screen.proseNudge = true;
                    yield return new WaitForSeconds(0.3f);
                }
                yield return new WaitForSeconds(0.9f);
                yield return StepDialogue(tag, new Dictionary<string, string> { { "pro.m." + jobKey + "#2", "03_morning" } }, new Dictionary<string, int>());
                yield return new WaitForSeconds(0.8f);
                Shot(tag + "04_walk");
                yield return null;

                screen.TravelTo("hall", new Vector2(1600, 700), 3);
                yield return new WaitForSeconds(0.8f);
                Shot(tag + "05_hall");
                yield return null;
                var clerk = TownData.Npc("clerk");
                screen.StartDialogue("pro.board", clerk);
                yield return StepDialogue(tag, new Dictionary<string, string>
                {
                    { "pro.board#2", "06_board_narr" }, { "pro.board#5", "07_board_hands" }, { "pro.board#11", "08_board_clerk" },
                    { "pro.names#4", "09_names" }, { "pro.desk.g#choice", "10_desk" }, { "pro.desk.o#choice", "10_desk" },
                    { "pro.reg#2", "11_reg_narr" }, { "pro.stamp2#0", "13_stamp" }, { "pro.follow#choice", "14_follow" },
                    { "pro.supply#2", "15_supply" },
                }, new Dictionary<string, int> { { "pro.desk.g", 1 }, { "pro.desk.o", 1 }, { "pro.follow", 0 } });
                Debug.Log($"[prologue] {jobKey} 등록 · 마음 {screen.Warmth()} · 파티 {screen.profile.Name}");

                while (screen.session == null || screen.introHold)
                    yield return null;
                yield return new WaitForSeconds(0.8f);
                Shot(tag + "16_battle_tip");
                yield return null;
                int tips = 0;
                while (screen.tutorialHold)
                {
                    tips++;
                    screen.ShowNextTip();
                    yield return null;
                }
                Debug.Log($"[prologue] 1턴 안내 {tips}칸");
                for (int turn = 1; turn <= 14 && screen.session != null && screen.session.Phase == BattlePhase.Planning; turn++)
                {
                    foreach (var card in screen.session.Arthurs[screen.Me].Hand.ToList())
                        if (screen.PickedCost + card.Card.Cost <= screen.session.Cost)
                            screen.ToggleCard(card.InstanceId);
                    screen.Confirm();
                    while (screen.session != null && !screen.resolving && screen.session.Phase == BattlePhase.Planning)
                        yield return null;
                    while (screen.resolving)
                        yield return null;
                    yield return new WaitForSeconds(0.4f);
                    while (screen.tutorialHold)
                    {
                        screen.ShowNextTip();
                        yield return null;
                    }
                }
                yield return new WaitForSeconds(2.6f);
                Shot(tag + "17_result");
                yield return null;

                screen.ReturnToGuild();
                yield return new WaitForSeconds(0.6f);
                yield return StepDialogue(tag, new Dictionary<string, string>
                {
                    { "pro.ret.w#0", "18_return" }, { "pro.ret.w2#0", "19_return_seal" }, { "pro.gift2#0", "20_gift" },
                }, new Dictionary<string, int>());
                yield return new WaitForSeconds(0.9f);
                Shot(tag + "21_goal_born");
                yield return null;
                Debug.Log($"[prologue] {jobKey} 끝 · pro:done {TownProgress.Has(screen.profile, "pro:done")} · 선물 {TownProgress.Has(screen.profile, "item:bookmark")} · born-1 {TownProgress.Has(screen.profile, "q:born-1:done")}");

                screen.TravelTo("field", new Vector2(1900, 1600), 2);
                yield return new WaitForSeconds(0.8f);
                Shot(tag + "22_field_goal");
                yield return null;
                var born = TownData.Npc("born");
                screen.StartDialogue(TownScript.StartFor(born, screen.profile, screen.myJob), born);
                yield return StepDialogue(tag, new Dictionary<string, string> { { "born-2.meet#2", "23_born" } }, new Dictionary<string, int> { { "born-2.offer.plain", 1 } });
                yield return new WaitForSeconds(0.4f);
                // 살펴보기 말풍선 (긴 줄이 머리 위에서 어떻게 감기는지)
                screen.PickInteract(born, born.Actions.First(a => a.Kind == TownActionKind.Observe));
                yield return new WaitForSeconds(0.6f);
                Shot(tag + "24_observe");
                yield return null;
                Application.Quit();
            }

            /// <summary>대화를 끝까지 넘긴다. "노드#줄" 또는 "노드#choice"에서 한 장, 선택지는 picks의 번호(없으면 첫째), 파티 이름 칸엔 「손님」.</summary>
            private IEnumerator StepDialogue(string tag, Dictionary<string, string> shots, Dictionary<string, int> picks)
            {
                int guard = 0;
                int lines = 0;
                while (screen.dialogue != null && guard++ < 600)
                {
                    var view = screen.dialogue;
                    if (view.Closing)
                    {
                        yield return null;
                        continue;
                    }
                    if (view.WaitingName)
                    {
                        yield return new WaitForSecondsRealtime(0.6f);
                        Shot(tag + "12_party_name");
                        yield return null;
                        var entry = screen.overlayLayer.Find("NameEntry");
                        if (entry != null)
                            UnityEngine.Object.Destroy(entry.gameObject);
                        screen.partyNameSubmit?.Invoke("손님");
                        yield return new WaitForSecondsRealtime(0.4f);
                        continue;
                    }
                    if (view.ChoicesShown)
                    {
                        string choiceKey = view.Node.Id + "#choice";
                        if (shots.TryGetValue(choiceKey, out var choiceShot))
                        {
                            yield return new WaitForSecondsRealtime(0.5f);
                            Shot(tag + choiceShot);
                            yield return null;
                            shots.Remove(choiceKey);
                        }
                        screen.PickDialogueChoice(picks.TryGetValue(view.Node.Id, out int pick) ? pick : 0);
                        yield return new WaitForSecondsRealtime(0.35f);
                        continue;
                    }
                    string key = view.Node.Id + "#" + view.Line;
                    if (shots.TryGetValue(key, out var shot))
                    {
                        yield return new WaitForSecondsRealtime(0.75f);
                        Shot(tag + shot);
                        yield return null;
                        shots.Remove(key);
                    }
                    screen.AdvanceDialogue();
                    yield return null;
                    if (screen.dialogue != null && screen.dialogue.Typing)
                        screen.AdvanceDialogue();
                    lines++;
                    yield return new WaitForSecondsRealtime(0.06f);
                }
                Debug.Log($"[prologue] 대화 {lines}번 넘김");
            }

            /// <summary>체험 모드 동선 그대로: 타이틀 → 이름 → 출격 준비 → 첫 전투(안내 한 칸) → 끝까지 → 정산 → 광장.</summary>
            private IEnumerator RunFestival()
            {
                screen.ShowTitle();
                yield return new WaitForSeconds(1.4f);
                Shot("f1_title");
                yield return null;
                screen.BeginFestival();
                yield return new WaitForSeconds(0.8f);
                Shot("f2_name");
                yield return null;
                screen.profile.Name = "손님";
                screen.ShowFestivalSetup();
                yield return new WaitForSeconds(1.0f);
                Shot("f3_setup");
                yield return null;
                screen.StartBattle();
                while (screen.introHold)
                    yield return null;
                yield return new WaitForSeconds(0.8f);
                Shot("f4_battle_tip");
                yield return null;
                int tips = 0;
                while (screen.tutorialHold)
                {
                    tips++;
                    screen.ShowNextTip();
                    yield return null;
                }
                Debug.Log($"[festival] 1턴 안내 {tips}칸");
                for (int turn = 1; turn <= 14 && screen.session != null && screen.session.Phase == BattlePhase.Planning; turn++)
                {
                    foreach (var card in screen.session.Arthurs[screen.Me].Hand.ToList())
                        if (screen.PickedCost + card.Card.Cost <= screen.session.Cost)
                            screen.ToggleCard(card.InstanceId);
                    screen.Confirm();
                    while (screen.session != null && !screen.resolving && screen.session.Phase == BattlePhase.Planning)
                        yield return null;
                    while (screen.resolving)
                        yield return null;
                    yield return new WaitForSeconds(0.4f);
                    while (screen.tutorialHold)
                    {
                        screen.ShowNextTip();
                        yield return null;
                    }
                }
                yield return new WaitForSeconds(2.6f);
                Shot("f5_result");
                yield return null;
                screen.FestivalToTown();
                yield return new WaitForSeconds(1.4f);
                Shot("f6_town");
                yield return null;
                screen.OpenLobbyMenu();
                yield return new WaitForSecondsRealtime(0.8f);
                Shot("f7_town_menu");
                yield return null;
                // 5분 무입력 복귀 15초 전 띠 (실제로 기다리지 않고 띄워만 본다)
                screen.ShowIdleWarn(12);
                yield return new WaitForSecondsRealtime(0.4f);
                Shot("f8_idle_warn");
                yield return null;
                Application.Quit();
            }

            // ───────────────────────── 시연 영상 ─────────────────────────
            // -demo: 체험 흐름 → 마을 → 메뉴 → 파티 모집 → 협력 전투를 실제 속도로 돌리며 매 프레임을 JPG로 저장한다.
            // Time.captureFramerate = 30 이라 프레임마다 게임 시간이 1/30초씩 흐르고, 저장이 느려도 영상은 끊기지 않는다.
            // 장면 시작 프레임은 timeline.txt 에 적어 자막을 맞춘다. 방을 열면 room_open 파일을 써서 바깥 스크립트가 참가자를 띄운다.
            // -demopeer: 광장에 들어와 걷고 말하는 두 번째 사람 (서버가 있어야 보인다).
            private int demoFrame;
            private bool demoRecording;
            private StreamWriter demoTimeline;

            public void BeginDemo(BattleScreen target, string outputFolder, bool peer)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(peer ? RunDemoPeer() : RunDemo());
            }

            private IEnumerator RecordFrames()
            {
                string dir = Path.Combine(folder, "frames");
                Directory.CreateDirectory(dir);
                while (demoRecording)
                {
                    yield return new WaitForEndOfFrame();
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    var bytes = tex.EncodeToJPG(90);
                    UnityEngine.Object.Destroy(tex);
                    string path = Path.Combine(dir, $"f_{demoFrame:D6}.jpg");
                    System.Threading.Tasks.Task.Run(() => File.WriteAllBytes(path, bytes));
                    demoFrame++;
                }
            }

            private void Mark(string name)
            {
                demoTimeline.WriteLine($"{demoFrame}\t{name}");
                demoTimeline.Flush();
                Debug.Log($"[demo] {name} @ frame {demoFrame}");
            }

            private IEnumerator PlayMyTurn(bool chainSignal)
            {
                foreach (var card in screen.session.Arthurs[screen.Me].Hand.ToList())
                    if (screen.PickedCost + card.Card.Cost <= screen.session.Cost)
                        screen.ToggleCard(card.InstanceId);
                if (chainSignal)
                    screen.SendMySignal(SignalKind.Chain);
                yield return new WaitForSeconds(1.6f);
                screen.Confirm();
                while (screen.session != null && !screen.resolving && screen.session.Phase == BattlePhase.Planning)
                    yield return null;
                while (screen.session != null && screen.resolving)
                    yield return null;
                yield return new WaitForSeconds(0.5f);
            }

            private IEnumerator RunDemo()
            {
                Time.captureFramerate = 30;
                demoTimeline = new StreamWriter(Path.Combine(folder, "timeline.txt"), false);
                demoRecording = true;
                StartCoroutine(RecordFrames());

                screen.ShowTitle();
                Mark("title");
                yield return new WaitForSeconds(5f);
                screen.BeginFestival();
                Mark("name");
                yield return new WaitForSeconds(3f);
                screen.profile.Name = "모험가";
                screen.ShowFestivalSetup();
                Mark("setup");
                yield return new WaitForSeconds(6f);

                screen.StartBattle();
                while (screen.introHold)
                    yield return null;
                Mark("battle");
                yield return new WaitForSeconds(3.5f);
                int tips = 0;
                while (screen.tutorialHold)
                {
                    screen.ShowNextTip();
                    tips++;
                    if (tips == 1)
                        yield return new WaitForSeconds(3.5f);
                    else
                        yield return null;
                }
                Mark("battle_turns");
                for (int turn = 1; turn <= 14 && screen.session != null && screen.session.Phase == BattlePhase.Planning; turn++)
                {
                    yield return PlayMyTurn(turn == 1);
                    while (screen.tutorialHold)
                    {
                        screen.ShowNextTip();
                        yield return null;
                    }
                }
                yield return new WaitForSeconds(3f);
                Mark("result");
                yield return new WaitForSeconds(8f);

                screen.FestivalToTown();
                Mark("town");
                yield return new WaitForSeconds(2.5f);
                screen.lobbyAutoMove = new Vector2(1, 0.2f);
                yield return new WaitForSeconds(2f);
                screen.lobbyAutoMove = Vector2.zero;
                screen.SubmitLobbyChat("보급소에 새 물건 들어왔대요");
                yield return new WaitForSeconds(3f);

                var harley = ChainKnights.Core.Town.TownData.Npc("harley");
                screen.lobbyMe.Pos = screen.lobbyPos = new Vector2(1410, 880);
                screen.lobbyMe.Facing = 3;
                screen.UpdateCamera(0, true);
                yield return new WaitForSeconds(0.6f);
                screen.OpenInteractList(harley);
                Mark("talk");
                yield return new WaitForSeconds(2.5f);
                screen.PickInteract(harley, harley.Actions[0]);
                yield return new WaitForSeconds(4f);
                screen.AdvanceDialogue();
                yield return new WaitForSeconds(4f);
                screen.AdvanceDialogue();
                yield return new WaitForSeconds(3f);
                screen.CloseDialogue();
                yield return new WaitForSeconds(0.6f);

                screen.ToggleWorldMap();
                Mark("map");
                yield return new WaitForSeconds(6f);
                screen.ToggleWorldMap();
                yield return new WaitForSeconds(0.5f);

                screen.TravelTo("inn", new Vector2(1152, 420), 3);
                Mark("inn");
                yield return new WaitForSeconds(2f);
                var keeper = ChainKnights.Core.Town.TownData.Npc("innkeeper");
                screen.lobbyMe.Pos = screen.lobbyPos = new Vector2(620, 700);
                screen.UpdateCamera(0, true);
                screen.OpenInteractList(keeper);
                yield return new WaitForSeconds(2f);
                screen.PickInteract(keeper, keeper.Actions.First(a => a.Kind == ChainKnights.Core.Town.TownActionKind.Rest));
                yield return new WaitForSeconds(5f);
                screen.CloseDialogue();
                yield return new WaitForSeconds(0.5f);
                screen.TravelTo("plaza", new Vector2(1920, 900), 3);
                Mark("night");
                yield return new WaitForSeconds(3.5f);

                screen.ShowDesk();
                Mark("desk");
                yield return new WaitForSeconds(4f);
                screen.ShowDeck();
                Mark("deck");
                yield return new WaitForSeconds(6f);
                screen.ShowGacha();
                Mark("gacha");
                yield return new WaitForSeconds(2.5f);
                screen.gacha.Pull(10);
                yield return new WaitForSeconds(11f);
                screen.ShowCollection();
                Mark("collection");
                yield return new WaitForSeconds(6f);

                screen.ShowDesk();
                yield return new WaitForSeconds(1.2f);
                screen.ShowPlaza();
                Mark("party");
                yield return new WaitForSeconds(3f);
                File.WriteAllText(Path.Combine(folder, "room_open"), "1");
                screen.HostRoom();
                float deadline = Time.realtimeSinceStartup + 90;
                while (Time.realtimeSinceStartup < deadline && (screen.coop == null || screen.coop.Seat < 0 || screen.coop.Roster.Count(r => r != null && !r.IsAi) < 2))
                    yield return null;
                Mark("room");
                yield return new WaitForSeconds(3f);
                screen.ToggleReady();
                while (Time.realtimeSinceStartup < deadline && (screen.coop == null || !screen.coop.Room.CanStart(out _)))
                    yield return null;
                yield return new WaitForSeconds(1.5f);
                if (screen.coop != null && screen.coop.Room.CanStart(out _))
                {
                    screen.StartCoopFromHost();
                    while (Time.realtimeSinceStartup < deadline && screen.session == null)
                        yield return null;
                    while (screen.introHold)
                        yield return null;
                    Mark("coop_battle");
                    for (int turn = 1; turn <= 2 && screen.session != null; turn++)
                    {
                        float turnDeadline = Time.realtimeSinceStartup + 90;
                        while (Time.realtimeSinceStartup < turnDeadline && screen.session != null && !screen.coopClockRunning && !screen.resolving)
                            yield return null;
                        // 체험 모드의 첫 의뢰 안내는 협력 전투에선 넘긴다 (앞에서 이미 보여 줬다)
                        while (screen.tutorialHold)
                        {
                            screen.ShowNextTip();
                            yield return null;
                        }
                        if (screen.session == null || screen.session.Phase != BattlePhase.Planning)
                            break;
                        yield return new WaitForSeconds(1.2f);
                        yield return PlayMyTurn(turn == 1);
                        while (screen.tutorialHold)
                        {
                            screen.ShowNextTip();
                            yield return null;
                        }
                    }
                    yield return new WaitForSeconds(2f);
                }
                Mark("end");
                yield return new WaitForSeconds(4f);
                demoRecording = false;
                demoTimeline.WriteLine($"{demoFrame}\tquit");
                demoTimeline.Close();
                yield return new WaitForSeconds(1f);
                Application.Quit();
            }

            /// <summary>광장의 두 번째 사람: 들어와서 걷고 한마디 하고, 한동안 머문다.</summary>
            private IEnumerator RunDemoPeer()
            {
                screen.ShowHome();
                float deadline = Time.realtimeSinceStartup + 20;
                while (Time.realtimeSinceStartup < deadline && !screen.PlazaOnline)
                    yield return null;
                Debug.Log("[demo peer] online=" + screen.PlazaOnline);
                for (int i = 0; i < 40; i++)
                {
                    screen.lobbyAutoMove = new Vector2(i % 2 == 0 ? 1 : -1, i % 4 == 0 ? 0.3f : -0.3f);
                    yield return new WaitForSeconds(1.5f);
                    screen.lobbyAutoMove = Vector2.zero;
                    if (i % 6 == 1)
                        screen.SubmitLobbyChat(i % 12 == 1 ? "도연 왔어요~" : "보급 뽑으러 가요");
                    yield return new WaitForSeconds(4.5f);
                }
                Application.Quit();
            }

            public void BeginEnemies(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunEnemies());
            }

            /// <summary>
            /// -enemies: 의뢰마다 마지막 무리(보스 · 대련 상대)로 바로 전투를 열어 적 그림을 찍는다.
            /// 지역 의뢰 전부, 던전 · 레이드 첫 단계, 대련 셋. 파일 이름은 en_의뢰id.
            /// </summary>
            private IEnumerator RunEnemies()
            {
                screen.autoShotLastWave = true;
                var quests = QuestCatalog.Regions.SelectMany(r => r.Quests)
                    .Concat(QuestCatalog.Dungeons.Where(q => q.Id.EndsWith("1")))
                    .Concat(QuestCatalog.Raids.Take(1))
                    .Concat(QuestCatalog.Spars).ToList();
                foreach (var quest in quests)
                {
                    screen.quest = quest;
                    screen.StartBattle();
                    float start = Time.time;
                    while (screen.introHold && Time.time - start < 8f)
                        yield return null;
                    while (screen.tutorialHold && Time.time - start < 12f)
                    {
                        screen.ShowNextTip();
                        yield return null;
                    }
                    yield return new WaitForSeconds(1.2f);
                    Shot("en_" + quest.Id);
                }
                Application.Quit();
            }

            public void BeginBattle(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunBattle());
            }

            /// <summary>
            /// 전투 화면만 확인: 출격 → 카드 고르기 (두 장 고르고 대상 바꾸기) → 확정 → 공개 · 체인을 0.3초마다 → 다음 턴.
            /// -raid와 함께 쓰면 레이드 (보스 막대 · 부위 · 전체 공격 경고).
            /// </summary>
            private IEnumerator RunBattle()
            {
                if (!LaunchArgs().Contains("-raid"))
                    screen.quest = QuestCatalog.Regions[0].Quests[1];
                screen.StartBattle();
                while (screen.introHold)
                    yield return null;
                yield return new WaitForSeconds(0.8f);
                while (screen.tutorialHold)
                {
                    screen.ShowNextTip();
                    yield return null;
                }
                // -cutin fire|water|wind|...: 넷 체인 컷인만 바로 틀어 0.1초마다 찍는다 (속성마다 깨져 보이는지 확인)
                var cmd = LaunchArgs();
                int cutAt = Array.IndexOf(cmd, "-cutin");
                if (cutAt >= 0 && cutAt + 1 < cmd.Length && Enum.TryParse(cmd[cutAt + 1], true, out Element cutElement))
                {
                    screen.StartCoroutine(screen.FullChainCutIn(cutElement, new List<int> { 0, 1, 2, 3 }));
                    float start = Time.time;
                    for (int i = 0; GameObject.Find("FullChain") != null || Time.time - start < 0.2f; i++)
                    {
                        Shot($"cut_{cutElement}_{i:00}");
                        yield return new WaitForSeconds(0.1f);
                        if (Time.time - start > 4f)
                            break;
                    }
                    Application.Quit();
                    yield break;
                }
                for (int turn = 1; turn <= 3 && screen.session != null && screen.session.Phase == BattlePhase.Planning; turn++)
                {
                    yield return new WaitForSeconds(0.6f);
                    Shot($"b{turn}_0_plan");
                    foreach (var card in screen.session.Arthurs[screen.Me].Hand.ToList())
                    {
                        if (screen.PickedCost + card.Card.Cost <= screen.session.Cost)
                            screen.ToggleCard(card.InstanceId);
                    }
                    screen.CycleTarget(1);
                    yield return new WaitForSeconds(0.5f);
                    Shot($"b{turn}_1_picked");
                    if (turn == 1)
                    {
                        // 카드 상세: 내 직업 카드(각성이 나가는 것) 하나, 다른 직업 카드 하나
                        var hand = screen.session.Arthurs[screen.Me].Hand;
                        var job = screen.session.Arthurs[screen.Me].Job;
                        var mineCard = hand.FirstOrDefault(c => c.Card.IsAwakenedFor(job)) ?? hand[0];
                        var otherCard = hand.FirstOrDefault(c => !c.Card.IsAwakenedFor(job) && c.Card.Awakened != null) ?? hand[hand.Count - 1];
                        foreach (var (card, name) in new[] { (mineCard, "b1_2_detail_mine"), (otherCard, "b1_3_detail_other") })
                        {
                            screen.ShowCardDetail(card);
                            yield return new WaitForSeconds(0.45f);
                            Shot(name);
                            yield return null;
                            screen.CloseCardDetail();
                        }
                    }
                    screen.Confirm();
                    while (!screen.resolving)
                        yield return null;
                    for (int i = 0; screen.resolving && i < 24; i++)
                    {
                        yield return new WaitForSeconds(0.3f);
                        Shot($"b{turn}_2_resolve_{i:00}");
                    }
                    while (screen.resolving)
                        yield return null;
                    yield return new WaitForSeconds(0.8f);
                    while (screen.tutorialHold)
                    {
                        screen.ShowNextTip();
                        yield return null;
                    }
                }
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
            }

            public void BeginChainCheck(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunChainCheck());
            }

            /// <summary>
            /// 체인 표기 확인 (-chaincheck). 턴마다 넷이 낼 카드를 정해 넣고 공개 연출을 0.25초마다 찍는다. 낸 카드는 chain.txt에.
            /// 1턴: 두 속성이 둘씩 (체인 두 갈래가 엇갈려도 줄이 겹치지 않는지, 체인 아닌 카드가 묶여 보이지 않는지)
            /// 2턴: 나 혼자 같은 속성 두 장, 동료는 저마다 다른 속성 (체인 표시가 하나도 없어야 한다)
            /// 3턴: 적을 하나만 남기고 HP 1로 깎은 뒤 넷이 한 속성 (첫 카드에 무리가 끝나도 넷 모두 공개 · 4체인 · 컷인)
            /// </summary>
            private IEnumerator RunChainCheck()
            {
                screen.quest = QuestCatalog.Regions[0].Quests[1];
                screen.StartBattle();
                while (screen.introHold)
                    yield return null;
                yield return new WaitForSeconds(0.8f);
                while (screen.tutorialHold)
                {
                    screen.ShowNextTip();
                    yield return null;
                }
                var notes = new StreamWriter(Path.Combine(folder, "chain.txt"), false);
                for (int turn = 1; turn <= 3 && screen.session != null && screen.session.Phase == BattlePhase.Planning; turn++)
                {
                    yield return new WaitForSeconds(0.6f);
                    var s = screen.session;
                    if (turn == 3)
                    {
                        var alive = s.Enemies.Where(e => e.IsAlive).ToList();
                        for (int k = 1; k < alive.Count; k++)
                            alive[k].TakeDamage(alive[k].Hp);
                        alive[0].TakeDamage(alive[0].Hp - 1);
                        screen.SyncShown();
                        screen.FixTargets();
                        screen.RebuildIntents();
                    }
                    var plan = turn == 1 ? PlanCrossedChains(s) : turn == 2 ? PlanLoneDouble(s) : PlanAllOne(s);
                    screen.RebuildHand();
                    screen.RefreshView();
                    yield return null;
                    Shot($"c{turn}_0_hand");
                    yield return null;
                    foreach (var pair in plan)
                    {
                        var arthur = s.Arthurs[pair.Key];
                        notes.WriteLine($"turn {turn} {arthur.Name}: " + string.Join(", ", pair.Value.Select(c => $"{c.Card.NameKo}({c.Card.Element}, {c.Card.Category})")));
                        if (pair.Key == screen.Me)
                            continue;
                        var result = s.Submit(pair.Key, pair.Value.Select(c => new CardPlay(c.InstanceId, TargetFor(s, arthur, c))).ToList());
                        if (!result.Success)
                            notes.WriteLine($"  submit failed: {result.Error}");
                    }
                    notes.Flush();
                    if (plan.TryGetValue(screen.Me, out var mine))
                        foreach (var card in mine)
                            screen.ToggleCard(card.InstanceId);
                    yield return new WaitForSeconds(0.5f);
                    Shot($"c{turn}_1_picked");
                    yield return null;
                    screen.Confirm();
                    while (!screen.resolving)
                        yield return null;
                    for (int i = 0; screen.resolving && i < 44; i++)
                    {
                        yield return new WaitForSeconds(0.25f);
                        Shot($"c{turn}_2_resolve_{i:00}");
                    }
                    while (screen.resolving)
                        yield return null;
                    yield return new WaitForSeconds(0.8f);
                    while (screen.tutorialHold)
                    {
                        screen.ShowNextTip();
                        yield return null;
                    }
                }
                notes.Close();
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
            }

            private static TargetRef TargetFor(BattleSession s, Arthur arthur, CardInstance card)
            {
                var skill = card.Card.SkillFor(arthur.Job);
                if (skill.Effects.Any(e => e.Target == EffectTarget.EnemySingle))
                    return TargetRef.Enemy(s.Enemies.First(e => e.IsAlive).Index);
                if (skill.Effects.Any(e => e.Target == EffectTarget.AllySingle))
                    return TargetRef.Ally(arthur.Index);
                return TargetRef.None;
            }

            private static List<CardInstance> One(CardInstance card) => card != null ? new List<CardInstance> { card } : new List<CardInstance>();

            private static CardInstance Playable(BattleSession s, Arthur arthur, Element element)
            {
                return arthur.Hand.Where(c => c.Card.Element == element && c.Card.Cost <= s.Cost)
                    .OrderBy(c => c.Card.Category == SkillCategory.Physical || c.Card.Category == SkillCategory.Magic ? 0 : 1).FirstOrDefault();
            }

            /// <summary>모두에게 e1을 쥐여 주고, e2를 쥔 둘은 e2를, 나머지는 e1을 낸다.</summary>
            private Dictionary<int, List<CardInstance>> PlanCrossedChains(BattleSession s)
            {
                var me = s.Arthurs[screen.Me];
                var e1 = me.Hand.Where(c => c.Card.Cost <= s.Cost).OrderBy(c => c.Card.Cost).First().Card.Element;
                s.ArrangeChain(e1);
                var alive = s.Arthurs.Where(a => a.IsAlive).ToList();
                var plan = new Dictionary<int, List<CardInstance>>();
                foreach (Element e2 in Enum.GetValues(typeof(Element)))
                {
                    if (e2 == e1)
                        continue;
                    var holders = alive.Where(a => Playable(s, a, e2) != null).Take(2).ToList();
                    if (holders.Count < 2 || alive.Count - holders.Count < 2)
                        continue;
                    foreach (var a in alive)
                        plan[a.Index] = One(holders.Contains(a) ? Playable(s, a, e2) : Playable(s, a, e1));
                    return plan;
                }
                foreach (var a in alive)
                    plan[a.Index] = One(Playable(s, a, e1));
                return plan;
            }

            /// <summary>나는 같은 속성 두 장, 동료는 저마다 아직 안 나온 속성 한 장 (없으면 넘김).</summary>
            private Dictionary<int, List<CardInstance>> PlanLoneDouble(BattleSession s)
            {
                var me = s.Arthurs[screen.Me];
                var plan = new Dictionary<int, List<CardInstance>>();
                var pair = me.Hand.GroupBy(c => c.Card.Element)
                    .Select(g => g.OrderBy(c => c.Card.Cost).Take(2).ToList())
                    .FirstOrDefault(g => g.Count == 2 && g.Sum(c => c.Card.Cost) <= s.Cost)
                    ?? new List<CardInstance> { me.Hand.OrderBy(c => c.Card.Cost).First() };
                plan[screen.Me] = pair;
                var used = new HashSet<Element>(pair.Select(c => c.Card.Element));
                foreach (var a in s.Arthurs.Where(a => a.IsAlive && a.Index != screen.Me))
                {
                    var card = a.Hand.Where(c => c.Card.Cost <= s.Cost && !used.Contains(c.Card.Element)).OrderBy(c => c.Card.Cost).FirstOrDefault();
                    plan[a.Index] = card != null ? new List<CardInstance> { card } : new List<CardInstance>();
                    if (card != null)
                        used.Add(card.Card.Element);
                }
                return plan;
            }

            /// <summary>넷이 한 속성 (공격 카드를 먼저 고른다).</summary>
            private Dictionary<int, List<CardInstance>> PlanAllOne(BattleSession s)
            {
                var me = s.Arthurs[screen.Me];
                var e1 = me.Hand.Where(c => c.Card.Cost <= s.Cost)
                    .OrderBy(c => c.Card.Category == SkillCategory.Physical || c.Card.Category == SkillCategory.Magic ? 0 : 1).First().Card.Element;
                s.ArrangeChain(e1);
                var plan = new Dictionary<int, List<CardInstance>>();
                foreach (var a in s.Arthurs.Where(a => a.IsAlive))
                {
                    var card = Playable(s, a, e1);
                    plan[a.Index] = card != null ? new List<CardInstance> { card } : new List<CardInstance>();
                }
                return plan;
            }

            public void BeginFxDemo(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunFxDemo());
            }

            /// <summary>-fxdemo: 첫 적에게 무기 × 속성 타격을 하나씩 틀고 0.1 · 0.22 · 0.38 · 0.6초에 찍는다 (-fx 낱말로 거를 수 있다).</summary>
            private IEnumerator RunFxDemo()
            {
                screen.StartBattle();
                while (screen.introHold)
                    yield return null;
                yield return new WaitForSeconds(0.8f);
                while (screen.tutorialHold)
                {
                    screen.ShowNextTip();
                    yield return null;
                }
                yield return new WaitForSeconds(0.3f);
                var piece = screen.PieceFor(0, -1);
                var cases = new List<(string name, HitStyle style, Element element, bool lightning, bool crit)>();
                foreach (var (style, elements) in new (HitStyle, Element[])[]
                {
                    (HitStyle.Slash, new[] { Element.Fire, Element.Light }),
                    (HitStyle.Great, new[] { Element.Wind, Element.Dark }),
                    (HitStyle.Twin, new[] { Element.Wind }),
                    (HitStyle.Dagger, new[] { Element.Ice }),
                    (HitStyle.Thrust, new[] { Element.Light, Element.Wind }),
                    (HitStyle.Smash, new[] { Element.Fire, Element.Ice }),
                    (HitStyle.Claw, new[] { Element.Ice }),
                    (HitStyle.Core, new[] { Element.Fire, Element.Ice, Element.Wind }),
                    (HitStyle.Magic, new[] { Element.Fire, Element.Ice, Element.Wind, Element.Light, Element.Dark }),
                })
                    foreach (var element in elements)
                        cases.Add(($"{style}_{element}", style, element, false, false));
                cases.Add(("Magic_Thunder", HitStyle.Magic, Element.Wind, true, false));
                cases.Add(("Slash_Ice_crit", HitStyle.Slash, Element.Ice, false, true));
                var cmd = LaunchArgs();
                int filterAt = Array.IndexOf(cmd, "-fx");
                if (filterAt >= 0 && filterAt + 1 < cmd.Length)
                    cases = cases.Where(c => c.name.IndexOf(cmd[filterAt + 1], StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                foreach (var c in cases)
                {
                    var label = Kit.Label(screen.fxLayer, c.name, 30, Color.white, TMPro.TextAlignmentOptions.Center, look: Kit.Look.Shadow);
                    label.rectTransform.At(0.5f, 1, 0, -150, 900, 40);
                    float lead = screen.PlayAttackFx(c.style, c.element, c.lightning, c.crit, piece.Shape);
                    float t0 = Time.time;
                    int k = 0;
                    foreach (float at in new[] { 0.1f, 0.22f, 0.38f, 0.6f })
                    {
                        while (Time.time - t0 < at)
                            yield return null;
                        Shot($"hit_{c.name}_{k++}");
                    }
                    yield return new WaitForSeconds(0.9f);
                    screen.hitFx.Clear();
                    Destroy(label.gameObject);
                }
                Application.Quit();
            }

            public void BeginFxGallery(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunFxGallery());
            }

            /// <summary>-fxgallery: Cartoon FX 프리팹을 한 장에 12개씩 늘어놓고 시간별로 찍는다 (무기 · 속성별로 고르기 전 진열장).</summary>
            private IEnumerator RunFxGallery()
            {
                screen.StartBattle();
                while (screen.introHold)
                    yield return null;
                yield return new WaitForSeconds(0.5f);
                // 이펙트 층 맨 아래에 어두운 판: 왼쪽 위 넉 칸은 깜깜하게, 나머지는 전장이 비치게 (실제 바탕에서 어떤지)
                var fxSpace = GameObject.Find("HitFxView").transform.parent;
                var veil = Ui.Rect(fxSpace, "Veil").gameObject.AddComponent<Image>();
                veil.color = Ui.Ink.WithAlpha(0.93f);
                veil.raycastTarget = false;
                veil.rectTransform.Fill();
                veil.transform.SetAsFirstSibling();
                var names = screen.hitFx.Names.OrderBy(n => n, StringComparer.Ordinal).ToList();
                var cmd = LaunchArgs();
                int filterAt = Array.IndexOf(cmd, "-fx");
                if (filterAt >= 0 && filterAt + 1 < cmd.Length)
                    names = names.Where(n => n.IndexOf(cmd[filterAt + 1], StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                float scale = 1;
                int scaleAt = Array.IndexOf(cmd, "-fxscale");
                if (scaleAt >= 0 && scaleAt + 1 < cmd.Length)
                    float.TryParse(cmd[scaleAt + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out scale);
                for (int page = 0; page * 6 < names.Count; page++)
                {
                    var labels = new List<GameObject>();
                    for (int i = 0; i < 6 && page * 6 + i < names.Count; i++)
                    {
                        int col = i % 3, row = i / 3;
                        var point = new Vector2(-640 + col * 640, 250 - row * 520);
                        string name = names[page * 6 + i];
                        screen.hitFx.PlayAt(name, point, scale);
                        var label = Kit.Label(screen.fxLayer, $"{page * 6 + i:00}  {name}", 22, Color.white, TMPro.TextAlignmentOptions.Center, look: Kit.Look.Shadow);
                        label.rectTransform.At(0.5f, 0.5f, point.x, point.y - 230, 620, 30);
                        labels.Add(label.gameObject);
                    }
                    float t0 = Time.time;
                    foreach (float at in new[] { 0.1f, 0.25f, 0.45f, 0.8f, 1.3f })
                    {
                        while (Time.time - t0 < at)
                            yield return null;
                        Shot($"fx_p{page:00}_{(int)(at * 100):000}");
                    }
                    screen.hitFx.Clear();
                    foreach (var go in labels)
                        Destroy(go);
                    yield return null;
                }
                Application.Quit();
            }

            public void BeginMenus(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunMenus());
            }

            /// <summary>메뉴 화면들만 빨리 확인 (덱 편성 · 길드 보급 · 카드 도감 · 타이틀 · 이름 · 설정 · 광장).</summary>
            private IEnumerator RunMenus()
            {
                var steps = new (string name, System.Action show, float wait)[]
                {
                    ("m1_deck", () => screen.ShowDeck(), 1.3f),
                    ("m2_gacha", () => screen.ShowGacha(), 1.3f),
                    ("m2b_gacha_open", () => screen.gacha.Pull(10), 6.5f),
                    ("m3_collection", () => screen.ShowCollection(), 1.3f),
                    ("m3b_stories", () => { foreach (var k in new[] { "cat", "compass", "statue", "letter", "stele" }) ChainKnights.Core.Town.TownProgress.Set(screen.profile, "egg:" + k); screen.ShowCollection(); screen.StartCoroutine(OpenStoriesSoon()); }, 1.6f),
                    ("m4_title", () => screen.ShowTitle(), 1.3f),
                    ("m4b_credits", () => { screen.ShowTitle(); CreditsPanel.Open(screen.overlayLayer, null); }, 1.0f),
                    ("m5_name", () => { screen.ShowDesk(); NameEntry.Build(screen.overlayLayer, "모험가", _ => { }); }, 1.3f),
                    ("m6_settings", () => { screen.ShowDesk(); screen.OpenSettings(null); }, 1.3f),
                    ("m7_plaza", () => screen.ShowHome(), 1.3f),
                    ("m8_plaza_menu", () => screen.OpenLobbyMenu(), 1.3f),
                    ("m9_battle", () => screen.StartBattle(), 3.4f),
                    ("m9b_pause", () => screen.OpenPause(), 0.8f),
                };
                foreach (var (name, show, wait) in steps)
                {
                    show();
                    // 일시정지는 시간을 멈추므로 실제 시간으로 기다린다
                    yield return new WaitForSecondsRealtime(wait);
                    Shot(name);
                    yield return null;
                }
                // 마지막 장면(일시정지)은 시간이 멈춰 있으니 실제 시간으로
                yield return new WaitForSecondsRealtime(0.3f);
                Application.Quit();
            }

            public void BeginTransition(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunTransition());
            }

            /// <summary>화면 전환을 프레임 단위로 찍는다: 접수대 → 출격 준비 (Fade), 출격 (Slash + QUEST START), 결과 (Sweep).</summary>
            private IEnumerator RunTransition()
            {
                screen.ShowDesk();
                yield return new WaitForSeconds(1.2f);
                screen.ShowSetup();
                float t0 = Time.unscaledTime;
                foreach (float at in new[] { 0.03f, 0.1f, 0.18f, 0.28f, 0.4f, 0.6f })
                {
                    yield return WaitUntil(t0 + at);
                    Shot($"a_fade_{at:0.00}");
                }
                yield return new WaitForSeconds(0.8f);
                screen.StartBattle();
                t0 = Time.unscaledTime;
                foreach (float at in new[] { 0.05f, 0.12f, 0.2f, 0.3f, 0.45f, 0.7f, 1.3f, 1.95f, 2.1f, 2.25f, 2.6f })
                {
                    yield return WaitUntil(t0 + at);
                    Shot($"b_slash_{at:0.00}");
                }
                while (screen.introHold)
                    yield return null;
                yield return new WaitForSeconds(1.0f);
                Shot("c_battle");
                yield return null;
                while (screen.tutorialHold)
                {
                    screen.ShowNextTip();
                    yield return null;
                }
                screen.resolving = true;
                screen.transition.Sweep(() =>
                {
                    screen.resolving = false;
                    ResultScreen.Build(screen.overlayLayer, new ResultScreen.Data
                    {
                        Victory = true,
                        Quest = screen.CurrentQuest.Name,
                        Kind = L.T("result.kind.normal"),
                        Turns = 3, Damage = 14853, BestChain = 3, AllAlive = true,
                        Heroes = screen.session.Arthurs.Select((a, i) => new ResultScreen.Hero { Job = a.Job, Hp = a.Hp, MaxHp = a.MaxHp, Damage = 1000 * (i + 1), Mvp = i == 3 }).ToList(),
                        Actions = new[] { new Kit.KeyAction { Cap = "Enter", Label = L.T("result.again"), Primary = true } },
                        Backdrop = QuestArt.Get(screen.CurrentQuest),
                    }, screen);
                });
                t0 = Time.unscaledTime;
                foreach (float at in new[] { 0.12f, 0.25f, 0.4f, 0.55f, 0.75f, 0.95f, 1.6f })
                {
                    yield return WaitUntil(t0 + at);
                    Shot($"d_result_{at:0.00}");
                }
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
            }

            /// <summary>실제 시간이 time이 될 때까지 기다린다 (연출은 timeScale과 상관없이 돈다).</summary>
            private static IEnumerator WaitUntil(float time)
            {
                while (Time.unscaledTime < time)
                    yield return null;
            }

            public void BeginCounter(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunCounter());
            }

            /// <summary>의뢰 게시판만 빨리 확인: 지역 의뢰, 다음 줄로 옮긴 뒤, 레이드 분류.</summary>
            private IEnumerator RunCounter()
            {
                screen.ShowQuestCounter();
                yield return new WaitForSeconds(1.0f);
                Shot("91_counter");
                yield return null;
                screen.ShiftQuest(1);
                yield return new WaitForSeconds(0.5f);
                Shot("92_counter_next");
                yield return null;
                screen.OpenCategory(QuestCategory.Raid);
                yield return new WaitForSeconds(0.5f);
                Shot("93_counter_raid");
                yield return null;
                // 던전(요정) · 기사 분류: 줄마다 의뢰 그림을 찍는다 (그림체 통일 2026-12-10)
                foreach (var (category, tag) in new[] { (QuestCategory.Dungeon, "dungeon"), (QuestCategory.Boss, "knight") })
                {
                    screen.OpenCategory(category);
                    yield return new WaitForSeconds(0.5f);
                    for (int i = 0; i < 6; i++)
                    {
                        Shot($"94_counter_{tag}_{i}");
                        yield return null;
                        screen.ShiftQuest(1);
                        yield return new WaitForSeconds(0.4f);
                    }
                }
                yield return new WaitForSeconds(0.3f);
                Application.Quit();
            }

            public void BeginSetup(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunSetup());
            }

            /// <summary>출격 준비만 빨리 확인.</summary>
            private IEnumerator RunSetup()
            {
                screen.ShowSetup();
                yield return new WaitForSeconds(1.2f);
                Shot("90_setup");
                yield return new WaitForSeconds(0.3f);
                Application.Quit();
            }

            public void BeginResult(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunResult());
            }

            /// <summary>결과 화면만 빨리 확인: 전투 없이 그럴듯한 숫자로 이긴 판과 진 판을 그린다.</summary>
            private IEnumerator RunResult()
            {
                ResultScreen.Data Sample(bool victory) => new ResultScreen.Data
                {
                    Victory = victory,
                    Quest = QuestCatalog.Regions[0].Quests[0].Name,
                    Backdrop = QuestArt.Get(QuestCatalog.Regions[0].Quests[0]),
                    Kind = L.T("result.kind.normal"),
                    Turns = victory ? 3 : 7,
                    Damage = victory ? 14853 : 6210,
                    BestChain = victory ? 4 : 2,
                    AllAlive = victory,
                    Rewards = victory
                        ? new List<(string, string)> { (L.T("home.gold"), "+600"), (L.T("home.materials"), "+3"), (L.T("home.tokens"), "+1"), (L.F("result.record", L.T("result.turns")), "3") }
                        : new List<(string, string)>(),
                    Heroes = new List<ResultScreen.Hero>
                    {
                        new ResultScreen.Hero { Job = Job.Warrior, Hp = victory ? 5120 : 0, MaxHp = 6500, Damage = 6210, Mvp = victory },
                        new ResultScreen.Hero { Job = Job.Guardian, Hp = 6890, MaxHp = 7200, Damage = 2380, RoleLabel = L.T("result.contrib.taken"), RoleValue = 1140 },
                        new ResultScreen.Hero { Job = Job.Mage, Hp = victory ? 4300 : 0, MaxHp = 5600, Damage = 5903 },
                        new ResultScreen.Hero { Job = Job.Priest, Hp = 6000, MaxHp = 6000, Damage = 360, RoleLabel = L.T("result.contrib.heal"), RoleValue = 2400 },
                    },
                    Hint = victory ? null : L.F("result.hint.element", CardText.ElementName(Element.Fire), CardText.ElementName(Element.Ice), 2) + Environment.NewLine + L.T("result.hint.slow"),
                    Actions = new[]
                    {
                        new Kit.KeyAction { Cap = "Enter", Label = victory ? L.F("result.next", QuestCatalog.Regions[0].Quests[1].Name.Split('·').Last().Trim()) : L.T("result.again"), Primary = true },
                        new Kit.KeyAction { Cap = "F", Label = L.T("result.setup") },
                        new Kit.KeyAction { Cap = "Q", Label = L.T("result.home") },
                    },
                };
                foreach (bool victory in new[] { true, false })
                {
                    screen.ClearScreens();
                    ResultScreen.Build(screen.overlayLayer, Sample(victory), screen);
                    yield return new WaitForSeconds(0.35f);
                    Shot(victory ? "80_result_enter" : "82_result_fail_enter");
                    yield return new WaitForSeconds(2.2f);
                    Shot(victory ? "81_result" : "83_result_fail");
                    yield return null;
                }
                yield return new WaitForSeconds(0.3f);
                Application.Quit();
            }

            /// <summary>접수대만 빨리 확인 (리링크풍 화면을 목업과 나란히 볼 때).</summary>
            private IEnumerator RunDesk()
            {
                screen.ShowDesk();
                yield return new WaitForSeconds(0.25f);
                Shot("70_desk_enter");
                yield return new WaitForSeconds(1.2f);
                Shot("71_desk");
                yield return new WaitForSeconds(0.3f);
                Application.Quit();
            }

            /// <summary>마을 확인: 광장 → 할리 앞 할 일 목록 → 대화 카드 → 들판 → 보른 의뢰 대화·선택지·수락 → 상자.</summary>
            private IEnumerator OpenStoriesSoon()
            {
                yield return new WaitForSeconds(0.5f);
                var tab = screen.overlayLayer.GetComponentsInChildren<KitPress>().FirstOrDefault(p => p.Label != null && p.Label.text == ChainKnights.Core.Text.L.T("archive.storiesOpen"));
                tab?.Run?.Invoke();
            }

            private IEnumerator RunTown()
            {
                screen.ShowHome();
                yield return new WaitForSeconds(1.0f);
                if (screen.dialogue == null)
                    screen.StartDialogue("intro", ChainKnights.Core.Town.TownData.Npc("olga"));
                yield return new WaitForSeconds(1.0f);
                if (screen.dialogue != null)
                {
                    Shot("59_town_intro");
                    yield return null;
                    screen.CloseDialogue();
                    yield return new WaitForSeconds(0.5f);
                }
                Shot("60_town_plaza");
                yield return null;
                screen.ToggleWorldMap();
                yield return new WaitForSeconds(0.4f);
                Shot("60c_world_map");
                yield return null;
                screen.ToggleWorldMap();
                // 이스터에그 대화 (NPC 없이 대표만): 입상이 대사창 뒤에 있어야 한다
                screen.UseThing(ChainKnights.Core.Town.TownData.Things.First(t => t.Key == "compass"));
                yield return new WaitForSeconds(1.2f);
                Shot("60b_town_egg");
                yield return null;
                screen.CloseDialogue();
                yield return new WaitForSeconds(0.4f);
                var harley = ChainKnights.Core.Town.TownData.Npc("harley");
                screen.lobbyMe.Pos = screen.lobbyPos = new Vector2(1410, 880);
                screen.lobbyMe.Facing = 3;
                screen.UpdateCamera(0, true);
                yield return new WaitForSeconds(0.4f);
                screen.OpenInteractList(harley);
                yield return new WaitForSeconds(0.5f);
                Shot("61_town_list");
                yield return null;
                screen.PickInteract(harley, harley.Actions[0]);
                yield return new WaitForSeconds(1.6f);
                Shot("62_town_dialogue");
                yield return null;
                screen.AdvanceDialogue();
                yield return new WaitForSeconds(1.2f);
                Shot("63_town_dialogue_hero");
                yield return null;
                screen.ToggleDialogueLog();
                yield return new WaitForSeconds(0.4f);
                Shot("63b_town_log");
                yield return null;
                screen.ToggleDialogueLog();
                screen.CloseDialogue();
                yield return new WaitForSeconds(0.5f);

                screen.TravelTo("hall", new Vector2(1152, 400), 3);
                yield return new WaitForSeconds(0.7f);
                Shot("63c_town_hall");
                yield return null;

                var born = ChainKnights.Core.Town.TownData.Npc("born");
                screen.TravelTo("field", new Vector2(1980, 1620), 1);
                yield return new WaitForSeconds(0.6f);
                Shot("64_town_field");
                yield return null;
                screen.OpenInteractList(born);
                yield return new WaitForSeconds(0.3f);
                screen.PickInteract(born, born.Actions[0]);
                yield return new WaitForSeconds(1.4f);
                Shot("65_town_born");
                yield return null;
                // 선택지가 뜰 때까지 넘긴다 (줄 수는 대사가 바뀌면 달라진다)
                for (int i = 0; i < 12 && screen.dialogue != null && !screen.dialogue.ChoicesShown; i++)
                {
                    screen.AdvanceDialogue();
                    yield return new WaitForSeconds(0.7f);
                }
                screen.MoveChoiceCursor(1); // 패드·화살표 커서가 첫 줄에 선 모습
                yield return new WaitForSeconds(0.4f);
                Shot("66_town_choices");
                yield return null;
                screen.PickDialogueChoice(0);
                yield return new WaitForSeconds(1.2f);
                Shot("67_town_accepted");
                yield return null;
                screen.CloseDialogue();
                yield return new WaitForSeconds(0.4f);

                // 상자: 들판 왼쪽 위
                screen.lobbyMe.Pos = screen.lobbyPos = new Vector2(660, 1580);
                screen.lobbyMe.Facing = 3;
                screen.UpdateCamera(0, true);
                yield return new WaitForSeconds(0.4f);
                Shot("68_town_chest");
                yield return null;
                var chest = ChainKnights.Core.Town.TownData.Things.First(t => t.Key == "field-1");
                screen.UseThing(chest);
                yield return new WaitForSeconds(0.8f);
                Shot("69_town_chest_open");
                yield return new WaitForSeconds(0.3f);
                // 새 맵 둘러보기
                foreach (var (map, at) in new (string, Vector2)[] { ("farm", new Vector2(1920, 1000)), ("forest", new Vector2(1920, 1080)), ("fairy", new Vector2(1920, 1200)), ("deep", new Vector2(1920, 900)), ("gate", new Vector2(1920, 900)), ("inn", new Vector2(1152, 420)), ("supply", new Vector2(1152, 420)), ("smithy", new Vector2(1152, 420)), ("house", new Vector2(1152, 420)), ("pass", new Vector2(1920, 900)), ("ruins", new Vector2(1920, 900)), ("summit", new Vector2(1920, 900)), ("alley", new Vector2(1800, 600)), ("olgahouse", new Vector2(1152, 420)), ("storehouse", new Vector2(1152, 420)), ("hill", new Vector2(1920, 900)), ("spring", new Vector2(1920, 900)) })
                {
                    screen.TravelTo(map, at, 3);
                    yield return new WaitForSeconds(0.6f);
                    Shot("70_map_" + map);
                    yield return null;
                }
                // 우듬지 뒤: 숲길 소나무(940,520도트) 뒤에 서면 그 나무가 반투명
                screen.TravelTo("forest", new Vector2(2820, 1640), 3);
                yield return new WaitForSeconds(1.2f);
                Shot("71_canopy_fade");
                yield return null;
                // 시간대: 낮·저녁·밤 광장과 여관 (이긴 수 + 쉰 수로 돈다)
                int wonBefore = screen.profile.BattlesWon, restBefore = screen.profile.RestCount;
                foreach (var (name, time) in new (string, int)[] { ("72_plaza_day", 0), ("72_plaza_evening", 1), ("72_plaza_night", 2) })
                {
                    screen.profile.BattlesWon = time; screen.profile.RestCount = 0;
                    screen.TravelTo("plaza", new Vector2(1920, 900), 3);
                    yield return new WaitForSeconds(0.7f);
                    Shot(name);
                    yield return null;
                }
                screen.TravelTo("inn", new Vector2(1152, 420), 3);
                yield return new WaitForSeconds(0.6f);
                Shot("73_inn_night");
                yield return null;
                var keeper = ChainKnights.Core.Town.TownData.Npc("innkeeper");
                screen.lobbyMe.Pos = screen.lobbyPos = new Vector2(620, 700);
                screen.UpdateCamera(0, true);
                screen.OpenInteractList(keeper);
                yield return new WaitForSeconds(0.4f);
                Shot("74_inn_list");
                yield return null;
                screen.PickInteract(keeper, keeper.Actions.First(a => a.Kind == ChainKnights.Core.Town.TownActionKind.Rest));
                yield return new WaitForSeconds(0.5f);
                Shot("75_inn_rest");
                yield return null;
                if (screen.lobbyMenu != null) { Destroy(screen.lobbyMenu.gameObject); screen.lobbyMenu = null; }
                // 마을 사람 8명: 사람마다 제 도트 · 입상 (그림체 통일 2026-12-10)
                foreach (var key in new[] { "farmer", "guard", "innkeeper", "shopkeeper", "smith", "hermit", "scholar", "hunter" })
                {
                    var npc = ChainKnights.Core.Town.TownData.Npc(key);
                    screen.TravelTo(npc.Map, new Vector2(npc.X, npc.Y - 110), 3);
                    yield return new WaitForSeconds(0.6f);
                    screen.OpenInteractList(npc);
                    yield return new WaitForSeconds(0.3f);
                    screen.PickInteract(npc, npc.Actions[0]);
                    yield return new WaitForSeconds(1.4f);
                    Shot("76_talk_" + key);
                    yield return null;
                    screen.CloseDialogue();
                    yield return new WaitForSeconds(0.3f);
                }
                screen.profile.BattlesWon = wonBefore; screen.profile.RestCount = restBefore;
                Debug.Log("AutoShot town: flags=" + string.Join(",", screen.profile.TownFlags));
                Application.Quit();
            }

            public void BeginWalk(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunWalk());
            }

            /// <summary>
            /// 광장 걷기 느낌 확인: 오른쪽으로 걷다 서고, 대각선으로 달린다. 0.15초마다 찍고,
            /// 걸음마다 위치 · 속도 · 프레임을 walk.txt에 적는다 (출발 · 멈춤이 얼마나 빠른지 숫자로 본다).
            /// </summary>
            private IEnumerator RunWalk()
            {
                screen.ShowHome();
                yield return new WaitForSeconds(1.2f);
                var log = new System.Text.StringBuilder("t\tx\ty\tvx\tvy\tframe\tcam_x\n");
                float start = Time.time;
                void Note() => log.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0:0.00}\t{1:0}\t{2:0}\t{3:0}\t{4:0}\t{5}\t{6:0}\n",
                    Time.time - start, screen.lobbyMe.Pos.x, screen.lobbyMe.Pos.y, screen.lobbyVel.x, screen.lobbyVel.y,
                    screen.lobbyMe.Moving ? (int)screen.lobbyMe.Anim % 4 : 1, screen.lobbyCam.x);
                var legs = new (Vector2 move, bool run, float seconds, string name)[]
                {
                    (new Vector2(1, 0), false, 1.2f, "a_walk"),
                    (Vector2.zero, false, 0.45f, "b_stop"),
                    (new Vector2(-1, 1), true, 1.0f, "c_run_diag"),
                    (Vector2.zero, false, 0.45f, "d_stop"),
                };
                foreach (var (move, run, seconds, name) in legs)
                {
                    screen.lobbyAutoMove = move;
                    screen.lobbyAutoRun = run;
                    int shot = 0;
                    for (float t = 0; t < seconds; t += 0.15f)
                    {
                        Note();
                        Shot($"{name}_{shot++:00}");
                        yield return new WaitForSeconds(0.15f);
                    }
                }
                screen.lobbyAutoMove = Vector2.zero;
                screen.lobbyAutoRun = false;
                File.WriteAllText(Path.Combine(folder, "walk.txt"), log.ToString());
                yield return new WaitForSeconds(0.3f);
                Application.Quit();
            }

            public void BeginPlaza(BattleScreen target, string outputFolder)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunPlazaTest());
            }

            /// <summary>광장 동기화 확인: -server 주소에 붙어 조금 걷고 채팅한 뒤 찍는다. 두 창을 함께 띄우면 서로가 보인다.</summary>
            private IEnumerator RunPlazaTest()
            {
                screen.ShowHome();
                float deadline = Time.realtimeSinceStartup + 15;
                while (Time.realtimeSinceStartup < deadline && !screen.PlazaOnline)
                    yield return null;
                if (!screen.PlazaOnline)
                {
                    Debug.LogError("AutoShot plaza: not online (" + (screen.plaza != null ? screen.plaza.Error : "no link") + ")");
                    Shot("50_plaza_offline");
                    yield return null;
                    Application.Quit(1);
                    yield break;
                }
                // 이름마다 다른 쪽으로 걷는다
                bool left = screen.profile.Name == "가렌";
                screen.lobbyAutoMove = new Vector2(left ? -1 : 1, 0.3f);
                yield return new WaitForSeconds(1.6f);
                screen.lobbyAutoMove = Vector2.zero;
                yield return new WaitForSeconds(0.3f);
                screen.SubmitLobbyChat(screen.profile.Name + " 왔어요~");
                yield return new WaitForSeconds(6f);
                Shot("50_plaza_online");
                yield return new WaitForSeconds(2f);
                Debug.Log("AutoShot plaza: peers=" + screen.plazaPeers.Count);
                Application.Quit();
            }

            public void BeginCoopMatch(BattleScreen target, string outputFolder, string role)
            {
                screen = target;
                folder = outputFolder;
                if (!Web.WebBridge.IsWeb)
                    Directory.CreateDirectory(folder);
                StartCoroutine(RunCoopMatch(role));
            }

            private static string ArgAfter(string name, string fallback = null)
            {
                var args = LaunchArgs();
                int at = Array.IndexOf(args, name);
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : fallback;
            }

            /// <summary>
            /// 여럿이 한 광장에서 파티 여러 개로 한 판씩 (-coopmatch host | join:방장이름). 실제 광장 서버 중계로 붙는다.
            /// -plazaname 이름, -coopjob 직업, -coopsize 사람 수(방장 포함, 기본 4). 방장은 그 수가 다 앉고 준비하면 출발한다.
            /// 모두 손패를 코스트만큼 내며 전투가 끝날 때까지 둔다. 시각은 로그의 COOPMATCH 줄로 남긴다.
            /// </summary>
            private IEnumerator RunCoopMatch(string role)
            {
                bool host = role == "host";
                string hostName = host ? null : role.StartsWith("join:") ? role.Substring(5) : null;
                string me = ArgAfter("-plazaname", host ? "방장" : "참가");
                int size = int.TryParse(ArgAfter("-coopsize", "4"), out int n) ? n : 4;
                float t0 = Time.realtimeSinceStartup;
                void Log(string what) => Debug.Log($"COOPMATCH {me} t={Time.realtimeSinceStartup - t0:0.0} {what}");
                void Fail(string what)
                {
                    Debug.LogError($"COOPMATCH {me} t={Time.realtimeSinceStartup - t0:0.0} FAIL {what}");
                    Shot("fail_" + me);
                    Application.Quit(1);
                }

                screen.autoPlazaName = me;
                screen.profile.Name = me;
                if (Enum.TryParse(ArgAfter("-coopjob", "warrior"), true, out Job job) && job != Job.None)
                    screen.myJob = job;
                if (DeckRules.Validate(screen.profile, screen.profile.DeckFor(screen.myJob)) != null)
                {
                    // 이 직업 덱이 안 맞으면 맞는 직업으로 (참가자는 덱이 맞아야 준비할 수 있다)
                    var ok = new[] { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest }.FirstOrDefault(j => DeckRules.Validate(screen.profile, screen.profile.DeckFor(j)) == null);
                    Log($"deck for {screen.myJob} invalid, using {ok}");
                    if (ok != Job.None)
                        screen.myJob = ok;
                }

                screen.ShowHome();
                float deadline = Time.realtimeSinceStartup + 30;
                while (Time.realtimeSinceStartup < deadline && !screen.PlazaOnline)
                    yield return null;
                if (!screen.PlazaOnline)
                {
                    Fail("plaza offline " + (screen.plaza != null ? screen.plaza.Error : "no link"));
                    yield break;
                }
                Log($"plaza online id={screen.plazaMyId} job={screen.myJob}");
                yield return new WaitForSeconds(0.5f);
                screen.ShowPlaza();
                yield return new WaitForSeconds(0.5f);

                if (host)
                {
                    screen.HostRoom();
                    Log("room opened code=" + RoomCode.Encode(screen.plazaMyId));
                }
                else
                {
                    deadline = Time.realtimeSinceStartup + 90;
                    (int id, string name) room = default;
                    while (Time.realtimeSinceStartup < deadline)
                    {
                        room = screen.OpenRooms().FirstOrDefault(r => r.name == hostName);
                        if (room.name != null)
                            break;
                        yield return new WaitForSeconds(0.5f);
                    }
                    if (room.name == null)
                    {
                        Fail("no room of " + hostName + " (open: " + string.Join(",", screen.OpenRooms().Select(r => r.name)) + ")");
                        yield break;
                    }
                    screen.JoinRoomOf(room.id, room.name);
                    Log("joining " + hostName);
                }

                deadline = Time.realtimeSinceStartup + 120;
                while (Time.realtimeSinceStartup < deadline && (screen.coop == null || screen.coop.Seat < 0))
                    yield return null;
                if (screen.coop == null || screen.coop.Seat < 0)
                {
                    Fail("no seat");
                    yield break;
                }
                Log("seated seat=" + screen.coop.Seat);
                if (!host)
                {
                    yield return new WaitForSeconds(0.5f);
                    screen.ToggleReady();
                    Log("ready");
                }
                else
                {
                    while (Time.realtimeSinceStartup < deadline && (screen.coop == null
                        || screen.coop.Roster.Count(r => r != null && !r.IsAi) < size || !screen.coop.Room.CanStart(out _)))
                        yield return null;
                    if (screen.coop == null || !screen.coop.Room.CanStart(out _))
                    {
                        Fail("party not ready: humans=" + (screen.coop?.Roster.Count(r => r != null && !r.IsAi) ?? 0));
                        yield break;
                    }
                    yield return new WaitForSeconds(0.5f);
                    Log("start humans=" + screen.coop.Roster.Count(r => r != null && !r.IsAi));
                    screen.StartCoopFromHost();
                }

                deadline = Time.realtimeSinceStartup + 120;
                while (Time.realtimeSinceStartup < deadline && screen.session == null)
                    yield return null;
                if (screen.session == null)
                {
                    Fail("battle did not start");
                    yield break;
                }
                while (screen.introHold)
                    yield return null;
                Log("battle " + screen.CurrentQuest.Id + " party=" + string.Join(",", screen.coop.Roster.Select(r => r == null ? "-" : (r.IsAi ? "AI:" : "") + r.Name + "/" + r.Job)));
                Shot($"start_{me}");
                yield return null;

                int turn = 0;
                float battleEnd = Time.realtimeSinceStartup + 900;
                while (screen.session != null && screen.session.Phase != BattlePhase.Ended && Time.realtimeSinceStartup < battleEnd)
                {
                    // 내 차례(계획 시계가 돌기)까지
                    while (screen.session != null && screen.session.Phase != BattlePhase.Ended && !screen.coopClockRunning && Time.realtimeSinceStartup < battleEnd)
                        yield return null;
                    if (screen.session == null || screen.session.Phase == BattlePhase.Ended)
                        break;
                    turn++;
                    yield return new WaitForSeconds(0.5f + UnityEngine.Random.value);
                    if (!screen.resolving && screen.session.Phase == BattlePhase.Planning)
                    {
                        foreach (var card in screen.session.Arthurs[screen.Me].Hand.ToList())
                            if (screen.PickedCost + card.Card.Cost <= screen.session.Cost)
                                screen.ToggleCard(card.InstanceId);
                        float sent = Time.realtimeSinceStartup;
                        screen.Confirm();
                        // 모두 확정하고 호스트가 판정을 돌려줄 때까지 (다른 셋을 기다리는 시간 포함)
                        while (screen.session != null && !screen.resolving && screen.session.Phase != BattlePhase.Ended && Time.realtimeSinceStartup < battleEnd)
                            yield return null;
                        Log($"turn {turn} confirmed, resolve after {Time.realtimeSinceStartup - sent:0.00}s");
                    }
                    while (screen.session != null && screen.resolving)
                        yield return null;
                }
                if (screen.session == null || screen.session.Phase != BattlePhase.Ended)
                {
                    Fail("battle unfinished after turn " + turn);
                    yield break;
                }
                Log($"END {screen.session.Outcome} turns={screen.session.Turn}");
                yield return new WaitForSeconds(4f);
                Shot($"end_{me}");
                yield return new WaitForSeconds(host ? 3f : 1f);
                Application.Quit();
            }

            public void BeginCoop(BattleScreen target, string outputFolder, bool host, string address)
            {
                screen = target;
                folder = outputFolder;
                Directory.CreateDirectory(folder);
                StartCoroutine(RunCoop(host, address));
            }

            /// <summary>
            /// 협력 확인: 같은 PC에서 두 개를 띄운다. 하나는 -coophost, 하나는 -coopjoin 127.0.0.1.
            /// 둘이 자리에 앉고 준비하면 호스트가 출발하고, 3턴을 함께 둔 뒤 끝낸다.
            /// </summary>
            private IEnumerator RunCoop(bool host, string address)
            {
                string tag = host ? "host" : "join";
                screen.ShowHome();
                // 광장 서버를 찾는 중(안내 방송 2.5초)이거나 붙는 중이면 끝날 때까지 기다린다: 그 전에 방을 열면 광장 없는 방이 된다
                float plazaDeadline = Time.realtimeSinceStartup + 12;
                while (Time.realtimeSinceStartup < plazaDeadline && !screen.PlazaOnline
                    && (screen.plazaDiscovery != null || (screen.plaza != null && (screen.plaza.State == PlazaLink.LinkState.Connecting || screen.plaza.State == PlazaLink.LinkState.Connected)) || Time.realtimeSinceStartup < 4))
                    yield return null;
                Debug.Log("AutoShot coop: plaza online=" + screen.PlazaOnline);
                yield return new WaitForSeconds(0.8f);
                screen.ShowPlaza();
                yield return new WaitForSeconds(0.6f);
                Shot($"50_plaza_entry_{tag}");
                yield return null;
                if (!host)
                {
                    // 참가하기 판 (주소를 적은 상태)
                    screen.plazaJoinTab = true;
                    screen.joinAddress = address;
                    screen.RefreshPlaza();
                    yield return new WaitForSeconds(0.5f);
                    Shot($"50b_plaza_join_{tag}");
                    yield return null;
                }
                if (host)
                    screen.HostRoom();
                else if (address == "relay")
                {
                    // 광장 서버 중계: 광장에 방을 연 사람이 보일 때까지 기다렸다가 그 방에 들어간다
                    float roomDeadline = Time.realtimeSinceStartup + 40;
                    while (Time.realtimeSinceStartup < roomDeadline && screen.OpenRooms().Count == 0)
                    {
                        screen.RefreshPlaza();
                        yield return new WaitForSeconds(1f);
                    }
                    var rooms = screen.OpenRooms();
                    if (rooms.Count == 0)
                    {
                        Debug.LogError("AutoShot coop: no open room on the plaza");
                        Application.Quit(1);
                        yield break;
                    }
                    screen.plazaJoinTab = true;
                    screen.joinAddress = RoomCode.Encode(rooms[0].id);
                    screen.RefreshPlaza();
                    yield return new WaitForSeconds(0.4f);
                    Shot($"50c_plaza_rooms_{tag}");
                    yield return null;
                    // 없는 코드는 막히고, 맞는 코드는 들어간다
                    screen.joinAddress = "ZZZZ";
                    screen.JoinRoom();
                    yield return new WaitForSeconds(0.3f);
                    Shot($"50d_plaza_badcode_{tag}");
                    yield return null;
                    screen.joinAddress = RoomCode.Encode(rooms[0].id);
                    screen.JoinRoom();
                }
                else
                {
                    // 호스트가 방을 열 시간을 준다
                    yield return new WaitForSeconds(1.5f);
                    screen.joinAddress = address;
                    screen.JoinRoom();
                }
                float deadline = Time.realtimeSinceStartup + 60;
                while (Time.realtimeSinceStartup < deadline && (screen.coop == null || screen.coop.Seat < 0 || screen.coop.Roster.Count(r => r != null && !r.IsAi) < 2))
                    yield return null;
                if (screen.coop == null || screen.coop.Seat < 0)
                {
                    Debug.LogError("AutoShot coop: no connection");
                    Application.Quit(1);
                    yield break;
                }
                yield return new WaitForSeconds(0.6f);
                Shot($"51_plaza_room_{tag}");
                yield return null;
                screen.ToggleReady();
                yield return new WaitForSeconds(0.6f);
                if (host)
                {
                    while (Time.realtimeSinceStartup < deadline && (screen.coop == null || !screen.coop.Room.CanStart(out _)))
                        yield return null;
                    yield return new WaitForSeconds(0.4f);
                    Shot("52_plaza_ready_host");
                    yield return null;
                    screen.StartCoopFromHost();
                }
                while (Time.realtimeSinceStartup < deadline && screen.session == null)
                    yield return null;
                if (screen.session == null)
                {
                    Debug.LogError("AutoShot coop: battle did not start");
                    Application.Quit(1);
                    yield break;
                }
                // 출격 카드가 걷혀야 첫 턴이 시작된다
                while (screen.introHold)
                    yield return null;
                Shot($"53_coop_start_{tag}");
                yield return null;

                for (int turn = 1; turn <= 3 && screen.session != null && screen.session.Phase == BattlePhase.Planning; turn++)
                {
                    float turnDeadline = Time.realtimeSinceStartup + 90;
                    while (Time.realtimeSinceStartup < turnDeadline && screen.session != null && !screen.coopClockRunning && !screen.resolving)
                        yield return null;
                    if (screen.session == null)
                        break;
                    yield return new WaitForSeconds(0.8f);
                    if (!screen.resolving && screen.session.Phase == BattlePhase.Planning)
                    {
                        foreach (var card in screen.session.Arthurs[screen.Me].Hand.ToList())
                        {
                            if (screen.PickedCost + card.Card.Cost <= screen.session.Cost)
                                screen.ToggleCard(card.InstanceId);
                        }
                        if (turn == 1)
                            screen.SendMySignal(SignalKind.Chain);
                        yield return new WaitForSeconds(0.6f);
                        Shot($"c{turn}_a_plan_{tag}");
                        yield return null;
                        screen.Confirm();
                    }
                    while (Time.realtimeSinceStartup < turnDeadline && screen.session != null && !screen.resolving)
                        yield return null;
                    for (int i = 0; screen.session != null && screen.resolving && i < 30; i++)
                    {
                        yield return new WaitForSeconds(0.25f);
                        if (i % 3 == 0)
                            Shot($"c{turn}_b_resolve_{i:00}_{tag}");
                    }
                    while (screen.session != null && screen.resolving)
                        yield return null;
                }
                yield return new WaitForSeconds(0.8f);
                Shot($"99_coop_end_{tag}");
                yield return new WaitForSeconds(host ? 1.5f : 0.5f);
                Application.Quit();
            }

            private IEnumerator Run(bool raid)
            {
                // 메인 메뉴 → 덱 편성 → 출격 준비 → 전투
                screen.ShowTitle();
                yield return new WaitForSeconds(1.4f);
                Shot("00_title");
                yield return null;
                screen.ShowHome();
                yield return new WaitForSeconds(1.0f);
                Shot("00_lobby");
                yield return null;
                // 길드 홀 문 앞으로 걸어간 상태 (E 프롬프트)
                screen.lobbyMe.Pos = screen.lobbyPos = new Vector2(1280, 900);
                screen.lobbyMe.Facing = 3;
                screen.SubmitLobbyChat("빙결룡 중급 가실 분~");
                screen.TalkToClerk();
                yield return new WaitForSeconds(0.5f);
                Shot("00_lobby_door");
                yield return null;
                screen.OpenLobbyMenu();
                yield return new WaitForSeconds(0.4f);
                Shot("00_lobby_menu");
                yield return null;
                screen.ShowDesk();
                yield return new WaitForSeconds(1.2f);
                // 찍기는 그 프레임 끝에 일어나므로, 찍은 다음 한 프레임 넘기고 화면을 바꾼다.
                Shot("00_home");
                yield return null;
                NameEntry.Build(screen.overlayLayer, "모험가", _ => { });
                yield return new WaitForSeconds(0.4f);
                Shot("00_name");
                yield return null;
                screen.ShowHome();
                yield return new WaitForSeconds(0.3f);
                screen.OpenSettings(null);
                yield return new WaitForSeconds(0.5f);
                Shot("00_settings");
                yield return null;
                screen.ShowHome();
                yield return new WaitForSeconds(0.3f);
                yield return null;
                screen.ShowDeck();
                yield return new WaitForSeconds(0.8f);
                Shot("00_deck");
                yield return null;
                screen.ShowGacha();
                yield return new WaitForSeconds(0.6f);
                Shot("00_gacha_a");
                yield return null;
                screen.gacha.Pull(10);
                for (int i = 0; i < 12; i++)
                {
                    yield return new WaitForSeconds(0.45f);
                    Shot($"00_gacha_b{i:00}");
                }
                yield return new WaitForSeconds(1.5f);
                float supplyDeadline = Time.realtimeSinceStartup + 30;
                while (screen.gacha.IsBusy && Time.realtimeSinceStartup < supplyDeadline)
                    yield return null;
                if (screen.gacha.IsBusy)
                {
                    Debug.LogError("AutoShot: supply animation did not complete within 30 seconds.");
                    Application.Quit(1);
                    yield break;
                }
                Shot("00_gacha_c");
                yield return null;
                screen.ShowCollection();
                yield return new WaitForSeconds(0.8f);
                Shot("00_collection");
                yield return null;
                // -raid면 StartAutoShotIfRequested가 고른 레이드를 게시판 구경 뒤에 되돌린다
                var chosen = screen.quest;
                screen.ShowQuestCounter();
                yield return new WaitForSeconds(0.7f);
                Shot("01_counter");
                yield return null;
                screen.quest = QuestCatalog.Regions[0].Quests[2];
                screen.ShowQuestCounter();
                yield return new WaitForSeconds(0.5f);
                Shot("01_counter_boss");
                yield return null;
                screen.quest = raid ? chosen : QuestCatalog.Regions[0].Quests[0];
                screen.ShowSetup();
                yield return new WaitForSeconds(0.6f);
                Shot("01_setup");
                yield return new WaitForSeconds(0.3f);
                screen.StartBattle();
                yield return new WaitForSeconds(1.0f);
                Shot("01_quest_start");
                while (screen.introHold)
                    yield return null;

                for (int turn = 1; turn <= 3 && screen.session.Phase == BattlePhase.Planning; turn++)
                {
                    yield return new WaitForSeconds(1.2f);
                    // 첫 전투 안내: 첫 말풍선만 찍고 나머지는 넘긴다
                    if (screen.tutorialHold)
                    {
                        Shot($"t{turn}_0_tutorial");
                        yield return null;
                        while (screen.tutorialHold)
                        {
                            screen.ShowNextTip();
                            yield return null;
                        }
                    }
                    foreach (var card in screen.session.Arthurs[screen.Me].Hand.ToList())
                    {
                        if (screen.PickedCost + card.Card.Cost <= screen.session.Cost)
                            screen.ToggleCard(card.InstanceId);
                    }
                    yield return new WaitForSeconds(0.5f);
                    Shot($"t{turn}_a_plan");
                    if (turn == 1)
                    {
                        yield return null;
                        screen.ShowCardDetail(screen.session.Arthurs[screen.Me].Hand[0]);
                        yield return new WaitForSeconds(0.4f);
                        Shot("t1_a_detail");
                        yield return null;
                        screen.CloseCardDetail();
                    }
                    screen.Confirm();

                    while (!screen.resolving)
                        yield return null;
                    for (int i = 0; screen.resolving && i < 30; i++)
                    {
                        yield return new WaitForSeconds(0.25f);
                        Shot($"t{turn}_b_resolve_{i:00}");
                    }
                    while (screen.resolving)
                        yield return null;
                }
                // 결과로 넘어가는 띠가 지나가고 숫자가 다 올라간 뒤
                yield return new WaitForSeconds(2.4f);
                Shot("99_end");
                yield return new WaitForSeconds(0.5f);
                Application.Quit();
            }

            private void Shot(string name)
            {
                // 웹 빌드는 파일로 찍을 곳이 없다 (자동 협동 시험은 로그만 남긴다)
                if (Web.WebBridge.IsWeb)
                    return;
                string path = Path.Combine(folder, name + ".png");
                if (!LaunchArgs().Contains("-render-shots"))
                {
                    ScreenCapture.CaptureScreenshot(path);
                    return;
                }

                // 숨김 창의 백 버퍼는 검게 나오거나 캡처를 지원하지 않을 수 있다.
                // 검증용으로만 캔버스를 카메라에 연결해 별도 렌더 타깃에 그린다.
                var canvas = screen.root.GetComponentInParent<Canvas>();
                var camera = Camera.main;
                var mode = canvas.renderMode;
                var worldCamera = canvas.worldCamera;
                float distance = canvas.planeDistance;
                var previousTarget = camera.targetTexture;
                var previousActive = RenderTexture.active;
                var target = RenderTexture.GetTemporary(1920, 1080, 24);
                Texture2D texture = null;
                try
                {
                    camera.targetTexture = target;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 1;
                    Canvas.ForceUpdateCanvases();
                    if (GraphicsSettings.currentRenderPipeline != null)
                        RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                    else
                        camera.Render();
                    RenderTexture.active = target;
                    texture = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                    texture.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                    texture.Apply();
                    File.WriteAllBytes(path, texture.EncodeToPNG());
                }
                finally
                {
                    camera.targetTexture = previousTarget;
                    RenderTexture.active = previousActive;
                    canvas.renderMode = mode;
                    canvas.worldCamera = worldCamera;
                    canvas.planeDistance = distance;
                    RenderTexture.ReleaseTemporary(target);
                    if (texture != null) Destroy(texture);
                    Canvas.ForceUpdateCanvases();
                }
            }
        }
    }
}
