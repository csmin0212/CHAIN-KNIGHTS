using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Net;
using ChainKnights.Core.Text;
using ChainKnights.Core.Profile;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 게임 화면의 뿌리: 메인 메뉴(HomeScreen), 덱 편성(DeckScreen), 출격 준비, 혼자 하는 전투, 결과.
    /// 전투는 내 아서 1명 + AI 동료 3명. 그림 방향은 Docs/아트_컨셉.md "모험가 길드의 서류".
    /// 판정은 모두 BattleSession이 하고, 이 클래스는 보여주기와 입력만 맡는다.
    /// </summary>
    public sealed partial class BattleScreen : MonoBehaviour
    {
        private float PlanSeconds => coop != null ? (float)coop.PlanSeconds : GameSettings.PlanSeconds;
        /// <summary>내 아서 번호. 혼자 출격은 0, 협력은 로비에서 받은 자리.</summary>
        private int Me;
        private const float RevealWidth = 150, RevealHeight = 210;
        private static readonly Job[] Jobs = { Job.Warrior, Job.Guardian, Job.Mage, Job.Priest };
        private static readonly Key[] CardKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
        private static readonly Color Bronze = Ui.Hex("#8A5A1A");

        // 출격 준비에서 고른 것
        private Job myJob = Job.Warrior;
        private PlayerProfile profile;
        private GachaScreen gacha;
        private QuestDef quest;
        private bool settingsOpen;
        private string setupRegion;
        private List<(string name, string amount)> lastReward;

        private QuestDef CurrentQuest => quest ?? (quest = QuestCatalog.NextNormal(profile.ClearedQuests) ?? QuestCatalog.Regions[0].Quests[0]);

        // 층: 배경 → 전투 → 연출 → 덮개(준비, 결과)
        private RectTransform root, battleLayer, fxLayer, overlayLayer;
        private Image background;

        // 전투 화면 조각
        private Text turnLabel, timerLabel, costLabel, deckLabel, logLabel, signalHeader, confirmLabel, toastLabel;
        private Image timerFill;
        private Text handHint;
        private CanvasGroup handHintGroup;
        private Text myHpLabel;
        private Text waveLabel;
        private Image myHpFill;
        private RectTransform elementWheel;
        private readonly Dictionary<Element, RectTransform> wheelGlyphs = new Dictionary<Element, RectTransform>();
        private RectTransform journalFull, journalCompact;
        private Text journalLast;
        private bool journalOpen;
        private RectTransform handArea, enemyArea, coinRow;
        private CanvasGroup handGroup, controlsGroup;
        private Button confirmButton, passButton;
        private readonly List<Button> signalButtons = new List<Button>();
        private readonly List<PartyWidget> party = new List<PartyWidget>();
        private readonly List<RectTransform> partyFloatAt = new List<RectTransform>();
        private readonly List<RectTransform> bubbles = new List<RectTransform>();
        private readonly List<Text> bubbleLabels = new List<Text>();
        private readonly List<Image> bubbleIcons = new List<Image>();
        private readonly Dictionary<(int enemy, int part), PieceWidget> pieces = new Dictionary<(int, int), PieceWidget>();
        private readonly HashSet<(int enemy, int part)> telegraphed = new HashSet<(int, int)>();
        private readonly List<string> log = new List<string>();

        // 전투 상태
        private BattleSession session;
        private bool resolving;
        private float timeLeft, planElapsed;
        private readonly List<int> picked = new List<int>();
        private TargetRef enemyTarget;
        private int allyTarget;
        private readonly float[] aiSubmitAt = new float[BattleRules.MaxArthurs];
        private readonly float[] aiSignalAt = new float[BattleRules.MaxArthurs];
        private Coroutine toastRoutine;
        private CanvasGroup toastGroup;
        private bool shaking;
        private int damageDealt;
        private int bestChainThisBattle;
        private RectTransform currentSlot; // 지금 효과를 처리 중인 공개 카드 (투사체 출발점)

        // 연출 중에 화면에 보이는 HP. 이벤트를 하나씩 보여주면서 실제 값까지 따라간다.
        private int[] shownArthurHp, shownEnemyHp;
        private int[][] shownPartHp;

        private void Start()
        {
            Application.targetFrameRate = 60;
            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Ui.Ink;
            }

            Ui.EnsureEventSystem();
            var canvas = Ui.CreateCanvas("BattleCanvas");
            var canvasRect = (RectTransform)canvas.transform;

            background = Ui.Rect(canvasRect, "Background").gameObject.AddComponent<Image>();
            // 바탕 그림은 비율을 지키며 캔버스를 덮는다 (16:10 창이면 위아래가 조금 잘린다).
            background.rectTransform.At(0.5f, 0.5f, 0, 0, 1920, 1080);
            var cover = background.gameObject.AddComponent<AspectRatioFitter>();
            cover.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            cover.aspectRatio = 16f / 9f;
            background.color = Ui.Ink;
            background.raycastTarget = false;
            root = Ui.SafeArea(canvas);

            battleLayer = Ui.Rect(root, "Battle").Fill();
            fxLayer = Ui.Rect(root, "Fx").Fill();
            overlayLayer = Ui.Rect(root, "Overlay").Fill();
            BuildToast();

            // 확인용 실행(-autoshot)은 내 저장을 건드리지 않고 새 데이터로 돈다.
            ProfileStore.ReadOnly = Environment.GetCommandLineArgs().Contains("-autoshot");
            profile = ProfileStore.Load();
            myJob = profile.MainJob;
            var cmd = Environment.GetCommandLineArgs();
            int nameArg = Array.IndexOf(cmd, "-name");
            if (ProfileStore.ReadOnly && nameArg >= 0 && nameArg + 1 < cmd.Length)
                profile.Name = cmd[nameArg + 1];

            GameSettings.ApplyAll();
            if (Environment.GetCommandLineArgs().Contains("-autoshot"))
                ShowHome();
            else
                ShowTitle();
            StartAutoShotIfRequested();
        }

        /// <summary>화면이 바뀔 때 검정에서 밝아진다.</summary>
        private IEnumerator FadeInScreen()
        {
            var veil = Ui.Box(root, "Veil", Ui.Ink, 1);
            screenVeil = veil;
            veil.rectTransform.Fill(inset: -600);
            veil.raycastTarget = false;
            veil.transform.SetAsLastSibling();
            for (float t = 0; t < 0.28f; t += Time.unscaledDeltaTime)
            {
                veil.color = Ui.Ink.WithAlpha(1 - t / 0.28f);
                yield return null;
            }
            screenVeil = null;
            Destroy(veil.gameObject);
        }

        /// <summary>모든 화면 위에 뜨는 짧은 알림 (플레이트 위 글씨).</summary>
        private void BuildToast()
        {
            var layer = Ui.Rect(root, "Toast").Fill();
            var plate = Ui.Plate(layer, "Plate", 0.94f, 4, Ui.Ink, Ui.Gold.WithAlpha(0.7f));
            plate.rectTransform.At(0.5f, 0, 0, 440, 720, 44);
            plate.raycastTarget = false;
            toastLabel = Ui.Label(plate.transform, "", Ui.Body, Ui.Paper, TextAnchor.MiddleCenter, bold: true);
            toastGroup = plate.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0;
        }

        private Image screenVeil;

        private void ClearScreens()
        {
            StopAllCoroutines();
            if (screenVeil != null)
                Destroy(screenVeil.gameObject);
            StartCoroutine(FadeInScreen());
            Time.timeScale = 1f;
            settingsOpen = false;
            plazaOpen = false;
            session = null;
            resolving = false;
            if (toastGroup != null)
                toastGroup.alpha = 0;
            battleLayer.anchoredPosition = Vector2.zero;
            Ui.Clear(battleLayer);
            Ui.Clear(fxLayer);
            Ui.Clear(overlayLayer);
        }

        // ───────────────────────── 메인 메뉴 · 덱 편성 ─────────────────────────

        private void ShowTitle()
        {
            ClearScreens();
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_lobby");
            string summary = profile.ClearedQuests.Count > 0 || profile.Renown > 0
                ? L.F("title.continue", profile.Name, CardText.JobName(profile.MainJob), profile.ClearedQuests.Count, QuestCatalog.All.Count, profile.Renown)
                : null;
            TitleScreen.Build(overlayLayer, this, summary, () =>
            {
                // 첫 실행: 이름을 한 번 묻는다 (확인용 실행은 건너뛴다)
                bool fresh = profile.Name == NameEntry.DefaultName && profile.ClearedQuests.Count == 0 && profile.Renown == 0;
                if (fresh && !ProfileStore.ReadOnly)
                    NameEntry.Build(overlayLayer, profile.Name, name =>
                    {
                        profile.Name = name;
                        ProfileStore.Save(profile);
                        ShowHome();
                    });
                else
                    ShowHome();
            });
        }

        private void ShowHome()
        {
            ClearScreens();
            ApplyBackground(Art.Get("Backgrounds/bg_guild_desk") != null ? "Backgrounds/bg_guild_desk" : "Backgrounds/bg_title");
            Sound.Music("bgm_lobby");
            HomeScreen.Build(overlayLayer, profile, this, new HomeScreen.Actions
            {
                Solo = ShowSetup,
                Plaza = ShowPlaza,
                Deck = ShowDeck,
                Gacha = ShowGacha,
                Collection = ShowCollection,
                Settings = () => OpenSettings(null),
                Toast = Toast,
            });
        }

        /// <summary>설정 모달. 전투 중이면 시간을 멈추고, 닫으면 다시 흐른다.</summary>
        private void OpenSettings(Action onClosed)
        {
            if (settingsOpen)
                return;
            settingsOpen = true;
            bool inBattle = session != null;
            if (inBattle)
                Time.timeScale = 0f;
            new SettingsScreen(Toast, () =>
            {
                settingsOpen = false;
                if (inBattle)
                    Time.timeScale = 1f;
                onClosed?.Invoke();
            }, ResetSave).Build(overlayLayer);
        }

        private void ResetSave()
        {
            profile = PlayerProfile.CreateNew();
            ProfileStore.Save(profile);
            myJob = profile.MainJob;
            quest = null;
            setupRegion = null;
            GameSettings.TutorialDone = false;
            Toast(L.T("pause.resetDone"));
            ShowTitle();
        }

        /// <summary>전투 일시정지: 설정 · 출격 준비로 · 접수대로.</summary>
        private void OpenPause()
        {
            if (settingsOpen || session == null)
                return;
            settingsOpen = true;
            Time.timeScale = 0f;
            var pause = Ui.Rect(overlayLayer, "Pause").Fill();
            Ui.Backdrop(pause, 0.7f, blockClicks: true);
            var panel = Ui.Frame(pause, "Panel");
            ((RectTransform)panel.transform.parent).At(0.5f, 0.5f, 0, 0, 420, 330);
            var title = Ui.Heading(panel.transform, L.T("pause.title"), Ui.H2, Ui.GoldHi, TextAnchor.MiddleCenter);
            title.rectTransform.TopLeft(0, 20, 404, 40);
            void Close()
            {
                settingsOpen = false;
                Time.timeScale = 1f;
                Destroy(pause.gameObject);
            }
            var resume = Ui.PrimaryButton(panel.transform, L.T("pause.resume"), Ui.Body, Close, out _);
            ((RectTransform)resume.transform).TopLeft(32, 84, 340, 48);
            var settings = Ui.FrameButton(panel.transform, L.T("pause.settings"), Ui.Body, () =>
            {
                Destroy(pause.gameObject);
                settingsOpen = false;
                OpenSettings(OpenPause);
            }, out _);
            ((RectTransform)settings.transform).TopLeft(32, 144, 340, 48);
            var giveUp = Ui.FrameButton(panel.transform, L.T(coop != null ? "pause.leaveParty" : "pause.giveUp"), Ui.Body,
                () => { Close(); if (coop != null) { LeaveCoop(); ShowHome(); } else ShowSetup(); }, out var giveUpLabel);
            giveUpLabel.color = Ui.Danger;
            ((RectTransform)giveUp.transform).TopLeft(32, 204, 340, 48);
            pause.gameObject.AddComponent<EscapeToClose>().OnEscape = Close;
        }

        private void ShowDeck()
        {
            ClearScreens();
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_lobby");
            new DeckScreen(profile, Toast, ShowHome).Build(overlayLayer);
        }

        private void ShowGacha()
        {
            ClearScreens();
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_lobby");
            gacha = new GachaScreen(profile, this, Toast, ShowHome);
            gacha.Build(overlayLayer);
        }

        private void ShowCollection()
        {
            ClearScreens();
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_lobby");
            new CollectionScreen(profile, this, Toast, ShowHome).Build(overlayLayer);
        }

        // ───────────────────────── 출격 준비 (의뢰 게시판) ─────────────────────────

        private void ShowSetup()
        {
            ClearScreens();
            ApplyBackground(Art.Get("Backgrounds/bg_guild_desk") != null ? "Backgrounds/bg_guild_desk" : "Backgrounds/bg_title");
            Sound.Music("bgm_lobby");

            Ui.Backdrop(overlayLayer, 0.6f);
            Ui.Header(overlayLayer, L.T("battle.quest.title"), L.T("battle.quest.subtitle"), L.T("ui.back"), ShowHome);

            // 왼쪽: 의뢰 정보 (갈바테인 양식). 위에 지역 탭, 아래 그 지역의 의뢰 목록, 그 아래 고른 의뢰의 양식.
            var board = Ui.Frame(overlayLayer, "Board");
            ((RectTransform)board.transform.parent).TopLeft(24, 124, 600, 860);
            PanelTitle(board.transform, L.T("battle.quest.info"), L.F("battle.quest.cleared", profile.ClearedQuests.Count, QuestCatalog.All.Count), 584);
            var current = CurrentQuest;
            if (setupRegion == null)
                setupRegion = current.Kind == QuestKind.Normal ? current.RegionId : current.Kind == QuestKind.Dungeon ? "dungeon" : "raid";

            var tabs = new List<(string id, string label)>();
            foreach (var region in QuestCatalog.Regions)
                tabs.Add((region.Id, region.Name.Split(' ')[0]));
            tabs.Add(("dungeon", L.T("battle.quest.dungeons")));
            tabs.Add(("raid", L.T("battle.quest.raids")));
            float tabX = 16;
            foreach (var (id, label) in tabs)
            {
                string captured = id;
                float width = label.Length * 13 + 26;
                var tab = Ui.Chip(board.transform, label, setupRegion == id, () =>
                {
                    setupRegion = captured;
                    ShowSetup();
                }, width, 34);
                ((RectTransform)tab.transform).TopLeft(tabX, 68, width, 34);
                tabX += width + 6;
            }

            IReadOnlyList<QuestDef> list = setupRegion == "dungeon" ? QuestCatalog.Dungeons
                : setupRegion == "raid" ? QuestCatalog.Raids
                : QuestCatalog.Regions.First(r => r.Id == setupRegion).Quests;
            for (int i = 0; i < list.Count; i++)
            {
                var q = list[i];
                bool unlocked = QuestCatalog.IsUnlocked(q, profile.ClearedQuests);
                var row = QuestRow(board.transform, q, unlocked, quest == q, () =>
                {
                    if (!unlocked)
                    {
                        var need = QuestCatalog.Get(q.Requires);
                        Toast(L.F("battle.quest.needFirst", need?.Name));
                        return;
                    }
                    quest = q;
                    ShowSetup();
                });
                row.TopLeft(16, 114 + i * 68, 552, 60);
            }
            QuestForm(board.transform, 16, 120 + list.Count * 68 + 8, 552, current);

            // 가운데: 내 아서 (직업을 바꾸면 사람이 바뀐다)
            var figure = Ui.Figure(overlayLayer, myJob, 560, 700, out var figureImage);
            figure.At(0.5f, 0, 0, 390, 560, 700);
            figureImage.AddShadow(0.5f, 6);
            var myTag = Ui.Plate(overlayLayer, "MyTag", 0.92f, 5, Ui.Ink, Ui.Gold.WithAlpha(0.8f));
            myTag.rectTransform.At(0.5f, 0, -110, 62, 280, 44);
            myTag.raycastTarget = false;
            Ui.Label(myTag.transform, L.F("battle.myJob", CardText.JobName(myJob)), Ui.Body, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);

            // 오른쪽: 모험가 등록증 4장
            var partyPanel = Ui.Frame(overlayLayer, "Party");
            ((RectTransform)partyPanel.transform.parent).TopRight(24, 124, 600, 860);
            PanelTitle(partyPanel.transform, L.T("battle.party.title"), L.T("battle.party.subtitle"), 584);
            for (int i = 0; i < Jobs.Length; i++)
            {
                var job = Jobs[i];
                var card = RegistrationChoice(partyPanel.transform, job, job == myJob, profile, () =>
                {
                    myJob = job;
                    profile.MainJob = job;
                    ProfileStore.Save(profile);
                    ShowSetup();
                });
                card.TopLeft(16, 72 + i * 174, 552, 166);
            }
            string problem = DeckRules.ValidateAll(profile);
            var deckNote = Ui.Label(partyPanel.transform, problem != null ? L.F("battle.party.problem", problem) : L.T("battle.party.ready"),
                Ui.Small, problem != null ? Ui.Danger : Ui.Good, TextAnchor.MiddleLeft, bold: true);
            deckNote.rectTransform.TopLeft(20, 776, 540, 24);
            var deck = Ui.FrameButton(partyPanel.transform, L.T("battle.party.deck"), Ui.Small, ShowDeck, out _);
            ((RectTransform)deck.transform).TopRight(16, 770, 120, 36);

            // 출격: 큰 둥근 빨간 버튼 (갈바테인의 Approve 자리)
            var go = Ui.RoundButton(overlayLayer, L.T("battle.go"), 36, Ui.Wax, StartBattle, out _);
            ((RectTransform)go.transform).At(0.5f, 0, 222, 118, 150, 150);
        }

        /// <summary>의뢰 목록 한 줄: 랭크 메달 + 종류 + 이름 + 깼음/잠김. 고른 것은 금선.</summary>
        private RectTransform QuestRow(Transform parent, QuestDef q, bool unlocked, bool selected, Action onClick)
        {
            var rankColor = q.Kind == QuestKind.Raid ? Ui.Wax : q.IsBoss ? Ui.Hex("#B8C4D6") : Bronze;
            var row = Ui.Plate(parent, q.Name, selected ? 0.98f : unlocked ? 0.8f : 0.5f, 5, selected ? Ui.Panel2 : (Color?)null, selected ? Ui.Gold : (Color?)null);
            var glow = Ui.Box(row.transform, "Glow", Ui.GoldHi, 5);
            glow.rectTransform.Fill();
            glow.raycastTarget = false;
            glow.color = Ui.GoldHi.WithAlpha(0);
            glow.transform.SetSiblingIndex(0);
            var medal = Ui.Circle(row.transform, "Rank", Ui.Hex("#15161B"));
            medal.rectTransform.At(0, 0.5f, 32, 0, 38, 38);
            medal.raycastTarget = false;
            var rim = Ui.Rect(medal.transform, "Rim").gameObject.AddComponent<Image>();
            rim.sprite = UiSprites.Ring(7);
            rim.color = unlocked ? rankColor : Ui.Dim.WithAlpha(0.5f);
            rim.rectTransform.Fill();
            rim.raycastTarget = false;
            Ui.Heading(medal.transform, unlocked ? q.Rank : "🔒".Length > 0 ? "—" : q.Rank, Ui.Small, unlocked ? rankColor : Ui.Dim, TextAnchor.MiddleCenter);
            string kind = q.Kind == QuestKind.Raid ? L.T("battle.kind.raid") : q.Kind == QuestKind.Dungeon ? L.T("battle.kind.dungeon") : q.IsBoss ? L.T("battle.kind.boss") : L.T("battle.kind.normal");
            var kindLabel = Ui.Label(row.transform, kind, Ui.Caption, unlocked ? rankColor : Ui.Dim, TextAnchor.UpperLeft, bold: true);
            kindLabel.rectTransform.TopLeft(64, 9, 400, 16);
            var nameLabel = Ui.Label(row.transform, q.Name, Ui.Body, selected ? Ui.GoldHi : unlocked ? Ui.Text : Ui.Dim, TextAnchor.UpperLeft, bold: true);
            nameLabel.rectTransform.TopLeft(64, 26, 400, 24);
            string state = !unlocked ? L.T("battle.quest.locked") : profile.HasCleared(q.Id) ? L.T("battle.quest.done") : selected ? "▶" : "";
            var mark = Ui.Label(row.transform, state, Ui.Small, state == L.T("battle.quest.done") ? Ui.Good : Ui.GoldHi, TextAnchor.MiddleRight, bold: true);
            mark.rectTransform.Inset(0, 0, 16, 0);
            Ui.MakeButton(row, onClick, unlocked ? glow : null, 1.01f);
            return row.rectTransform;
        }

        /// <summary>고른 의뢰의 양식: 제목, 설명, 적 무리, 보수, 의뢰 지역. 갈바테인의 의뢰 정보 패널.</summary>
        private void QuestForm(Transform parent, float x, float y, float width, QuestDef q)
        {
            Ui.Rule(parent, x, y, width);
            var titleLabel = Ui.Label(parent, "▶ " + q.Name, Ui.Body, Ui.Text, TextAnchor.UpperLeft, bold: true);
            titleLabel.rectTransform.TopLeft(x + 4, y + 16, width - 8, 26);
            var desc = Ui.Label(parent, q.Description, Ui.Small, Ui.Dim, TextAnchor.UpperLeft);
            desc.rectTransform.TopLeft(x + 8, y + 46, width - 16, 60);
            desc.lineSpacing = 1.3f;

            var waves = q.Waves();
            float ly = y + 112;
            for (int i = 0; i < waves.Count && i < 4; i++)
            {
                var names = waves[i].GroupBy(e => e.Name).Select(g => g.Count() > 1 ? $"{g.Key} ×{g.Count()}" : g.Key);
                int hp = waves[i].Sum(e => e.MaxHp);
                var line = Ui.Label(parent, L.F("battle.quest.wave", i + 1, string.Join(", ", names), hp), Ui.Small, Ui.Text, TextAnchor.UpperLeft);
                line.rectTransform.TopLeft(x + 8, ly, width - 16, 22);
                ly += 24;
            }

            var r = q.Reward;
            var parts = new List<string>();
            if (r.Gold > 0) parts.Add(L.F("battle.reward.gold", r.Gold));
            if (r.Materials > 0) parts.Add(L.F("battle.reward.materials", r.Materials));
            if (r.Tokens > 0) parts.Add(L.F("battle.reward.tokens", r.Tokens));
            if (r.Renown > 0) parts.Add(L.F("battle.reward.renown", r.Renown));
            if (r.DropCardId > 0) parts.Add(L.F("battle.reward.card", CardCatalog.Get(r.DropCardId).NameKo));
            var reward = Ui.Label(parent, L.T("battle.quest.rewardPrefix") + string.Join(" · ", parts), Ui.Small, Ui.GoldHi, TextAnchor.UpperLeft, bold: true);
            reward.rectTransform.TopLeft(x + 4, ly + 10, width - 8, 44);
            reward.lineSpacing = 1.25f;
            string regionName = QuestCatalog.RegionOf(q)?.Name ?? (q.Kind == QuestKind.Raid ? L.T("battle.region.iceCave") : L.T("battle.region.fairyWood"));
            var region = Ui.Label(parent, L.F("battle.quest.region", regionName), Ui.Caption, Ui.Dim, TextAnchor.LowerLeft);
            region.rectTransform.TopLeft(x + 4, ly + 60, 300, 20);
            var due = Ui.Label(parent, profile.HasCleared(q.Id) ? L.T("battle.quest.stateDone") : L.T("battle.quest.stateOpen"), Ui.Caption, Ui.Dim, TextAnchor.LowerRight);
            due.rectTransform.TopLeft(x + width - 300, ly + 60, 296, 20);
        }

        /// <summary>패널 머리: 제목(H2), 오른쪽 설명(Small), 아래 선.</summary>
        private static void PanelTitle(Transform panel, string title, string caption, float width)
        {
            var label = Ui.Heading(panel, title, Ui.H2 - 4, Ui.GoldHi, TextAnchor.MiddleLeft);
            label.rectTransform.TopLeft(20, 14, 400, 32);
            if (!string.IsNullOrEmpty(caption))
            {
                var hint = Ui.Label(panel, caption, Ui.Caption, Ui.Dim, TextAnchor.MiddleRight);
                hint.rectTransform.TopRight(20, 18, 340, 24);
            }
            Ui.Rule(panel, 20, 56, width - 40);
        }

        /// <summary>모험가 등록증 (갈바테인 양식): 초상 · 등급 · 종족/직업 · 등록 번호 · 덱 요약. 고른 것은 금선.</summary>
        private static RectTransform RegistrationChoice(Transform parent, Job job, bool selected, PlayerProfile profile, Action onClick)
        {
            var rootRect = Ui.Rect(parent, CardText.JobName(job));
            var card = Ui.Plate(rootRect, "Card", selected ? 0.98f : 0.8f, 6, selected ? Ui.Panel2 : (Color?)null, selected ? Ui.Gold : (Color?)null);
            card.rectTransform.Fill();
            var glow = Ui.Box(card.transform, "Glow", Ui.GoldHi, 6);
            glow.rectTransform.Fill();
            glow.raycastTarget = false;
            glow.color = Ui.GoldHi.WithAlpha(0);
            glow.transform.SetSiblingIndex(0);

            var portrait = Ui.Portrait(card.transform, job, 120, 5);
            portrait.rectTransform.TopLeft(16, 22, 120, 120);
            if (!selected)
                portrait.GetComponentInChildren<Image>().color = new Color(0.8f, 0.8f, 0.8f);

            var kind = Ui.Label(card.transform, L.T("battle.party.card"), Ui.Caption, Ui.Gold, TextAnchor.UpperLeft, bold: true);
            kind.rectTransform.TopLeft(156, 16, 240, 16);
            var name = Ui.Heading(card.transform, CardText.JobName(job), Ui.H2 - 2, selected ? Ui.GoldHi : Ui.Text, TextAnchor.UpperLeft);
            name.rectTransform.TopLeft(156, 32, 240, 34);
            var role = Ui.Label(card.transform, selected ? L.T("battle.party.mine") : L.T("battle.party.ai"), Ui.Caption, selected ? Ui.Good : Ui.Dim, TextAnchor.UpperRight, bold: true);
            role.rectTransform.TopRight(16, 18, 120, 18);

            var deck = profile.DeckFor(job);
            double average = deck.CardIds.Count > 0 ? deck.CardIds.Average(id => CardCatalog.Get(id).Cost) : 0;
            int awakened = deck.CardIds.Count(id => CardCatalog.Get(id).IsAwakenedFor(job));
            string problem = DeckRules.Validate(profile, deck);
            var meta = Ui.Label(card.transform, L.F("battle.party.race", CardText.JobName(job)), Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
            meta.rectTransform.TopLeft(156, 72, 380, 18);
            var id = Ui.Label(card.transform, L.F("battle.party.id", 1000 + (int)job * 137, JobRole(job)), Ui.Caption, Ui.Dim, TextAnchor.UpperLeft);
            id.rectTransform.TopLeft(156, 92, 380, 18);
            Ui.Rule(card.transform, 156, 116, 380);
            var battleDeck = profile.BattleDeck(job);
            string stats = problem == null ? L.F("battle.party.stats", ArthurStats.MaxHp(job, battleDeck), ArthurStats.Defense(job, battleDeck)) : "";
            var deckLine = Ui.Label(card.transform, problem != null ? problem : L.F("battle.party.deckLine", stats, average, awakened),
                Ui.Caption, problem != null ? Ui.Danger : Ui.Text, TextAnchor.UpperLeft, bold: problem != null);
            deckLine.rectTransform.TopLeft(156, 126, 380, 20);

            if (selected)
            {
                var seal = Ui.Icon(rootRect, "UI/ui_ready_check", 40);
                if (seal != null)
                    seal.rectTransform.At(0, 1, 128, -14, 40, 40);
            }
            Ui.MakeButton(card, onClick, glow, 1.01f);
            return rootRect;
        }

        private static string JobRole(Job job)
        {
            switch (job)
            {
                case Job.Warrior: return L.T("role.warrior");
                case Job.Guardian: return L.T("role.guardian");
                case Job.Mage: return L.T("role.mage");
                default: return L.T("role.priest");
            }
        }

        private void ApplyBackground(string path = null)
        {
            path = path ?? CurrentQuest.Background;
            if (Art.TryApply(background, path, Color.white))
            {
                background.preserveAspect = false;
            }
            else
            {
                background.sprite = null;
                background.color = Ui.Ink;
            }
        }

        // ───────────────────────── 전투 시작 ─────────────────────────

        private void StartBattle()
        {
            // 네 직업 덱이 모두 10장이어야 혼자 출격할 수 있다 (AI 동료도 내 덱을 쓴다).
            string problem = DeckRules.ValidateAll(profile);
            if (problem != null)
            {
                Toast(L.F("battle.deckProblem", problem));
                return;
            }
            Me = 0;
            var q = CurrentQuest;
            var jobs = new List<Job> { myJob };
            jobs.AddRange(Jobs.Where(j => j != myJob));
            var arthurs = jobs.Select((job, i) => new ArthurSetup
            {
                Name = i == Me ? L.F("battle.me", CardText.JobName(job)) : CardText.JobName(job),
                Job = job,
                MaxHp = ArthurStats.MaxHp(job, profile.BattleDeck(job)),
                PhysicalDefense = ArthurStats.Defense(job, profile.BattleDeck(job)),
                MagicDefense = ArthurStats.Defense(job, profile.BattleDeck(job)),
                Deck = profile.BattleDeck(job),
            }).ToList();

            var waves = q.Waves();
            LaunchBattle(new BattleSetup
            {
                Arthurs = arthurs,
                Enemies = waves[0],
                NextWaves = waves.Skip(1).ToList(),
                Random = new SeededBattleRandom(Environment.TickCount),
            });
        }

        /// <summary>혼자 출격과 협력이 같이 쓰는 전투 시작. 세션을 만들고 화면을 짓고 1턴을 시작한다.</summary>
        private void LaunchBattle(BattleSetup setup)
        {
            ClearScreens();
            ApplyBackground();
            var q = CurrentQuest;
            Sound.Music(q.Music);
            battleLayer.anchoredPosition = Vector2.zero;
            shaking = false;
            resolving = false;
            damageDealt = 0;
            bestChainThisBattle = 0;
            log.Clear();
            picked.Clear();
            enemyTarget = TargetRef.None;
            allyTarget = Me;
            session = new BattleSession(setup);

            BuildBattleView();
            Log($"<b>{q.Name}</b>");
            if (coop == null)
                BeginTutorialIfNeeded();
            BeginTurn();
        }

        private void BuildBattleView()
        {
            party.Clear();
            partyFloatAt.Clear();
            bubbles.Clear();
            bubbleLabels.Clear();
            bubbleIcons.Clear();
            pieces.Clear();
            signalButtons.Clear();

            // 배경은 살짝 어둡게, 아래쪽 손패 자리는 더 어둡게 깔아서 글씨가 잘 보이게 한다.
            var shade = Ui.Box(battleLayer, "Shade", Ui.Ink.WithAlpha(background.sprite != null ? 0.38f : 0f), 1);
            shade.rectTransform.Fill();
            shade.raycastTarget = false;
            var floor = Ui.Box(battleLayer, "Floor", Ui.Hex("#101116").WithAlpha(0.9f), 1);
            floor.rectTransform.Fill(0, 0, 1, 0.3f);
            floor.raycastTarget = false;
            var floorFade = Ui.Scrim(battleLayer, "FloorFade", Ui.Hex("#101116").WithAlpha(0.9f), Ui.Side.Bottom);
            floorFade.rectTransform.Fill(0, 0.3f, 1, 0.42f);
            var floorLine = Ui.Box(battleLayer, "FloorLine", Ui.GoldDark.WithAlpha(0.5f), 1);
            floorLine.rectTransform.Fill(0, 0.3f, 1, 0.3f);
            floorLine.rectTransform.offsetMax = new Vector2(0, 1);
            floorLine.raycastTarget = false;

            BuildTopBar();
            BuildEnemies();
            BuildParty();
            BuildLog();
            BuildControls();

        }

        private void BuildTopBar()
        {
            // 의뢰서: 압정에 꽂힌 양피지 + 랭크 도장
            var plate = Ui.Rect(battleLayer, "Quest");
            plate.TopLeft(Ui.Margin, Ui.Margin, 330, 74);
            plate.Rotate(-1f);
            var paper = Ui.GuildPaper(plate, "Paper", "ui_quest_paper", Ui.Paper);
            paper.rectTransform.Fill();
            paper.raycastTarget = false;
            paper.AddShadow(0.5f, 4);
            var q = CurrentQuest;
            bool raid = q.Kind == QuestKind.Raid;
            string kindText = raid ? L.T("battle.kind.raidQuest") : q.Kind == QuestKind.Dungeon ? L.T("battle.kind.dungeon") : q.IsBoss ? L.T("battle.kind.boss") : L.T("battle.kind.normal");
            var kind = Ui.Label(paper.transform, kindText, Ui.Caption, raid ? Ui.Wax : Bronze, TextAnchor.UpperLeft, bold: true);
            kind.rectTransform.TopLeft(22, 12, 220, 16);
            waveLabel = Ui.Label(paper.transform, "", Ui.Caption, Ui.PaperFaint, TextAnchor.UpperRight, bold: true);
            waveLabel.rectTransform.TopRight(70, 12, 120, 16);
            string shortName = q.Name.Contains(" · ") ? q.Name.Substring(q.Name.IndexOf(" · ", StringComparison.Ordinal) + 3) : q.Name;
            var name = Ui.Heading(paper.transform, shortName, Ui.H3, Ui.PaperInk, TextAnchor.UpperLeft);
            name.rectTransform.TopLeft(22, 32, 240, 28);
            var stamp = Ui.Stamp(paper.transform, q.Rank, raid ? Ui.Wax : Bronze, 50, 20);
            stamp.At(1, 0.5f, -36, 0, 50, 50).Rotate(12);
            Ui.Pin(plate, 0, -2, 18);

            // 턴 명판 + 그 아래 남은 시간 띠
            var turnPlate = Ui.Plate(battleLayer, "Turn", 0.9f, 5, Ui.Ink, Ui.Gold.WithAlpha(0.8f));
            turnPlate.rectTransform.At(0.5f, 1, 0, -46, 220, 54);
            turnPlate.raycastTarget = false;
            turnLabel = Ui.Banner(turnPlate.transform, "TURN 1", Ui.H2, Ui.GoldHi, TextAnchor.MiddleCenter);
            var timerGroove = Ui.Box(turnPlate.transform, "TimerGroove", Ui.Hex("#0B0C10"), 2);
            timerGroove.rectTransform.Fill(0, 0, 1, 0, 10);
            timerGroove.rectTransform.offsetMin = new Vector2(10, 4);
            timerGroove.rectTransform.offsetMax = new Vector2(-10, 8);
            timerGroove.raycastTarget = false;
            timerFill = Ui.Box(timerGroove.transform, "TimerFill", Ui.Gold, 2);
            timerFill.rectTransform.Fill();
            timerFill.type = Image.Type.Filled;
            timerFill.fillMethod = Image.FillMethod.Horizontal;
            timerFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            timerFill.raycastTarget = false;

            // TIME: 오른쪽 큰 숫자 (괴밀아)
            var timeCaption = Ui.Label(battleLayer, "TIME", Ui.Small, Ui.Gold, TextAnchor.LowerRight, bold: true);
            timeCaption.rectTransform.TopRight(40, 386, 200, 22);
            timeCaption.AddShadow(0.7f, 1);
            timerLabel = Ui.Number(battleLayer, "20", 64, Ui.Memo, TextAnchor.UpperRight);
            timerLabel.rectTransform.TopRight(36, 404, 240, 70);
            timerLabel.AddOutline(0.8f, 2);

            // 오른쪽 위: 설정 단추, 속성 상성 바퀴
            var menu = Ui.FrameButton(battleLayer, "≡", Ui.H3, OpenPause, out _);
            ((RectTransform)menu.transform).TopRight(24, 24, 44, 44);
            BuildElementWheel();
        }

        /// <summary>속성 상성 바퀴: 다섯 속성 글자를 둥글게. 고른 대상의 속성은 흰 테, 그것에 강한 속성은 밝게 커진다.</summary>
        private void BuildElementWheel()
        {
            wheelGlyphs.Clear();
            elementWheel = Ui.Rect(battleLayer, "ElementWheel");
            elementWheel.TopRight(80, 14, 96, 96);
            var back = Ui.Circle(elementWheel, "Back", Ui.Ink.WithAlpha(0.6f));
            Art.TryApply(back, "UI/ui_element_wheel", Color.white);
            back.rectTransform.Fill();
            back.raycastTarget = false;
            var elements = new[] { Element.Fire, Element.Wind, Element.Ice, Element.Light, Element.Dark };
            for (int i = 0; i < elements.Length; i++)
            {
                float angle = Mathf.PI / 2 - i * Mathf.PI * 2 / elements.Length;
                var glyph = Ui.Circle(elementWheel, elements[i].ToString(), Ui.ElementColor(elements[i]));
                glyph.rectTransform.At(0.5f, 0.5f, Mathf.Cos(angle) * 32, Mathf.Sin(angle) * 32, 26, 26);
                glyph.raycastTarget = false;
                var ring = Ui.Rect(glyph.transform, "Ring").gameObject.AddComponent<Image>();
                ring.sprite = UiSprites.Ring(6);
                ring.color = Color.white.WithAlpha(0);
                ring.rectTransform.Fill(inset: -3);
                ring.raycastTarget = false;
                var letter = Ui.Number(glyph.transform, CardText.ElementGlyph(elements[i]), 12, Color.white, TextAnchor.MiddleCenter);
                letter.AddOutline(0.7f, 1);
                wheelGlyphs[elements[i]] = glyph.rectTransform;
            }
        }

        /// <summary>어떤 속성에 강한지 (화 → 풍 → 빙 → 화, 광 ⇄ 암).</summary>
        private static Element StrongAgainst(Element target)
        {
            switch (target)
            {
                case Element.Fire: return Element.Ice;
                case Element.Wind: return Element.Fire;
                case Element.Ice: return Element.Wind;
                case Element.Light: return Element.Dark;
                default: return Element.Light;
            }
        }

        private void RefreshElementWheel()
        {
            if (elementWheel == null || session == null)
                return;
            var enemy = enemyTarget.Side == BattleSide.Enemy && enemyTarget.Index >= 0 ? session.Enemies[enemyTarget.Index] : null;
            Element? target = enemy?.Element;
            Element? strong = target.HasValue ? StrongAgainst(target.Value) : (Element?)null;
            foreach (var pair in wheelGlyphs)
            {
                bool isTarget = target == pair.Key;
                bool isStrong = strong == pair.Key;
                pair.Value.localScale = Vector3.one * (isStrong ? 1.3f : isTarget ? 1.1f : 0.85f);
                var image = pair.Value.GetComponent<Image>();
                image.color = Ui.ElementColor(pair.Key).WithAlpha(isStrong || isTarget ? 1f : 0.45f);
                var ring = pair.Value.Find("Ring").GetComponent<Image>();
                ring.color = isStrong ? Ui.GoldHi : isTarget ? Color.white.WithAlpha(0.9f) : Color.clear;
            }
        }

        private void BuildEnemies()
        {
            enemyArea = Ui.Rect(battleLayer, "Enemies");
            enemyArea.At(0.5f, 1, 0, -380, 1100, 520);

            var enemies = session.Enemies;
            if (enemies.Count == 1 && enemies[0].Parts.Count > 0)
            {
                // 부위가 있는 보스: 따로 그린 부위를 본체에 붙여 한 몸으로 보이게 한다.
                // 본체는 왼쪽(파티 쪽)을 본다. 날개는 등 뒤에서 위로 펼치고, 발톱은 가슴에서 앞으로 뻗는다.
                // 두 그림 다 원본이 반대 방향이라 좌우로 뒤집는다. 좌표는 본체 그림(480×360) 중심 기준.
                var boss = enemies[0];
                var body = new Vector2(30, -15);
                var wing = boss.Part(1);
                if (wing != null)
                    AddPiece(0, 1, wing.Name, Ui.Hex("#6FA8D6"), "Enemies/boss_glacies_wing", Color.white,
                        body + new Vector2(126, 133), 300, 225, flip: true, side: LabelSide.Right, tokensAt: 0.55f);
                AddPiece(0, -1, boss.Name, Ui.Hex("#3E6F98"), "Enemies/boss_glacies_body", Color.white, body, 480, 360, tokensAt: 0.72f);
                var claw = boss.Part(0);
                if (claw != null)
                    AddPiece(0, 0, claw.Name, Ui.Hex("#6FA8D6"), "Enemies/boss_glacies_claw", Color.white,
                        body + new Vector2(-132, -101), 240, 180, flip: true, side: LabelSide.Left, tokensAt: 0.2f);
                // 글씨는 모든 그림 위에
                var labels = Ui.Rect(enemyArea, "Labels").Fill();
                foreach (var piece in pieces.Values)
                    piece.LiftLabels(labels);
                return;
            }

            // 여러 마리: 가로로 늘어놓는다. 이름이 겹치면 A, B를 붙인다.
            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                string name = enemy.Name;
                if (enemies.Count(e => e.Name == enemy.Name) > 1)
                    name += " " + (char)('A' + enemies.Take(i).Count(e => e.Name == enemy.Name));
                var color = Color.Lerp(Ui.ElementColor(enemy.Element), Ui.Ink, 0.3f);
                var tint = Color.Lerp(Color.white, Ui.ElementColor(enemy.Element), 0.45f);
                AddPiece(i, -1, name, color, "Enemies/enemy_golem", tint, new Vector2((i - (enemies.Count - 1) / 2f) * 320, -55), 240, 240);
            }
        }

        /// <summary>적 그림 하나를 놓는다. center는 그림(Shape)의 중심 위치 (적 구역 중심 기준).</summary>
        private void AddPiece(int enemyIndex, int partIndex, string name, Color color, string art, Color artTint, Vector2 center, float w, float h,
            bool flip = false, LabelSide side = LabelSide.Above, float tokensAt = 0.5f)
        {
            var piece = PieceWidget.Build(enemyArea, name, color, art, artTint, w, h, () => OnPieceClicked(enemyIndex, partIndex), flip, side, tokensAt);
            if (partIndex < 0)
                piece.DestroyedText = "쓰러짐";
            // 위젯 바닥에서 그림 중심까지 h/2, 위젯 높이는 h+70이라 그림 중심은 위젯 중심보다 35 아래에 있다.
            piece.Root.At(0.5f, 0.5f, center.x, center.y + 35, w, h + 70);
            pieces[(enemyIndex, partIndex)] = piece;
        }

        private void BuildParty()
        {
            for (int i = 0; i < session.Arthurs.Count; i++)
            {
                int index = i;
                var arthur = session.Arthurs[i];
                var widget = PartyWidget.Build(battleLayer, arthur, i == Me, () => OnPartyClicked(index));
                float y = -158 - i * 104;
                widget.Root.At(0, 1, 24 + 150, y, 300, 92);
                party.Add(widget);
                // 아군 위의 숫자는 카드 글자를 가리지 않게 카드 오른쪽 바깥에서 떠오른다.
                var floatAt = Ui.Rect(widget.Root, "FloatAt");
                floatAt.At(1, 0.5f, 70, -10, 10, 10);
                partyFloatAt.Add(floatAt);

                // 신호 말풍선: 등록증 오른쪽에서 왼쪽을 가리킨다 (괴밀아의 "상단 갑니다").
                var note = Ui.Bubble(battleLayer, "Bubble");
                note.rectTransform.At(0, 1, 336 + 104, y + 12, 208, 54);
                note.AddShadow(0.45f, 3);
                var icon = Ui.Rect(note.transform, "Icon").gameObject.AddComponent<Image>();
                icon.rectTransform.At(0, 0.5f, 24, 2, 24, 24);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var text = Ui.Label(note.transform, "", Ui.Small, Ui.Hex("#2B2A30"), TextAnchor.MiddleLeft, bold: true);
                text.rectTransform.offsetMin = new Vector2(42, 4);
                text.rectTransform.offsetMax = new Vector2(-8, 0);
                note.gameObject.SetActive(false);
                bubbles.Add(note.rectTransform);
                bubbleLabels.Add(text);
                bubbleIcons.Add(icon);
            }
        }

        private void BuildLog()
        {
            // 모험 일지: 평소에는 마지막 한 줄만 보이는 탭, 누르면 양피지 전체가 펼쳐진다.
            journalCompact = Ui.Rect(battleLayer, "JournalTab");
            journalCompact.TopRight(24, 110, 300, 40);
            var tabPlate = Ui.Plate(journalCompact, "Plate", 0.9f, 5);
            tabPlate.rectTransform.Fill();
            var tabTitle = Ui.Label(tabPlate.transform, L.T("battle.journal"), Ui.Caption, Ui.Gold, TextAnchor.MiddleLeft, bold: true);
            tabTitle.rectTransform.Inset(12, 0, 0, 0);
            journalLast = Ui.Label(tabPlate.transform, "", Ui.Caption, Ui.Text, TextAnchor.MiddleLeft);
            journalLast.rectTransform.Inset(46, 0, 28, 0);
            journalLast.horizontalOverflow = HorizontalWrapMode.Overflow;
            journalLast.gameObject.AddComponent<RectMask2D>();
            var arrow = Ui.Label(tabPlate.transform, "▾", Ui.Small, Ui.Dim, TextAnchor.MiddleRight);
            arrow.rectTransform.Inset(0, 0, 10, 0);
            Ui.MakeButton(tabPlate, ToggleJournal, null, 1.02f);

            journalFull = Ui.Rect(battleLayer, "Journal");
            journalFull.TopRight(24, 156, 300, 300);
            var paper = Ui.PaperBox(journalFull, "Paper", 4);
            paper.rectTransform.Fill();
            paper.raycastTarget = false;
            paper.color = paper.color.WithAlpha(0.96f);
            paper.AddShadow(0.5f, 4);
            var title = Ui.Heading(paper.transform, L.T("battle.journalFull"), Ui.Body, Ui.PaperInk, TextAnchor.UpperLeft);
            title.rectTransform.TopLeft(18, 12, 200, 22);
            Ui.Rule(paper.transform, 18, 40, 264, Ui.Hex("#C9B48A"));
            var page = Ui.Rect(paper.transform, "Page");
            page.Inset(18, 14, 14, 48);
            page.gameObject.AddComponent<RectMask2D>();
            logLabel = Ui.Label(page, "", 13, Ui.PaperInk, TextAnchor.LowerLeft);
            logLabel.lineSpacing = 1.15f;
            journalFull.gameObject.SetActive(journalOpen);
        }

        private void ToggleJournal()
        {
            journalOpen = !journalOpen;
            if (journalFull != null)
                journalFull.gameObject.SetActive(journalOpen);
        }

        private void BuildControls()
        {
            // 손패
            handArea = Ui.Rect(battleLayer, "Hand");
            handArea.At(0.5f, 0, -80, 282, 1200, 340);
            handGroup = handArea.gameObject.AddComponent<CanvasGroup>();

            // 손패 위 효과 설명: 카드에 마우스를 올리면 전문이 뜬다 (카드에는 숫자만 있으므로).
            var hintPlate = Ui.Plate(battleLayer, "HandHint", 0.94f, 5, Ui.Ink, Ui.Gold.WithAlpha(0.6f));
            hintPlate.rectTransform.At(0.5f, 0, -80, 524, 720, 44);
            hintPlate.raycastTarget = false;
            handHint = Ui.Label(hintPlate.transform, "", Ui.Small, Ui.Text, TextAnchor.MiddleCenter, bold: true);
            handHint.rectTransform.Fill(inset: 6);
            handHintGroup = hintPlate.gameObject.AddComponent<CanvasGroup>();
            handHintGroup.alpha = 0;

            var controls = Ui.Rect(battleLayer, "Controls").Fill();
            controlsGroup = controls.gameObject.AddComponent<CanvasGroup>();

            // 왼쪽 아래: 내 아서 얼굴 + 큰 HP 숫자 (괴밀아)
            var me = session.Arthurs[Me];
            BuildCharacterHud(controls);
            var myName = Ui.Label(controls, me.Name, Ui.Small, Ui.GoldHi, TextAnchor.LowerLeft, bold: true);
            myName.text = $"{Ui.CharacterName(me.Job)} · {CardText.JobName(me.Job)}";
            myName.rectTransform.BottomLeft(24, 404, 280, 20);
            myName.AddShadow(0.7f, 1);
            myHpLabel = Ui.Number(controls, "", 40, Ui.Memo, TextAnchor.LowerLeft);
            myHpLabel.rectTransform.BottomLeft(24, 88, 280, 48);
            myHpLabel.AddOutline(0.8f, 2);
            var myBar = Ui.Rect(controls, "MyHp");
            myBar.BottomLeft(24, 72, 280, 12);
            myHpFill = Ui.Bar(myBar, Ui.HpGreen);
            deckLabel = Ui.Label(controls, "", Ui.Caption, Ui.Dim, TextAnchor.MiddleLeft);
            deckLabel.rectTransform.BottomLeft(24, 44, 280, 18);
            var keyHint = Ui.Label(controls, L.T("battle.keys"), Ui.Caption, Ui.Dim.WithAlpha(0.7f), TextAnchor.MiddleLeft);
            keyHint.rectTransform.BottomLeft(40, 28, 520, 18);

            // 아래 가운데: COST n / m + 주화 열
            costLabel = Ui.Number(controls, "", Ui.H3, Ui.GoldHi, TextAnchor.MiddleLeft);
            costLabel.rectTransform.BottomLeft(600, 40, 180, 32);
            coinRow = Ui.Rect(controls, "Coins");
            coinRow.anchorMin = coinRow.anchorMax = new Vector2(0, 0);
            coinRow.pivot = new Vector2(0, 0.5f);
            coinRow.anchoredPosition = new Vector2(790, 56);
            coinRow.sizeDelta = new Vector2(400, 36);
            var row = coinRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 3;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;

            // 신호: 아이콘 + 글자 칩 2×3 (오른쪽 아래, 확정 왼쪽)
            signalHeader = Ui.Label(controls, "", Ui.Small, Ui.Gold, TextAnchor.MiddleLeft, bold: true);
            signalHeader.rectTransform.BottomRight(160, 304, 316, 22);
            var signals = new[]
            {
                (SignalKind.Attack, L.T("signal.attack")), (SignalKind.NeedDefense, L.T("signal.defense")), (SignalKind.NeedHeal, L.T("signal.heal")),
                (SignalKind.Buff, L.T("signal.buff")), (SignalKind.FocusPart, L.T("signal.part")), (SignalKind.Chain, L.T("signal.chain")),
            };
            for (int i = 0; i < signals.Length; i++)
            {
                var kind = signals[i].Item1;
                var chip = Ui.FrameButton(controls, signals[i].Item2, Ui.Small, () => SendMySignal(kind), out var chipLabel);
                ((RectTransform)chip.transform).BottomRight(160 + (1 - i % 2) * 158, 252 - (i / 2) * 48, 150, 42);
                var icon = Ui.Icon(chip.transform, SignalIcon(kind), 24);
                if (icon != null)
                {
                    icon.rectTransform.At(0, 0.5f, 22, 0, 24, 24);
                    chipLabel.alignment = TextAnchor.MiddleLeft;
                    chipLabel.rectTransform.offsetMin = new Vector2(40, 4);
                }
                signalButtons.Add(chip);
            }

            // 둥근 패스(파랑)와 확정(빨강)
            confirmButton = Ui.RoundButton(controls, L.T("battle.confirm"), 34, Ui.Wax, Confirm, out confirmLabel);
            ((RectTransform)confirmButton.transform).BottomRight(44, 84, 150, 150);
            passButton = Ui.RoundButton(controls, L.T("battle.pass"), Ui.Body, Ui.Hex("#2F6FB5"), Pass, out _);
            ((RectTransform)passButton.transform).BottomRight(44, 254, 92, 92);
        }

        private static string SignalIcon(SignalKind kind)
        {
            switch (kind)
            {
                case SignalKind.Attack: return "Icons/icon_signal_attack";
                case SignalKind.NeedDefense: return "Icons/icon_signal_defense";
                case SignalKind.NeedHeal: return "Icons/icon_signal_heal";
                case SignalKind.Buff: return "Icons/icon_signal_buff";
                case SignalKind.FocusPart: return "Icons/icon_signal_part";
                default: return "Icons/icon_signal_chain";
            }
        }

        // ───────────────────────── 턴 진행 ─────────────────────────

        private void BeginTurn()
        {
            session.StartTurn();
            picked.Clear();
            timeLeft = PlanSeconds;
            planElapsed = 0;
            resolving = false;

            if (coop != null)
            {
                // 협력: AI와 시계는 호스트가 돈다. 연출을 끝냈다고 알리고 호스트의 시계(clock)를 기다린다.
                coop.ResetSubmitted();
                coopClockRunning = false;
                coopTimeoutSent = false;
                coop.Send(new NetMessage(Coop.Ready, session.Turn.ToString()));
            }
            else
            {
                for (int i = 0; i < session.Arthurs.Count; i++)
                {
                    if (i == Me)
                        continue;
                    aiSubmitAt[i] = UnityEngine.Random.Range(1.5f, 6f);
                    aiSignalAt[i] = UnityEngine.Random.value < 0.7f ? UnityEngine.Random.Range(0.6f, aiSubmitAt[i] - 0.3f) : -1;
                }
            }

            FixTargets();
            foreach (var bubble in bubbles)
                bubble.gameObject.SetActive(false);

            Log(L.F("battle.turnLog", session.Turn, session.Cost));
            SyncShown();
            RebuildIntents();
            RebuildHand();
            RefreshView();
            StartCoroutine(FadeGroup(handGroup, 1, 0.25f));
            StartCoroutine(FadeGroup(controlsGroup, 1, 0.25f));
            handGroup.interactable = controlsGroup.interactable = true;
            StartCoroutine(Banner(L.F("battle.turnBanner", session.Turn), Ui.Gold, 0.45f, L.F("battle.costSub", session.Cost), small: true));
            TutorialOnTurn(session.Turn);
        }

        private void Update()
        {
            PulseTelegraphs();
            TickCoop();
            if (session != null && !settingsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                OpenPause();
            if (session == null || resolving || session.Phase != BattlePhase.Planning || settingsOpen)
                return;
            if (tutorialHold)
                return;

            float dt = Time.deltaTime;
            bool clockRunning = coop == null || coopClockRunning;
            if (clockRunning)
            {
                planElapsed += dt;
                timeLeft -= dt;
            }

            if (coop == null)
            {
                for (int i = 0; i < session.Arthurs.Count; i++)
                {
                    if (i == Me || !session.Arthurs[i].IsAlive || session.HasSubmitted(i))
                        continue;
                    if (aiSignalAt[i] >= 0 && planElapsed >= aiSignalAt[i])
                    {
                        aiSignalAt[i] = -1;
                        SendAiSignal(i);
                    }
                    if (planElapsed >= aiSubmitAt[i])
                    {
                        session.Submit(i, BattleAI.ChoosePlays(session, i));
                        RefreshView();
                    }
                }
            }

            timerFill.fillAmount = clockRunning ? Mathf.Clamp01(timeLeft / PlanSeconds) : 1f;
            timerFill.color = clockRunning && timeLeft < 5 ? Ui.Wax : Ui.Gold;
            timerLabel.text = clockRunning ? Mathf.CeilToInt(Mathf.Max(timeLeft, 0)).ToString() : "…";
            timerLabel.color = clockRunning && timeLeft < 5 ? Ui.Danger : Ui.Memo;

            HandleKeys();
            HandleGamepad();

            if (coop == null)
            {
                bool everyoneReady = session.Arthurs.Where(a => a.IsAlive).All(a => session.HasSubmitted(a.Index));
                if (everyoneReady || timeLeft <= 0)
                    Resolve();
            }
            else if (clockRunning && timeLeft <= 0 && !coopTimeoutSent)
            {
                // 협력: 시간이 끝나면 고르던 카드를 그대로 호스트에 보낸다. 공개는 호스트가 한다.
                coopTimeoutSent = true;
                if (!MyTurnLocked)
                {
                    if (!session.Submit(Me, BuildPlays()).Success)
                        session.Submit(Me, Array.Empty<CardPlay>());
                    SendSubmitToHost();
                    Toast(L.T("coop.timeout"));
                    RefreshView();
                }
            }
        }

        private void HandleKeys()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || MyTurnLocked)
                return;
            var hand = session.Arthurs[Me].Hand;
            for (int i = 0; i < CardKeys.Length && i < hand.Count; i++)
            {
                if (keyboard[CardKeys[i]].wasPressedThisFrame)
                    ToggleCard(hand[i].InstanceId);
            }
            if (keyboard.enterKey.wasPressedThisFrame || (keyboard.spaceKey.wasPressedThisFrame && padCursor < 0))
                Confirm();
        }

        private bool MyTurnLocked => resolving || session == null || session.Phase != BattlePhase.Planning
            || !session.Arthurs[Me].IsAlive || session.HasSubmitted(Me);

        private void Resolve()
        {
            if (timeLeft <= 0)
            {
                Log(L.T("battle.timeout"));
                // 시간이 끝나면 고르던 카드를 그대로 내고, 낼 수 없으면 넘긴다.
                if (session.Arthurs[Me].IsAlive && !session.HasSubmitted(Me) && !session.Submit(Me, BuildPlays()).Success)
                    session.Submit(Me, Array.Empty<CardPlay>());
                for (int i = 0; i < session.Arthurs.Count; i++)
                {
                    if (i != Me && session.Arthurs[i].IsAlive && !session.HasSubmitted(i))
                        session.Submit(i, BattleAI.ChoosePlays(session, i));
                }
            }

            ResolveNow();
        }

        /// <summary>모두의 카드가 세션에 들어간 뒤: 처리하고 연출을 시작한다. 협력에서는 호스트의 공개 메시지가 이것을 부른다.</summary>
        private void ResolveNow()
        {
            resolving = true;
            if (handHintGroup != null)
                handHintGroup.alpha = 0;
            CloseCardDetail();
            handGroup.interactable = controlsGroup.interactable = false;
            timerFill.fillAmount = 0;
            timerLabel.text = "";
            SyncShown();
            var events = session.ResolveTurn();
            StartCoroutine(PlayResolution(events));
        }

        // ───────────────────────── 입력 ─────────────────────────

        private void ToggleCard(int instanceId)
        {
            if (MyTurnLocked)
                return;
            if (picked.Remove(instanceId))
            {
                RebuildHand();
                RefreshView();
                return;
            }

            var card = session.Arthurs[Me].FindInHand(instanceId);
            if (card == null)
                return;
            if (PickedCost + card.Card.Cost > session.Cost)
            {
                Toast(L.F("battle.toast.cost", PickedCost + card.Card.Cost, session.Cost));
                return;
            }
            picked.Add(instanceId);
            RebuildHand();
            RefreshView();
        }

        private int PickedCost => picked.Sum(id => session.Arthurs[Me].FindInHand(id)?.Card.Cost ?? 0);

        private List<CardPlay> BuildPlays()
        {
            var me = session.Arthurs[Me];
            var plays = new List<CardPlay>();
            foreach (int id in picked)
            {
                var card = me.FindInHand(id);
                if (card == null)
                    continue;
                var skill = card.Card.SkillFor(me.Job);
                var target = skill.Effects.Any(e => e.Target == EffectTarget.EnemySingle) ? enemyTarget
                    : skill.Effects.Any(e => e.Target == EffectTarget.AllySingle) ? TargetRef.Ally(allyTarget)
                    : TargetRef.None;
                plays.Add(new CardPlay(id, target));
            }
            return plays;
        }

        private void Confirm()
        {
            if (MyTurnLocked)
                return;
            if (picked.Count == 0)
            {
                Toast(L.T("battle.toast.pick"));
                return;
            }
            var result = session.Submit(Me, BuildPlays());
            if (!result.Success)
            {
                Toast(result.Error);
                return;
            }
            SendSubmitToHost();
            Sound.Play("sfx_stamp", "sfx_card_play");
            confirmButton.GetComponent<ButtonFx>().Punch(-0.12f, 0.2f);
            RefreshView();
            StartCoroutine(SendCardsAway());
        }

        /// <summary>확정한 카드가 위로 날아가며 작아지고, 나머지 손패는 어둡게 다시 깔린다.</summary>
        private IEnumerator SendCardsAway()
        {
            var flying = handArea.GetComponentsInChildren<HoverLift>().Where(l => l.KeepOnTop).ToList();
            foreach (var lift in flying)
            {
                lift.enabled = false;
                var rect = (RectTransform)lift.transform;
                var start = rect.anchoredPosition;
                var group = lift.gameObject.AddComponent<CanvasGroup>();
                StartCoroutine(Tween(0.32f, t =>
                {
                    rect.anchoredPosition = start + new Vector2(0, 260 * t);
                    rect.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, t);
                    group.alpha = 1 - t * t;
                }));
                yield return new WaitForSeconds(0.05f);
            }
            yield return new WaitForSeconds(0.3f);
            if (!resolving)
                RebuildHand();
        }

        private void Pass()
        {
            if (MyTurnLocked)
                return;
            picked.Clear();
            session.Submit(Me, Array.Empty<CardPlay>());
            SendSubmitToHost();
            RebuildHand();
            RefreshView();
        }

        private void OnPieceClicked(int enemyIndex, int partIndex)
        {
            if (session == null || resolving)
                return;
            var enemy = session.Enemies[enemyIndex];
            if (!enemy.IsAlive)
            {
                Toast(L.T("battle.toast.dead"));
                return;
            }
            var part = enemy.Part(partIndex);
            if (part != null && part.IsDestroyed)
            {
                Toast(L.T("battle.toast.partGone"));
                return;
            }
            enemyTarget = TargetRef.Enemy(enemyIndex, partIndex);
            RefreshView();
        }

        private void OnPartyClicked(int index)
        {
            if (session == null || resolving)
                return;
            if (!session.Arthurs[index].IsAlive)
            {
                Toast(L.T("battle.toast.allyDown"));
                return;
            }
            allyTarget = index;
            RefreshView();
        }

        private void FixTargets()
        {
            var enemy = enemyTarget.Side == BattleSide.Enemy && enemyTarget.Index >= 0 ? session.Enemies[enemyTarget.Index] : null;
            var part = enemy?.Part(enemyTarget.Part);
            if (enemy == null || !enemy.IsAlive || (part != null && part.IsDestroyed))
                enemyTarget = TargetRef.Enemy(session.Enemies.First(e => e.IsAlive).Index);
            if (!session.Arthurs[allyTarget].IsAlive)
                allyTarget = session.Arthurs.First(a => a.IsAlive).Index;
        }

        // ───────────────────────── 신호 ─────────────────────────

        private void SendMySignal(SignalKind kind)
        {
            if (session == null || resolving)
                return;
            Element? element = null;
            int part = -1;
            if (kind == SignalKind.Chain)
            {
                var last = picked.Count > 0 ? session.Arthurs[Me].FindInHand(picked[picked.Count - 1]) : null;
                if (last == null)
                {
                    Toast(L.T("battle.toast.chainFirst"));
                    return;
                }
                element = last.Card.Element;
            }
            if (kind == SignalKind.FocusPart)
            {
                part = enemyTarget.Part >= 0 ? enemyTarget.Part : FirstAlivePart();
                if (part < 0)
                {
                    Toast(L.T("battle.toast.noPart"));
                    return;
                }
            }
            Signal(Me, kind, element, part);
        }

        private void SendAiSignal(int index)
        {
            var arthur = session.Arthurs[index];
            if (arthur.Hp < arthur.MaxHp * 0.45f)
            {
                Signal(index, SignalKind.NeedHeal);
                return;
            }
            var cards = BattleAI.ChoosePlays(session, index).Select(p => arthur.FindInHand(p.InstanceId).Card).ToList();
            if (cards.Count == 0)
                return;

            float roll = UnityEngine.Random.value;
            if (roll < 0.4f)
                Signal(index, SignalKind.Chain, cards[0].Element);
            else if (cards.Any(c => c.Category == SkillCategory.Support))
                Signal(index, SignalKind.Buff);
            else if (roll < 0.7f && FirstAlivePart() >= 0)
                Signal(index, SignalKind.FocusPart, partIndex: FirstAlivePart());
            else
                Signal(index, SignalKind.Attack);
        }

        private void Signal(int index, SignalKind kind, Element? element = null, int partIndex = -1)
        {
            if (coop != null && index == Me)
            {
                coop.Send(new NetMessage(Coop.Signal, session.Turn.ToString(), ((int)kind).ToString(),
                    element.HasValue ? ((int)element.Value).ToString() : "-1", partIndex.ToString()));
                return;
            }
            ApplySignal(index, kind, element, partIndex);
        }

        /// <summary>신호를 세션에 넣고 말풍선을 띄운다. 협력에서는 호스트가 뿌린 신호(내 것 포함)가 여기로 온다.</summary>
        private void ApplySignal(int index, SignalKind kind, Element? element, int partIndex)
        {
            var result = session.SendSignal(index, kind, element, partIndex);
            if (!result.Success)
            {
                if (index == Me)
                    Toast(result.Error);
                return;
            }
            var signal = session.Signals[session.Signals.Count - 1];
            string text = SignalText(signal);
            Log($"<color=#7A6A50>{session.Arthurs[index].Name} ▸ {text}</color>");

            var bubble = bubbles[index];
            bubbleLabels[index].text = text;
            var icon = Art.Get(SignalIcon(kind));
            bubbleIcons[index].sprite = icon;
            bubbleIcons[index].enabled = icon != null;
            bubbleLabels[index].rectTransform.offsetMin = new Vector2(icon != null ? 42 : 12, 0);
            bubble.gameObject.SetActive(true);
            Sound.Play("sfx_memo", "sfx_button", 0.6f);
            StartCoroutine(Pop(bubble));
            RefreshView();
        }

        private string SignalText(BattleSignal signal)
        {
            switch (signal.Kind)
            {
                case SignalKind.Attack: return L.T("signal.attack");
                case SignalKind.NeedDefense: return L.T("signal.defense");
                case SignalKind.NeedHeal: return L.T("signal.heal");
                case SignalKind.Buff: return L.T("signal.buff");
                case SignalKind.FocusPart:
                    var part = session.Enemies.Select(e => e.Part(signal.PartIndex)).FirstOrDefault(p => p != null);
                    return L.F("signal.partAt", part != null ? part.Name : L.T("signal.partWord"));
                default:
                    return L.F("signal.chainAt", CardText.ElementName(signal.Element ?? Element.Fire));
            }
        }

        private int FirstAlivePart()
        {
            foreach (var enemy in session.Enemies.Where(e => e.IsAlive))
            {
                var part = enemy.Parts.FirstOrDefault(p => !p.IsDestroyed);
                if (part != null)
                    return part.Index;
            }
            return -1;
        }

        // ───────────────────────── 화면 갱신 ─────────────────────────

        private void SyncShown()
        {
            shownArthurHp = session.Arthurs.Select(a => a.Hp).ToArray();
            shownEnemyHp = session.Enemies.Select(e => e.Hp).ToArray();
            shownPartHp = session.Enemies.Select(e => e.Parts.Select(p => p.Hp).ToArray()).ToArray();
        }

        private void RefreshView()
        {
            bool planning = session.Phase == BattlePhase.Planning && !resolving;
            for (int i = 0; i < party.Count; i++)
                party[i].Refresh(session.Arthurs[i], shownArthurHp[i], Ready(i), planning, i == allyTarget);

            foreach (var pair in pieces)
            {
                var enemy = session.Enemies[pair.Key.enemy];
                bool isTarget = planning && enemyTarget.Index == pair.Key.enemy && enemyTarget.Part == pair.Key.part;
                if (pair.Key.part < 0)
                {
                    int hp = shownEnemyHp[pair.Key.enemy];
                    string status = PartyWidget.StatusText(enemy) + (enemy.StunTurns > 0 ? " " + L.T("battle.stun") : "");
                    pair.Value.Refresh(hp, enemy.MaxHp, status.Trim(), hp <= 0, isTarget);
                }
                else
                {
                    var part = enemy.Parts[pair.Key.part];
                    int hp = shownPartHp[pair.Key.enemy][pair.Key.part];
                    pair.Value.Refresh(hp, part.MaxHp, "", hp <= 0 || shownEnemyHp[pair.Key.enemy] <= 0, isTarget);
                }
            }

            turnLabel.text = $"TURN {session.Turn}";
            if (waveLabel != null)
                waveLabel.text = session.WaveCount > 1 ? L.F("battle.wave", session.Wave, session.WaveCount) : "";
            int remaining = session.Cost - PickedCost;
            costLabel.text = $"COST  {remaining} / {session.Cost}";
            RebuildCoins(remaining, session.Cost);
            var me = session.Arthurs[Me];
            deckLabel.text = L.F("battle.deckCount", me.DrawPileCount, me.DiscardCount);
            myHpLabel.text = shownArthurHp[Me].ToString("N0");
            Ui.SetBar(myHpFill, shownArthurHp[Me] / (float)me.MaxHp);
            RefreshCharacterHud();
            RefreshElementWheel();
            int signalsLeft = BattleRules.SignalsPerTurn - session.Signals.Count(s => s.ArthurIndex == Me);
            signalHeader.text = L.F("battle.signals", signalsLeft);

            bool locked = MyTurnLocked;
            confirmButton.interactable = !locked;
            passButton.interactable = !locked;
            foreach (var button in signalButtons)
                button.interactable = planning && me.IsAlive && signalsLeft > 0;
            confirmLabel.text = !me.IsAlive ? L.T("battle.down")
                : session.HasSubmitted(Me) && planning ? L.T("battle.wait")
                : L.T("battle.confirm");
        }

        /// <summary>남은 코스트만큼 밝은 주화, 고른 카드에 쓴 만큼은 흐린 주화.</summary>
        private void RebuildCoins(int remaining, int cost)
        {
            Ui.Clear(coinRow);
            float size = cost > 8 ? 30 : 36;
            for (int i = 0; i < cost; i++)
            {
                Ui.Coin(coinRow, size, i < remaining);
            }
        }

        /// <summary>적이 이번 턴에 할 행동을 부위 위에 꼬리표로 꽂는다. 전체 공격과 강화는 봉랍 테두리에 부위 발밑이 빛난다.</summary>
        private void RebuildIntents()
        {
            telegraphed.Clear();
            foreach (var piece in pieces.Values)
                piece.ClearTokens();

            foreach (var enemy in session.Enemies.Where(e => e.IsAlive))
            {
                if (enemy.StunTurns > 0)
                {
                    pieces[(enemy.Index, -1)].AddToken(L.T("battle.stun"), false);
                    continue;
                }
                foreach (var intent in enemy.Intents)
                {
                    var action = intent.Action;
                    var key = (enemy.Index, pieces.ContainsKey((enemy.Index, action.SourcePart)) ? action.SourcePart : -1);
                    bool strong = action.TargetsAll || action.Kind == EnemyActionKind.PowerUp;
                    pieces[key].AddToken(IntentText(action, intent.TargetArthurIndex), strong);
                    if (strong)
                        telegraphed.Add(key);
                }
            }
        }

        private string IntentText(EnemyAction action, int targetIndex)
        {
            if (action.Kind == EnemyActionKind.PowerUp)
                return L.F("battle.intent.powerUp", action.Name, action.Power);
            string stat = action.Stat == StatType.Magic ? L.T("stat.magic") : L.T("stat.physical");
            string target = action.TargetsAll ? L.T("battle.intent.all")
                : targetIndex == Me ? L.T("battle.intent.me")
                : targetIndex >= 0 ? CardText.JobName(session.Arthurs[targetIndex].Job)
                : "?";
            return L.F("battle.intent.attack", stat, action.Power, target);
        }

        private void PulseTelegraphs()
        {
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.5f);
            foreach (var pair in pieces)
            {
                bool on = telegraphed.Contains(pair.Key);
                var glow = pair.Value.Glow;
                if (!on)
                    glow.color = Color.clear;
                else if (pair.Value.GlowIsArt)
                    glow.color = new Color(1f, 0.5f, 0.4f, 0.45f + 0.55f * wave);
                else
                    glow.color = Ui.Danger.WithAlpha(0.22f + 0.18f * wave);
            }
        }

        /// <summary>손패를 부채꼴로 다시 깐다. 고른 카드는 위로 올라가고 고른 순서 번호(봉랍)가 붙는다.</summary>
        private void RebuildHand()
        {
            Ui.Clear(handArea);
            if (handHintGroup != null)
                handHintGroup.alpha = 0;
            var me = session.Arthurs[Me];
            var hand = me.Hand;
            bool locked = MyTurnLocked;
            int budget = session.Cost - PickedCost;
            float mid = (hand.Count - 1) / 2f;

            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand[i];
                int id = card.InstanceId;
                int order = picked.IndexOf(id);
                bool selected = order >= 0;
                bool usable = !locked && card.Card.Cost <= budget;
                var rect = CardWidget.Build(handArea, card, me.Job, selected, usable, () => ToggleCard(id));
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);

                float offset = i - mid;
                var position = new Vector2(offset * 172, -Mathf.Abs(offset) * 12 + (selected ? 60 : 0));
                var lift = rect.gameObject.AddComponent<HoverLift>();
                lift.Place(position, selected ? 0 : -offset * 4, i, selected);
                string description = $"<color=#E6C98A>{card.Card.NameKo}</color>   " + string.Join("  ·  ", CardText.DescribeSkill(card.Card.SkillFor(me.Job), card.Level, card.Card.MaxLevel));
                lift.RightClicked = () => ShowCardDetail(card);
                lift.Hovered = on =>
                {
                    if (handHint == null)
                        return;
                    if (on)
                        handHint.text = description;
                    handHintGroup.alpha = on ? 1 : 0;
                };

                if (selected)
                {
                    var badge = Ui.Circle(rect, "Order", Ui.Wax);
                    badge.rectTransform.At(1, 1, -2, -2, 38, 38);
                    badge.raycastTarget = false;
                    var rim = Ui.Circle(badge.transform, "Rim", Ui.WaxDark);
                    rim.rectTransform.Fill(inset: -3);
                    rim.transform.SetAsFirstSibling();
                    rim.raycastTarget = false;
                    Ui.Number(badge.transform, (order + 1).ToString(), 20, Ui.Memo, TextAnchor.MiddleCenter);
                }
                var key = Ui.Label(rect, (i + 1).ToString(), Ui.Caption, Ui.Dim.WithAlpha(0.7f), TextAnchor.LowerCenter);
                key.rectTransform.Fill();
                key.rectTransform.offsetMin = new Vector2(0, -22);
            }

            // 고른 카드는 이웃 카드에 가려지지 않게 맨 위로
            foreach (var lift in handArea.GetComponentsInChildren<HoverLift>())
            {
                if (lift.KeepOnTop)
                    lift.transform.SetAsLastSibling();
            }

            if (hand.Count == 0)
                Ui.Label(handArea, L.T("battle.noHand"), 22, Ui.Dim, TextAnchor.MiddleCenter);
            if (padCursor >= hand.Count)
                padCursor = hand.Count - 1;
            if (padCursor >= 0)
                ShowPadMark(hand.Count);
        }

        private void Log(string line)
        {
            log.Add(line);
            if (log.Count > 30)
                log.RemoveAt(0);
            if (logLabel != null)
                logLabel.text = string.Join("\n", log);
            if (journalLast != null)
                journalLast.text = System.Text.RegularExpressions.Regex.Replace(line, "<.*?>", "");
        }

        private void Toast(string message)
        {
            if (toastLabel == null)
                return;
            if (toastRoutine != null)
                StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine(message));
        }

        private IEnumerator ToastRoutine(string message)
        {
            toastLabel.text = message;
            toastGroup.alpha = 1;
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Tween(0.3f, t => toastGroup.alpha = 1 - t);
        }

        // ───────────────────────── 턴 처리 연출 ─────────────────────────

        /// <summary>
        /// 1) 모두의 카드를 길드 봉투(뒷면)로 깔고 한 장씩 뒤집는다 (아군이 뭘 냈는지 여기서 처음 안다).
        /// 2) 체인이 터지면 같은 속성 카드에 "연계" 도장. 3) 카드 순서대로 효과. 4) 적 행동. 5) 독·재생.
        /// </summary>
        private IEnumerator PlayResolution(IReadOnlyList<BattleEvent> events)
        {
            Time.timeScale = GameSettings.BattleSpeed;
            StartCoroutine(FadeGroup(handGroup, 0, 0.2f));
            StartCoroutine(FadeGroup(controlsGroup, 0.45f, 0.2f));
            telegraphed.Clear();
            RefreshView();

            var played = events.Where(e => e.Type == BattleEventType.CardPlayed).ToList();
            var slots = new List<RectTransform>();
            RectTransform row = null;
            if (played.Count > 0)
            {
                row = Ui.Rect(fxLayer, "Reveal");
                row.At(0.5f, 0, -80, 200, 10, 10);
                float spacing = Mathf.Min(RevealWidth + 14, 1500f / played.Count);
                float mid = (played.Count - 1) / 2f;
                var faces = new List<(GameObject back, GameObject face)>();
                for (int i = 0; i < played.Count; i++)
                {
                    var e = played[i];
                    var slot = Ui.Rect(row, "Slot");
                    slot.At(0.5f, 0.5f, (i - mid) * spacing, 0, RevealWidth, RevealHeight);
                    var back = CardWidget.BuildBack(slot, RevealWidth, RevealHeight);
                    back.At(0.5f, 0.5f, 0, 0, RevealWidth, RevealHeight);
                    var face = CardWidget.BuildReveal(slot, CardCatalog.Get(e.CardId), session.Arthurs[e.ActorIndex].Name, e.IsAwakened, RevealWidth / CardWidget.Width);
                    face.anchorMin = face.anchorMax = new Vector2(0.5f, 0.5f);
                    face.anchoredPosition = Vector2.zero;
                    face.gameObject.SetActive(false);
                    slot.gameObject.AddComponent<CanvasGroup>().alpha = 0;
                    slots.Add(slot);
                    faces.Add((back.gameObject, face.gameObject));
                }

                // 봉투가 차례로 내려앉는다
                foreach (var slot in slots)
                {
                    StartCoroutine(DropIn(slot));
                    yield return new WaitForSeconds(0.06f);
                }
                yield return new WaitForSeconds(0.35f);

                // 한 장씩 뒤집기
                for (int i = 0; i < slots.Count; i++)
                {
                    Sound.Play("sfx_card_flip", "sfx_card_play", 0.7f);
                    yield return Flip(slots[i], faces[i].back, faces[i].face);
                    // 높은 성 카드는 뒤집을 때 빛이 터진다
                    int rarity = CardCatalog.Get(played[i].CardId).Rarity;
                    if (rarity >= 4)
                    {
                        Burst(slots[i], "Effects/fx_critical", Ui.GoldHi, rarity >= 5 ? 340 : 260);
                        Particles(slots[i], Ui.GoldHi, rarity >= 5 ? 18 : 10, 260);
                        Sound.Play("sfx_critical", volume: 0.5f);
                    }
                }
                yield return new WaitForSeconds(0.25f);

                // 체인: 같은 속성 카드마다 "연계" 도장이 쾅
                foreach (var chain in events.Where(e => e.Type == BattleEventType.Chain))
                {
                    Sound.Play("sfx_chain");
                    var linked = Enumerable.Range(0, played.Count).Where(i => played[i].Element == chain.Element).ToList();
                    for (int k = 0; k + 1 < linked.Count; k++)
                        StartCoroutine(ChainLinks(row, slots[linked[k]], slots[linked[k + 1]], Ui.ElementColor(chain.Element)));
                    foreach (int i in linked)
                    {
                        StartCoroutine(SlamStamp(slots[i], L.T("stamp.chain"), Ui.Wax, 104, 28, UnityEngine.Random.Range(-14f, 14f)));
                        yield return new WaitForSeconds(0.12f);
                    }
                    bestChainThisBattle = Mathf.Max(bestChainThisBattle, chain.Chain);
                    Log(L.F("battle.chainLog", CardText.ElementName(chain.Element), chain.Chain, BattleRules.ChainMultiplier(chain.Chain)));
                    yield return Banner(L.F("battle.chainBanner", CardText.ElementName(chain.Element), chain.Chain), Ui.ElementColor(chain.Element), 0.75f,
                        L.F("battle.chainSub", BattleRules.ChainMultiplier(chain.Chain)), fx: "Effects/fx_chain");
                }
            }

            int current = -1;
            foreach (var e in events)
            {
                if (row != null && IsAfterPlayerPhase(e.Type))
                {
                    currentSlot = null;
                    yield return FadeOutAndDestroy(row);
                    row = null;
                }

                if (e.Type == BattleEventType.CardPlayed)
                {
                    if (current >= 0)
                        slots[current].GetComponent<CanvasGroup>().alpha = 0.4f;
                    current++;
                    var slot = slots[current];
                    currentSlot = slot;
                    slot.SetAsLastSibling();
                    var home = slot.anchoredPosition;
                    StartCoroutine(Tween(0.15f, t =>
                    {
                        slot.localScale = Vector3.one * (1 + 0.18f * t);
                        slot.anchoredPosition = home + new Vector2(0, 34 * t);
                    }));
                    Log($"<b>{e.Message}</b>");
                    yield return new WaitForSeconds(0.22f);
                    continue;
                }
                yield return ShowEvent(e);
                RefreshView();
            }
            if (row != null)
                yield return FadeOutAndDestroy(row);

            SyncShown();
            RefreshView();
            yield return new WaitForSeconds(0.3f);
            Time.timeScale = 1f;

            if (session.Phase == BattlePhase.Ended)
            {
                // 승패 한 박자: 띠가 지나간 뒤 정산서
                bool won = session.Outcome == BattleOutcome.Victory;
                Sound.Play(won ? "sfx_victory" : "sfx_defeat");
                if (won)
                    Particles(battleLayer, Ui.GoldHi, 30, 500, rise: true);
                yield return Banner(won ? L.T("battle.win") : L.T("battle.lose"), won ? Ui.GoldHi : Ui.Wax, 1.1f,
                    won ? L.F("battle.winSub", CurrentQuest.Name) : L.T("battle.loseSub"));
                ShowResult();
            }
            else
                BeginTurn();
        }

        private static bool IsAfterPlayerPhase(BattleEventType type)
        {
            return type == BattleEventType.EnemyAction || type == BattleEventType.EnemyActionCanceled
                || type == BattleEventType.PoisonTick || type == BattleEventType.HealTick || type == BattleEventType.BattleEnded
                || type == BattleEventType.WaveCleared;
        }

        private IEnumerator ShowEvent(BattleEvent e)
        {
            switch (e.Type)
            {
                case BattleEventType.Damage:
                    if (e.TargetSide == BattleSide.Enemy)
                    {
                        shownEnemyHp[e.TargetIndex] = Mathf.Max(0, shownEnemyHp[e.TargetIndex] - e.Value);
                        damageDealt += e.Value;
                        var piece = PieceFor(e.TargetIndex, e.PartIndex);
                        if (e.PartIndex >= 0)
                            shownPartHp[e.TargetIndex][e.PartIndex] = Mathf.Max(0, shownPartHp[e.TargetIndex][e.PartIndex] - e.Value);
                        // 투사체 → 터짐, 파편, 붉게 물들며 밀려남. 치명타는 잠깐 멈춘다.
                        var elementColor = Ui.ElementColor(e.Element);
                        if (currentSlot != null)
                            yield return Projectile(currentSlot, piece.Shape, elementColor, e.IsCritical);
                        StartCoroutine(Punch(piece.Shape, 0.07f, 0.18f));
                        StartCoroutine(HitReaction(piece, 18));
                        Burst(piece.Shape, "Effects/fx_hit", Color.Lerp(Color.white, elementColor, 0.5f), e.IsCritical ? 300 : 230);
                        Particles(piece.Shape, Color.Lerp(elementColor, Color.white, 0.3f), e.IsCritical ? 22 : 12, e.IsCritical ? 420 : 300);
                        bool magic = e.CardId > 0 && CardCatalog.Get(e.CardId).Category == SkillCategory.Magic;
                        Sound.Play(magic ? "sfx_magic" : "sfx_hit");
                        if (e.IsCritical)
                        {
                            Burst(piece.Shape, "Effects/fx_critical", Color.white, 360);
                            Sound.Play("sfx_critical");
                            StartCoroutine(Shake(10, 0.25f));
                            yield return HitStop(0.09f);
                            Float(piece.Shape, L.F("battle.crit", e.Value), Ui.GoldHi, 46);
                        }
                        else
                        {
                            Float(piece.Shape, e.Value.ToString("N0"), Color.white, 38, outline: Color.Lerp(elementColor, Color.black, 0.45f));
                        }
                        Log(e.Message);
                        yield return new WaitForSeconds(e.IsCritical ? 0.32f : 0.2f);
                    }
                    else
                    {
                        shownArthurHp[e.TargetIndex] = Mathf.Max(0, shownArthurHp[e.TargetIndex] - e.Value);
                        StartCoroutine(Punch(party[e.TargetIndex].Root, 0.05f, 0.2f));
                        StartCoroutine(Nudge(party[e.TargetIndex].Root, new Vector2(-14, 0), 0.22f));
                        Burst(party[e.TargetIndex].Root, "Effects/fx_hit", Ui.Danger, 150);
                        Sound.Play("sfx_hit", volume: 0.7f);
                        Float(partyFloatAt[e.TargetIndex], $"-{e.Value:N0}", Ui.Danger, 34);
                        Log($"<color=#9B2F25>{e.Message}</color>");
                        yield return new WaitForSeconds(0.16f);
                    }
                    break;

                case BattleEventType.Heal:
                case BattleEventType.HealTick:
                    shownArthurHp[e.TargetIndex] = Mathf.Min(session.Arthurs[e.TargetIndex].MaxHp, shownArthurHp[e.TargetIndex] + e.Value);
                    Burst(party[e.TargetIndex].Root, "Effects/fx_heal", Color.white, 150);
                    Particles(party[e.TargetIndex].Root, Ui.Good, 8, 140, rise: true);
                    Sound.Play("sfx_heal", volume: 0.7f);
                    Float(partyFloatAt[e.TargetIndex], $"+{e.Value:N0}", Ui.Good, 32);
                    Log($"<color=#3E7A50>{e.Message}</color>");
                    yield return new WaitForSeconds(0.14f);
                    break;

                case BattleEventType.PoisonTick:
                    if (e.TargetSide == BattleSide.Enemy)
                    {
                        shownEnemyHp[e.TargetIndex] = Mathf.Max(0, shownEnemyHp[e.TargetIndex] - e.Value);
                        damageDealt += e.Value;
                        Float(PieceFor(e.TargetIndex, -1).Shape, L.F("battle.poison", e.Value), Hex("#B48CE0"), 30);
                    }
                    else
                    {
                        shownArthurHp[e.TargetIndex] = Mathf.Max(0, shownArthurHp[e.TargetIndex] - e.Value);
                        Float(partyFloatAt[e.TargetIndex], L.F("battle.poison", e.Value), Hex("#B48CE0"), 28);
                    }
                    Log(e.Message);
                    yield return new WaitForSeconds(0.2f);
                    break;

                case BattleEventType.StatusApplied:
                {
                    var at = e.TargetSide == BattleSide.Enemy ? PieceFor(e.TargetIndex, -1).Shape : partyFloatAt[e.TargetIndex];
                    string name = PartyWidget.StatusName(e.EffectKind);
                    string text = e.EffectKind == EffectKind.HealBoost ? name : $"{name} {e.Value}";
                    Float(at, text, e.TargetSide == BattleSide.Ally ? Ui.GoldHi : Hex("#B48CE0"), 24, 40);
                    if (e.TargetSide == BattleSide.Ally)
                        Sound.Play("sfx_buff", volume: 0.5f);
                    var target = e.TargetSide == BattleSide.Enemy ? (BattleUnit)session.Enemies[e.TargetIndex] : session.Arthurs[e.TargetIndex];
                    Log($"{target.Name}: {text}");
                    yield return new WaitForSeconds(0.1f);
                    break;
                }

                case BattleEventType.DrawQueued:
                    Float(partyFloatAt[e.TargetIndex], L.F("battle.draw", e.Value), Ui.Text, 22, 40);
                    Log(e.Message);
                    yield return new WaitForSeconds(0.1f);
                    break;

                case BattleEventType.Stunned:
                    Float(PieceFor(e.TargetIndex, -1).Shape, L.T("battle.stunned"), Ui.GoldHi, 34, 50);
                    Log($"<b>{e.Message}</b>");
                    yield return new WaitForSeconds(0.3f);
                    break;

                case BattleEventType.PartDestroyed:
                {
                    // "격파" 도장 + BREAK + 번쩍 + 흔들림
                    shownPartHp[e.TargetIndex][e.PartIndex] = 0;
                    var piece = PieceFor(e.TargetIndex, e.PartIndex);
                    RefreshView();
                    Burst(piece.Shape, "Effects/fx_critical", Color.white, 420);
                    Particles(piece.Shape, Ui.Hex("#BFE3FF"), 26, 460);
                    StartCoroutine(HitReaction(piece, 30));
                    StartCoroutine(Shake(16, 0.4f));
                    yield return HitStop(0.12f);
                    Sound.Play("sfx_part_break");
                    StartCoroutine(SlamStamp(StampAnchor(piece.Shape), L.T("stamp.break"), Ui.Wax, 150, 40, -12));
                    Float(piece.Shape, "BREAK!", Ui.GoldHi, 60, 110);
                    Log($"<color=#8A5A1A><b>{e.Message}</b></color>");
                    yield return new WaitForSeconds(0.8f);
                    break;
                }

                case BattleEventType.EnemyDefeated:
                {
                    shownEnemyHp[e.TargetIndex] = 0;
                    foreach (var pair in pieces.Where(p => p.Key.enemy == e.TargetIndex))
                    {
                        pair.Value.ClearTokens();
                        telegraphed.Remove(pair.Key);
                    }
                    RefreshView();
                    var piece = PieceFor(e.TargetIndex, -1);
                    StartCoroutine(SlamStamp(StampAnchor(piece.Shape), L.T("stamp.kill"), Ui.Wax, 140, 38, 10));
                    Log($"<b>{e.Message}</b>");
                    yield return new WaitForSeconds(0.5f);
                    break;
                }

                case BattleEventType.ArthurDown:
                    shownArthurHp[e.TargetIndex] = 0;
                    Float(partyFloatAt[e.TargetIndex], L.T("battle.down"), Ui.Danger, 30, 30);
                    Log($"<color=#9B2F25><b>{e.Message}</b></color>");
                    yield return new WaitForSeconds(0.35f);
                    break;

                case BattleEventType.EnemyAction:
                {
                    // 적이 파티 쪽으로 덤벼든다. 전체 공격은 화면이 붉게 물든다.
                    var piece = PieceFor(e.ActorIndex, e.PartIndex);
                    StartCoroutine(Punch(piece.Shape, 0.12f, 0.3f));
                    StartCoroutine(Nudge(piece.Shape, new Vector2(-60, -10), 0.32f));
                    bool big = session.Enemies[e.ActorIndex].Intents.Any(i => i.Action.TargetsAll && e.Message.Contains(i.Action.Name));
                    Log($"<color=#9B2F25>{e.Message}</color>");
                    string name = e.Message.Contains("「") ? e.Message.Substring(e.Message.IndexOf('「')) : e.Message;
                    if (big)
                    {
                        // 큰 기술: 보스 그림이 화면을 가로지르는 컷인 + 붉은 물듦
                        StartCoroutine(Vignette(Ui.Wax, 0.6f));
                        yield return CutIn(PieceFor(e.ActorIndex, -1).ArtImage.sprite, name, session.Enemies[e.ActorIndex].Name);
                    }
                    else
                    {
                        yield return Banner(name, Ui.Wax, 0.45f, session.Enemies[e.ActorIndex].Name, small: true);
                    }
                    break;
                }

                case BattleEventType.EnemyActionCanceled:
                    Log($"<color=#8A5A1A>{e.Message}</color>");
                    yield return Banner(L.T("battle.canceled"), Ui.Gold, 0.5f, e.Message, small: true);
                    break;

                case BattleEventType.BattleEnded:
                    Log($"<b>{e.Message}</b>");
                    break;

                case BattleEventType.WaveCleared:
                {
                    // 전열 교체: 적 그림을 지우고 새 무리를 세운다. 아서는 그대로.
                    Log($"<color=#8A5A1A><b>{e.Message}</b></color>");
                    // 쓰러진 적과 도장(연출층)을 치우고 새 무리를 세운다
                    foreach (var piece in pieces.Values)
                        piece.ClearTokens();
                    pieces.Clear();
                    telegraphed.Clear();
                    yield return FadeOutAndDestroy(enemyArea);
                    foreach (Transform child in fxLayer)
                        if (child.name == "StampAt")
                            Destroy(child.gameObject);
                    yield return Banner($"WAVE {e.Value}", Ui.Gold, 0.5f, e.Message, small: true);
                    BuildEnemies();
                    enemyTarget = TargetRef.None;
                    FixTargets();
                    SyncShown();
                    foreach (var piece in pieces.Values)
                        StartCoroutine(Pop(piece.Root));
                    RefreshView();
                    yield return new WaitForSeconds(0.3f);
                    break;
                }
            }
        }

        private PieceWidget PieceFor(int enemyIndex, int partIndex)
        {
            return pieces.TryGetValue((enemyIndex, partIndex), out var piece) ? piece : pieces[(enemyIndex, -1)];
        }

        /// <summary>도장을 찍을 자리: 대상 위치에 둔 연출층의 빈 칸 (대상이 흐려져도 도장은 선명하게).</summary>
        private RectTransform StampAnchor(RectTransform target)
        {
            var anchor = Ui.Rect(fxLayer, "StampAt");
            anchor.sizeDelta = new Vector2(10, 10);
            anchor.position = target.position;
            return anchor;
        }

        // ───────────────────────── 결과: 보수 정산서 ─────────────────────────

        private void ShowResult()
        {
            bool victory = session.Outcome == BattleOutcome.Victory;
            resolving = false;
            var q = CurrentQuest;
            lastReward = victory ? profile.ApplyReward(q) : new List<(string, string)>();
            var records = profile.RecordBattle(q.Id, victory, session.Turn, bestChainThisBattle, damageDealt);
            foreach (var (rname, rvalue) in records)
                lastReward.Add((L.F("result.record", rname), rvalue));
            ProfileStore.Save(profile);
            var dim = Ui.Box(overlayLayer, "Dim", Ui.Ink.WithAlpha(0.7f), 1);
            dim.rectTransform.Fill();

            var sheet = Ui.Rect(overlayLayer, "Settlement");
            BuildResultCharacters(victory);
            sheet.SetAsLastSibling();
            sheet.At(0.5f, 0.5f, 0, 40, 640, 560).Rotate(-1f);
            var paper = Ui.GuildPaper(sheet, "Paper", "ui_quest_paper", Ui.Paper);
            paper.rectTransform.Fill();
            paper.raycastTarget = false;
            paper.AddShadow(0.6f, 8);
            Ui.Pin(sheet, 0, -4, 26);

            var verdict = Ui.Banner(overlayLayer, victory ? "QUEST COMPLETE" : "QUEST FAILED", Ui.H2, victory ? Ui.GoldHi : Ui.Danger, TextAnchor.MiddleCenter);
            verdict.rectTransform.At(0.5f, 0.5f, 0, 364, 800, 40);
            verdict.AddShadow(0.7f, 2);

            var title = Ui.Heading(paper.transform, L.T("result.title"), Ui.H1 - 4, Ui.PaperInk, TextAnchor.UpperCenter);
            title.rectTransform.offsetMax = new Vector2(0, -40);
            var rule = Ui.Box(paper.transform, "Rule", Ui.Hex("#C9B48A"), 1);
            rule.rectTransform.Fill(0, 1, 1, 1);
            rule.rectTransform.offsetMin = new Vector2(48, -98);
            rule.rectTransform.offsetMax = new Vector2(-48, -96);

            int alive = session.Arthurs.Count(a => a.IsAlive);
            var lines = new List<(string, string)>
            {
                (L.T("result.quest"), q.Name),
                (L.T("result.result"), victory ? L.T("result.won") : L.T("result.lost")),
                (L.T("result.turns"), L.F("result.turnsValue", session.Turn, alive, session.Arthurs.Count, damageDealt)),
            };
            for (int i = 0; i < lines.Count; i++)
            {
                var key = Ui.Label(paper.transform, lines[i].Item1, Ui.Small, Ui.PaperFaint, TextAnchor.MiddleLeft);
                key.rectTransform.At(0, 1, 130, -128 - i * 36, 160, 30);
                var value = Ui.Label(paper.transform, lines[i].Item2, Ui.Body, Ui.PaperInk, TextAnchor.MiddleLeft, bold: true);
                value.rectTransform.At(0, 1, 380, -128 - i * 36, 400, 30);
            }
            Ui.Rule(paper.transform, 48, 248, 544, Ui.Hex("#C9B48A"));
            var rewardTitle = Ui.Label(paper.transform, victory ? L.T("result.reward") : L.T("result.noReward"), Ui.Small, Ui.PaperFaint, TextAnchor.MiddleLeft, bold: true);
            rewardTitle.rectTransform.TopLeft(50, 258, 300, 24);
            if (!victory)
            {
                var hint = Ui.Label(paper.transform, DefeatHint(), Ui.Small, Ui.Wax, TextAnchor.UpperLeft);
                hint.rectTransform.TopLeft(70, 290, 500, 120);
                hint.lineSpacing = 1.3f;
            }
            // 보상 항목은 오른쪽 타일(BuildResultCharacters)이 보여 준다. 정산서에는 합계 한 줄만.
            if (victory && lastReward.Count > 0)
            {
                var summary = Ui.Label(paper.transform, string.Join("  ·  ", lastReward.Select(r => $"{r.name} {r.amount}")), Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft);
                summary.rectTransform.TopLeft(70, 290, 500, 60);
                summary.lineSpacing = 1.3f;
            }

            var stampAt = Ui.Rect(paper.transform, "StampAt");
            stampAt.At(1, 0, -110, 90, 10, 10);
            StartCoroutine(SlamStamp(stampAt, victory ? L.T("stamp.done") : L.T("stamp.retry"), victory ? Ui.Wax : Bronze, 170, victory ? 46 : 34, -14, 0.45f));

            // 이겼으면 다음 의뢰로, 졌으면 다시 하기가 주요 버튼
            if (coop != null)
            {
                // 협력: 파티는 그대로 광장으로 돌아간다 (호스트가 다음 의뢰를 고른다)
                var plaza = Ui.PrimaryButton(overlayLayer, L.T("result.plaza"), Ui.Body, ShowPlaza, out _);
                ((RectTransform)plaza.transform).At(0.5f, 0.5f, -110, -300, 200, 52);
                var leave = Ui.FrameButton(overlayLayer, L.T("result.home"), Ui.Body, () => { LeaveCoop(); ShowHome(); }, out _);
                ((RectTransform)leave.transform).At(0.5f, 0.5f, 110, -300, 200, 52);
                StartCoroutine(Pop(sheet));
                return;
            }
            var next = victory ? QuestCatalog.NextNormal(profile.ClearedQuests) : null;
            bool hasNext = next != null && next != q && QuestCatalog.IsUnlocked(next, profile.ClearedQuests);
            var primary = Ui.PrimaryButton(overlayLayer, hasNext ? L.F("result.next", next.Name.Split('·').Last().Trim()) : L.T("result.again"), Ui.Body,
                hasNext ? (Action)(() => { quest = next; setupRegion = null; ShowSetup(); }) : StartBattle, out _);
            ((RectTransform)primary.transform).At(0.5f, 0.5f, -236, -300, hasNext ? 320 : 200, 52);
            var back = Ui.FrameButton(overlayLayer, L.T("result.setup"), Ui.Body, ShowSetup, out _);
            ((RectTransform)back.transform).At(0.5f, 0.5f, hasNext ? 60 : 0, -300, 200, 52);
            var home = Ui.FrameButton(overlayLayer, L.T("result.home"), Ui.Body, ShowHome, out _);
            ((RectTransform)home.transform).At(0.5f, 0.5f, hasNext ? 296 : 236, -300, 200, 52);

            StartCoroutine(Pop(sheet));
        }

        /// <summary>왜 졌는지 한두 줄: 적 속성과 내 덱 속성, 턴 수, 체인 횟수로 짚어 준다.</summary>
        private string DefeatHint()
        {
            var q = CurrentQuest;
            var enemyElements = q.Waves().SelectMany(w => w).Select(e => e.Element).Distinct().ToList();
            var myDeck = profile.BattleDeck(myJob).Select(d => CardCatalog.Get(d.CardId)).ToList();
            var strong = enemyElements.Select(StrongAgainst).Distinct().ToList();
            int strongCards = myDeck.Count(c => strong.Contains(c.Element));
            var lines = new List<string>();
            if (strongCards <= 2)
                lines.Add(L.F("result.hint.element", string.Join("·", enemyElements.Select(CardText.ElementName)), string.Join("·", strong.Select(CardText.ElementName)), strongCards));
            if (session.Turn <= 3)
                lines.Add(L.T("result.hint.fast"));
            else
                lines.Add(L.T("result.hint.slow"));
            lines.Add(L.T("result.hint.dungeon"));
            return string.Join("\n", lines);
        }

        // ───────────────────────── 연출 도구 ─────────────────────────

        private static Color Hex(string hex, float alpha = 1) => Ui.Hex(hex).WithAlpha(alpha);

        private static float Ease(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

        private static IEnumerator Tween(float duration, Action<float> step)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                step(Ease(t / duration));
                yield return null;
            }
            step(1);
        }

        private static IEnumerator FadeGroup(CanvasGroup group, float to, float duration)
        {
            float from = group.alpha;
            yield return Tween(duration, t => group.alpha = Mathf.Lerp(from, to, t));
        }

        private static IEnumerator Pop(RectTransform rect)
        {
            var angles = rect.localEulerAngles;
            yield return Tween(0.22f, t =>
            {
                if (rect != null)
                    rect.localScale = Vector3.one * (0.6f + 0.4f * t + 0.12f * Mathf.Sin(t * Mathf.PI));
            });
            if (rect != null)
                rect.localEulerAngles = angles;
        }

        private static IEnumerator Punch(Transform target, float amount, float duration)
        {
            yield return Tween(duration, t => target.localScale = Vector3.one * (1 + amount * Mathf.Sin(t * Mathf.PI)));
        }

        private static IEnumerator DropIn(RectTransform slot)
        {
            var group = slot.GetComponent<CanvasGroup>();
            var end = slot.anchoredPosition;
            yield return Tween(0.22f, t =>
            {
                group.alpha = t;
                slot.anchoredPosition = end + new Vector2(0, 60 * (1 - t));
            });
        }

        /// <summary>가로로 접었다가 앞면으로 편다.</summary>
        private static IEnumerator Flip(RectTransform slot, GameObject back, GameObject face)
        {
            yield return Tween(0.1f, t => slot.localScale = new Vector3(1 - t, 1 + 0.08f * t, 1));
            back.SetActive(false);
            face.SetActive(true);
            yield return Tween(0.14f, t => slot.localScale = new Vector3(t, 1.08f - 0.08f * t, 1));
        }

        /// <summary>고무 도장이 위에서 쾅 찍힌다: 크게 → 제자리, 살짝 기울어진 채로 남는다.</summary>
        private IEnumerator SlamStamp(Transform parent, string text, Color color, float size, int fontSize, float angle, float delay = 0)
        {
            if (delay > 0)
                yield return new WaitForSeconds(delay);
            var stamp = Ui.Stamp(parent, text, color, size, fontSize);
            stamp.anchorMin = stamp.anchorMax = new Vector2(0.5f, 0.5f);
            stamp.anchoredPosition = Vector2.zero;
            stamp.Rotate(angle);
            var group = stamp.gameObject.AddComponent<CanvasGroup>();
            Sound.Play("sfx_stamp", "sfx_card_play", 0.8f);
            yield return Tween(0.14f, t =>
            {
                stamp.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, t);
                group.alpha = t;
            });
            yield return Punch(stamp, 0.06f, 0.12f);
        }

        /// <summary>이펙트 그림(fx_*)을 대상 위에서 잠깐 터뜨린다. 그림이 없으면 아무것도 안 한다.</summary>
        private void Burst(RectTransform at, string path, Color tint, float size)
        {
            if (Art.Get(path) == null)
                return;
            var image = Ui.Rect(fxLayer, "Fx").gameObject.AddComponent<Image>();
            Art.TryApply(image, path, tint);
            image.raycastTarget = false;
            var rect = image.rectTransform;
            rect.sizeDelta = new Vector2(size, size);
            rect.position = at.position;
            StartCoroutine(BurstRoutine(image, tint));
        }

        private static IEnumerator BurstRoutine(Image image, Color tint)
        {
            var rect = image.rectTransform;
            float spin = UnityEngine.Random.Range(-30f, 30f);
            yield return Tween(0.38f, t =>
            {
                rect.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.2f, t);
                rect.localEulerAngles = new Vector3(0, 0, spin * t);
                image.color = tint.WithAlpha(1 - t * t);
            });
            Destroy(image.gameObject);
        }

        private IEnumerator FadeOutAndDestroy(RectTransform rect)
        {
            var group = rect.GetComponent<CanvasGroup>();
            if (group == null)
                group = rect.gameObject.AddComponent<CanvasGroup>();
            yield return Tween(0.2f, t => group.alpha = 1 - t);
            Destroy(rect.gameObject);
        }

        /// <summary>속성 색 빛구슬이 카드에서 대상까지 포물선으로 날아간다. 꼬리를 남긴다.</summary>
        private IEnumerator Projectile(RectTransform from, RectTransform to, Color color, bool big)
        {
            var orb = Ui.Circle(fxLayer, "Orb", Color.Lerp(color, Color.white, 0.25f));
            float size = big ? 46 : 34;
            orb.rectTransform.sizeDelta = new Vector2(size, size);
            orb.raycastTarget = false;
            var core = Ui.Circle(orb.transform, "Core", Color.white);
            core.rectTransform.Fill(inset: size * 0.28f);
            core.raycastTarget = false;
            Vector3 start = from.position, end = to.position;
            // 화면 배율이 달라도 같은 모양으로 휘도록, 높이는 두 점 거리에 비례
            float lift = Vector3.Distance(start, end) * 0.25f;
            float trailTimer = 0;
            yield return Tween(big ? 0.26f : 0.2f, t =>
            {
                var p = Vector3.Lerp(start, end, t) + Vector3.up * lift * Mathf.Sin(t * Mathf.PI);
                orb.rectTransform.position = p;
                trailTimer += Time.deltaTime;
                if (trailTimer > 0.012f)
                {
                    trailTimer = 0;
                    StartCoroutine(TrailDot(p, color, size * 0.7f));
                }
            });
            Destroy(orb.gameObject);
        }

        private IEnumerator TrailDot(Vector3 position, Color color, float size)
        {
            var dot = Ui.Circle(fxLayer, "Trail", color.WithAlpha(0.7f));
            dot.raycastTarget = false;
            dot.rectTransform.sizeDelta = new Vector2(size, size);
            dot.rectTransform.position = position;
            yield return Tween(0.22f, t =>
            {
                dot.rectTransform.localScale = Vector3.one * (1 - t);
                dot.color = color.WithAlpha(0.7f * (1 - t));
            });
            Destroy(dot.gameObject);
        }

        /// <summary>작은 파편이 사방으로 튀었다가 떨어진다. rise면 위로 천천히 피어오른다 (회복).</summary>
        private void Particles(RectTransform at, Color color, int count, float speed, bool rise = false)
        {
            for (int i = 0; i < count; i++)
                StartCoroutine(Particle(at.position, color, speed, rise));
        }

        private IEnumerator Particle(Vector3 origin, Color color, float speed, bool rise)
        {
            var bit = Ui.Rect(fxLayer, "Bit").gameObject.AddComponent<Image>();
            bit.sprite = rise ? UiSprites.Circle : UiSprites.Rounded(2);
            bit.color = color;
            bit.raycastTarget = false;
            float size = UnityEngine.Random.Range(6f, 13f);
            var rect = bit.rectTransform;
            rect.sizeDelta = new Vector2(size, rise ? size : size * 0.6f);
            rect.position = origin;
            var start = rect.anchoredPosition;
            Vector2 velocity = rise
                ? new Vector2(UnityEngine.Random.Range(-40f, 40f), UnityEngine.Random.Range(60f, 140f))
                : UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(0.4f, 1f) * speed;
            float gravity = rise ? 0 : -600;
            float life = rise ? 0.8f : UnityEngine.Random.Range(0.35f, 0.6f);
            float spin = UnityEngine.Random.Range(-720f, 720f);
            for (float t = 0; t < life; t += Time.deltaTime)
            {
                rect.anchoredPosition = start + velocity * t + new Vector2(0, 0.5f * gravity * t * t);
                rect.localEulerAngles = new Vector3(0, 0, spin * t);
                bit.color = color.WithAlpha(1 - t / life);
                yield return null;
            }
            Destroy(bit.gameObject);
        }

        /// <summary>맞은 적: 그림이 붉게 물들었다가 돌아오고, 맞은 방향으로 살짝 밀려난다.</summary>
        private IEnumerator HitReaction(PieceWidget piece, float push)
        {
            var image = piece.ArtImage;
            var tint = piece.ArtTint;
            var hurt = new Color(1f, 0.45f, 0.4f, tint.a);
            StartCoroutine(Nudge(piece.Shape, new Vector2(push, 4), 0.24f));
            yield return Tween(0.24f, t => image.color = Color.Lerp(hurt, tint, t));
        }

        /// <summary>잠깐 그쪽으로 움직였다가 제자리로 돌아온다 (밀려남, 덤벼듦).</summary>
        private static IEnumerator Nudge(RectTransform target, Vector2 offset, float duration)
        {
            var home = target.anchoredPosition;
            yield return Tween(duration, t => target.anchoredPosition = home + offset * Mathf.Sin(t * Mathf.PI));
            target.anchoredPosition = home;
        }

        /// <summary>히트스톱: 강한 타격 순간에 시간을 거의 멈춘다.</summary>
        private static IEnumerator HitStop(float seconds)
        {
            float before = Time.timeScale;
            Time.timeScale = 0.05f;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = before;
        }

        /// <summary>보스 컷인: 어두운 띠 위로 적 그림이 오른쪽에서 왼쪽으로 지나가고, 기술 이름이 크게 찍힌다.</summary>
        private IEnumerator CutIn(Sprite art, string skill, string enemyName)
        {
            var band = Ui.Box(fxLayer, "CutIn", Ui.Ink.WithAlpha(0.92f), 1);
            band.rectTransform.At(0.5f, 0.5f, 0, 60, 2400, 300);
            band.raycastTarget = false;
            var stripeTop = Ui.Box(band.transform, "Top", Ui.Wax, 1);
            stripeTop.rectTransform.Fill(0, 1, 1, 1);
            stripeTop.rectTransform.offsetMin = new Vector2(0, -5);
            var stripeBottom = Ui.Box(band.transform, "Bottom", Ui.Wax, 1);
            stripeBottom.rectTransform.Fill(0, 0, 1, 0);
            stripeBottom.rectTransform.offsetMax = new Vector2(0, 5);
            stripeTop.raycastTarget = stripeBottom.raycastTarget = false;

            Image figure = null;
            if (art != null)
            {
                figure = Ui.Rect(band.transform, "Figure").gameObject.AddComponent<Image>();
                figure.sprite = art;
                figure.preserveAspect = true;
                figure.raycastTarget = false;
                figure.rectTransform.At(0.5f, 0.5f, 520, 10, 560, 420);
                figure.rectTransform.localScale = new Vector3(-1, 1, 1);
            }
            var label = Ui.Heading(band.transform, skill, 60, Ui.Memo, TextAnchor.MiddleLeft);
            label.rectTransform.At(0.5f, 0.5f, -300, 18, 900, 80);
            label.AddOutline(0.8f, 2);
            var sub = Ui.Label(band.transform, enemyName, Ui.H3, Ui.Danger, TextAnchor.MiddleLeft, bold: true);
            sub.rectTransform.At(0.5f, 0.5f, -300, -40, 900, 30);

            var group = band.gameObject.AddComponent<CanvasGroup>();
            var rect = band.rectTransform;
            Sound.Play("sfx_critical", volume: 0.6f);
            yield return Tween(0.16f, t =>
            {
                rect.localScale = new Vector3(1, t, 1);
                label.rectTransform.anchoredPosition = new Vector2(-300 - 200 * (1 - t), 18);
            });
            float hold = 0.75f;
            for (float t = 0; t < hold; t += Time.deltaTime)
            {
                if (figure != null)
                    figure.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(520, 300, t / hold), 10);
                yield return null;
            }
            yield return Tween(0.18f, t => group.alpha = 1 - t);
            Destroy(band.gameObject);
        }

        /// <summary>화면 전체가 한 번 물든다 (전체 공격).</summary>
        private IEnumerator Vignette(Color color, float strength)
        {
            var veil = Ui.Box(fxLayer, "Vignette", color.WithAlpha(0), 1);
            veil.rectTransform.Fill();
            veil.raycastTarget = false;
            yield return Tween(0.12f, t => veil.color = color.WithAlpha(strength * 0.5f * t));
            yield return Tween(0.4f, t => veil.color = color.WithAlpha(strength * 0.5f * (1 - t)));
            Destroy(veil.gameObject);
        }

        /// <summary>체인으로 묶인 두 카드 사이에 사슬 고리가 하나씩 걸린다.</summary>
        private IEnumerator ChainLinks(RectTransform parent, RectTransform a, RectTransform b, Color color)
        {
            var sprite = Art.Get("Icons/icon_signal_chain");
            Vector2 from = a.anchoredPosition, to = b.anchoredPosition;
            int count = Mathf.Max(2, Mathf.RoundToInt(Vector2.Distance(from, to) / 34f));
            for (int i = 1; i < count; i++)
            {
                var link = Ui.Rect(parent, "Link").gameObject.AddComponent<Image>();
                link.raycastTarget = false;
                if (sprite != null)
                {
                    link.sprite = sprite;
                    link.preserveAspect = true;
                    link.color = Color.Lerp(Color.white, color, 0.35f);
                }
                else
                {
                    link.sprite = UiSprites.Ring(16);
                    link.color = Ui.GoldHi;
                }
                var rect = link.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(34, 34);
                rect.anchoredPosition = Vector2.Lerp(from, to, i / (float)count) + new Vector2(0, -RevealHeight * 0.5f + 8);
                StartCoroutine(Pop(rect));
                yield return new WaitForSeconds(0.03f);
            }
        }

        private IEnumerator Flash(RectTransform shape)
        {
            var flash = Ui.Box(shape, "Flash", Color.white, 30);
            flash.rectTransform.Fill(inset: -10);
            flash.raycastTarget = false;
            yield return Tween(0.35f, t => flash.color = Color.white.WithAlpha(0.9f * (1 - t)));
            Destroy(flash.gameObject);
        }

        private IEnumerator Shake(float strength, float duration)
        {
            if (shaking)
                yield break;
            shaking = true;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                battleLayer.anchoredPosition = UnityEngine.Random.insideUnitCircle * strength * (1 - t / duration);
                yield return null;
            }
            battleLayer.anchoredPosition = Vector2.zero;
            shaking = false;
        }

        /// <summary>피해·회복 숫자가 대상 위에서 떠오르며 사라진다.</summary>
        private void Float(RectTransform at, string text, Color color, int size, float rise = 0, Color? outline = null)
        {
            var label = Ui.Label(fxLayer, text, size, color, TextAnchor.MiddleCenter, bold: true);
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(420, size + 24);
            rect.position = at.position;
            rect.anchoredPosition += new Vector2(UnityEngine.Random.Range(-36f, 36f), rise + UnityEngine.Random.Range(-10f, 10f));
            var edge = label.AddOutline();
            if (outline != null)
                edge.effectColor = outline.Value;
            StartCoroutine(FloatUp(label));
        }

        private static IEnumerator FloatUp(Text label)
        {
            var rect = label.rectTransform;
            var start = rect.anchoredPosition;
            var color = label.color;
            yield return Tween(0.18f, t => rect.localScale = Vector3.one * (1.5f - 0.5f * t));
            yield return Tween(0.8f, t =>
            {
                rect.anchoredPosition = start + new Vector2(0, 70 * t);
                label.color = color.WithAlpha(t < 0.5f ? 1 : 1 - (t - 0.5f) * 2);
            });
            Destroy(label.gameObject);
        }

        /// <summary>화면을 가로지르는 띠 배너 (턴 시작, 체인, 적의 큰 기술). fx는 글자 뒤에 깔 이펙트 그림.</summary>
        private IEnumerator Banner(string text, Color stripe, float hold, string sub = null, bool small = false, string fx = null)
        {
            float height = small ? 96 : 136;
            var band = Ui.Box(fxLayer, "Banner", Ui.Ink.WithAlpha(0.88f), 1);
            band.rectTransform.At(0.5f, 0.5f, 0, 70, 2400, height);
            band.raycastTarget = false;
            var top = Ui.Box(band.transform, "Top", stripe, 1);
            top.rectTransform.Fill(0, 1, 1, 1);
            top.rectTransform.offsetMin = new Vector2(0, -4);
            var bottom = Ui.Box(band.transform, "Bottom", stripe, 1);
            bottom.rectTransform.Fill(0, 0, 1, 0);
            bottom.rectTransform.offsetMax = new Vector2(0, 4);
            top.raycastTarget = bottom.raycastTarget = false;

            if (fx != null)
            {
                var glow = Ui.Icon(band.transform, fx, height * 2.2f);
                if (glow != null)
                {
                    glow.rectTransform.At(0.5f, 0.5f, 0, 0, height * 2.2f, height * 2.2f);
                    glow.color = Color.white.WithAlpha(0.8f);
                }
            }

            var label = Ui.Heading(band.transform, text, small ? 38 : 56, Ui.GoldHi, TextAnchor.MiddleCenter);
            label.rectTransform.Fill(0, sub != null ? 0.32f : 0, 1, 1);
            label.AddOutline(0.7f);
            if (sub != null)
            {
                var subLabel = Ui.Label(band.transform, sub, small ? Ui.Body : 22, Ui.Text, TextAnchor.MiddleCenter);
                subLabel.rectTransform.Fill(0, 0.04f, 1, 0.36f);
            }

            var group = band.gameObject.AddComponent<CanvasGroup>();
            var rect = band.rectTransform;
            yield return Tween(0.14f, t =>
            {
                rect.localScale = new Vector3(1, t, 1);
                label.rectTransform.anchoredPosition = new Vector2(-120 * (1 - t), 0);
            });
            yield return new WaitForSeconds(hold);
            yield return Tween(0.18f, t => group.alpha = 1 - t);
            Destroy(band.gameObject);
        }
    }
}
