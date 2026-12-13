using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Town;
using ChainKnights.Core.Net;
using ChainKnights.Core.Text;
using ChainKnights.Core.Profile;
using TMPro;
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
        /// <summary>공개 줄이 차지할 수 있는 가로 폭 (내 초상 오른쪽 x 400 ~ 화면 오른쪽 여백).</summary>
        private const float RevealRowMax = 1460;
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
        private HitFx hitFx; // 파티클 타격 이펙트 (적 그림 위, fxLayer 아래)
        private Image background;

        // 전투 화면 조각
        private TextMeshProUGUI turnLabel, timerLabel, costLabel, deckLabel, logLabel, signalHeader, confirmLabel;
        private Text toastLabel;
        private Image timerFill;
        private TextMeshProUGUI handHint;
        private CanvasGroup handHintGroup;
        private TextMeshProUGUI myHpLabel;
        private TextMeshProUGUI waveLabel;
        // 리링크풍 전투 머리: 단계 알약(카드 고르기 · 공개 · 적 행동), 보스 막대, 전체 공격 경고 띠
        private TextMeshProUGUI phaseLabel;
        private Image phasePill;
        private RectTransform bossBar, warnBand;
        private TextMeshProUGUI bossPct, warnLabel;
        private GhostBar bossGhost;
        private readonly List<(int part, GhostBar bar, TextMeshProUGUI label)> bossParts = new List<(int, GhostBar, TextMeshProUGUI)>();
        private Image myHpFill;
        private RectTransform elementWheel;
        // 고른 적의 속성 · 약점 두 줄 (상성 고리 왼쪽)
        private TMP_Text weakTitle, weakLine;
        // 손패를 그릴 때의 대상 속성 (바뀌면 손패의 ×2 · ×½ 표시를 다시 그린다)
        private Element? handTargetElement;
        private bool handTargetDrawn;
        // 손패 카드 사이 간격 (카드가 많으면 좁아진다). 패드 커서 표시도 같은 간격을 쓴다
        private float handSpacing = 172f;
        private readonly Dictionary<Element, RectTransform> wheelGlyphs = new Dictionary<Element, RectTransform>();
        private RectTransform journalFull, journalCompact;
        private TextMeshProUGUI journalLast;
        private bool journalOpen;
        private RectTransform handArea, enemyArea, coinRow;
        private CanvasGroup handGroup, controlsGroup, actionsGroup;
        private Button confirmButton, passButton;
        private readonly List<Button> signalButtons = new List<Button>();
        private readonly List<PartyWidget> party = new List<PartyWidget>();
        private readonly List<RectTransform> partyFloatAt = new List<RectTransform>();
        private readonly List<RectTransform> bubbles = new List<RectTransform>();
        private readonly List<TextMeshProUGUI> bubbleLabels = new List<TextMeshProUGUI>();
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
        // 결과 화면의 아서별 기여: 준 피해, 회복, 받아 낸 피해
        private readonly int[] arthurDamage = new int[BattleRules.MaxArthurs];
        private readonly int[] arthurHealed = new int[BattleRules.MaxArthurs];
        private readonly int[] arthurTaken = new int[BattleRules.MaxArthurs];
        private RectTransform currentSlot; // 지금 효과를 처리 중인 공개 카드 (투사체 출발점)

        // 연출 중에 화면에 보이는 HP. 이벤트를 하나씩 보여주면서 실제 값까지 따라간다.
        private int[] shownArthurHp, shownEnemyHp;
        /// <summary>
        /// 화면에 서 있는 적 무리와 그 번호. 턴을 처리하면 세션은 이미 다음 무리로 넘어가 있어서,
        /// 공개 연출 동안에는 이것을 본다 (예전엔 1턴 공개 중에 「WAVE 2 / 3」이 먼저 뜨고 이름 · 상태가 다음 무리 것이었다).
        /// </summary>
        private List<Enemy> shownEnemies = new List<Enemy>();
        private int shownWave = 1;
        private int[][] shownPartHp;

        private void Start()
        {
            Application.targetFrameRate = 60;
            InstallSafetyNet();
            InitSteam();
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
            hitFx = HitFx.Create(Ui.Rect(root, "HitFx").Fill());
            fxLayer = Ui.Rect(root, "Fx").Fill();
            overlayLayer = Ui.Rect(root, "Overlay").Fill();
            BuildToast();
            transition = ScreenTransition.Create(canvasRect);

            // 확인용 실행(-autoshot)은 내 저장을 건드리지 않고 새 데이터로 돈다.
            ProfileStore.ReadOnly = Environment.GetCommandLineArgs().Contains("-autoshot") || Environment.GetCommandLineArgs().Contains("-soak");
            profile = ProfileStore.Load();
            var cmd = Environment.GetCommandLineArgs();
            // 체험 모드(-festival): 내 저장은 건드리지 않고, 손님마다 새 사람으로 시작한다 (BattleScreen.Festival.cs)
            festival = cmd.Contains("-festival");
            GameSettings.Kiosk = festival;
            if (festival)
            {
                ProfileStore.ReadOnly = true;
                profile = PlayerProfile.CreateNew();
            }
            myJob = profile.MainJob;
            int nameArg = Array.IndexOf(cmd, "-name");
            // -name 가렌: 광장에 보이는 이름. 확인용 실행뿐 아니라 시연용 노트북(run_on_laptop_A/B.cmd)도 쓴다.
            if (nameArg >= 0 && nameArg + 1 < cmd.Length && !string.IsNullOrWhiteSpace(cmd[nameArg + 1]))
                profile.Name = cmd[nameArg + 1].Trim();

            GameSettings.ApplyAll();
            GameSettings.ServerAddressChanged = () =>
            {
                LeavePlaza();
                plazaLastError = null;
                if (lobbyActive)
                {
                    ConnectPlaza();
                    RefreshLobbyPlayers();
                }
            };
            if (Environment.GetCommandLineArgs().Contains("-autoshot"))
                ShowHome();
            else
                ShowTitle();
            StartAutoShotIfRequested();
            StartSoakIfRequested();
        }

        // 화면 전환: 다음 ClearScreens가 쓸 연출. 보통은 Fade, 출격은 Slash + 의뢰 카드 (LaunchBattle이 정한다).
        private ScreenTransition transition;
        private ScreenTransition.Kind nextTransition = ScreenTransition.Kind.Fade;
        private ScreenTransition.Card nextCard;
        // 출격 카드가 떠 있는 동안 전투를 멈춰 두고, 카드가 걷히면 afterIntro(첫 턴 시작)를 부른다.
        private bool introHold;
        private Action afterIntro;

        private void EndIntro()
        {
            introHold = false;
            var start = afterIntro;
            afterIntro = null;
            start?.Invoke();
        }

        /// <summary>모든 화면 위에 뜨는 짧은 알림 (플레이트 위 글씨).</summary>
        private void BuildToast()
        {
            var layer = Ui.Rect(root, "Toast").Fill();
            // 알림: 가운데 아래 유리 띠 (양끝이 사라진다)
            var plate = Kit.Fade(layer, "Plate", Kit.Night, (0, 0), (0.15f, 0.92f), (0.85f, 0.92f), (1, 0));
            plate.rectTransform.At(0.5f, 0, 0, 440, 900, 48);
            Kit.Fade(plate.transform, "Top", Kit.Cyan, (0, 0), (0.2f, 0.7f), (0.8f, 0.7f), (1, 0)).rectTransform.TopLeft(0, 0, 900, 1);
            toastLabel = Ui.Label(plate.transform, "", Ui.Body, Ui.Paper, TextAnchor.MiddleCenter, bold: true);
            toastGroup = plate.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0;
        }


        private void ClearScreens()
        {
            StopAllCoroutines();
            // 지금 화면을 떠나는 화면으로 넘기고 연출을 건다. 아래에서 층을 비우고 부른 쪽이 새 화면을 그린다.
            var card = nextCard;
            var kind = nextTransition;
            nextCard = null;
            nextTransition = ScreenTransition.Kind.Fade;
            afterIntro = null;
            bossEventHold = false;
            introHold = card != null;
            transition.Change(kind, background, root, new[] { battleLayer, fxLayer, overlayLayer }, card, card != null ? (Action)EndIntro : null);
            Time.timeScale = 1f;
            settingsOpen = false;
            plazaOpen = false;
            atTitle = false;
            lobbyActive = false;
            lobbyMenu = null;
            session = null;
            resolving = false;
            if (toastGroup != null)
                toastGroup.alpha = 0;
            battleLayer.anchoredPosition = Vector2.zero;
            Ui.Clear(battleLayer);
            Ui.Clear(fxLayer);
            Ui.Clear(overlayLayer);
            hitFx.Clear();
        }

        // ───────────────────────── 메인 메뉴 · 덱 편성 ─────────────────────────

        private void ShowTitle()
        {
            ClearScreens();
            atTitle = true;
            // 꿈 · 안내 도중에 타이틀로 오면 (5분 무입력 · 처음부터) 그 상태를 걷는다 (몽키 테스트에서 찾음)
            dreamActive = false;
            tutorialActive = false;
            tutorialHold = false;
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_title");
            if (festival)
            {
                // 체험 모드: 아무 키가 새 손님. 타이틀에는 체험판 표시를 두지 않는다
                TitleScreen.Build(overlayLayer, this, null, BeginFestival, null, SkipToTown);
                return;
            }
            string summary = profile.ClearedQuests.Count > 0 || profile.Renown > 0
                ? L.F("title.continue", profile.Name, CardText.JobName(profile.MainJob), profile.ClearedQuests.Count, QuestCatalog.All.Count, profile.Renown)
                : null;
            TitleScreen.Build(overlayLayer, this, summary, () =>
            {
                // 첫 실행: 이름을 한 번 묻는다 (확인용 실행은 건너뛴다)
                // 첫 실행: 네 사람의 아침부터 (이름은 접수대에서 파티 이름으로 묻는다). 확인용 실행은 건너뛴다
                bool fresh = profile.Name == NameEntry.DefaultName && profile.ClearedQuests.Count == 0 && profile.Renown == 0 && !TownProgress.Has(profile, "pro:start");
                if (fresh && !ProfileStore.ReadOnly)
                    BeginPrologue();
                else
                    ShowHome();
            }, null); // 체험 모드는 실행 인자 -festival로만 (타이틀에 「체험 시작」 띠를 두지 않는다)
        }

        /// <summary>접수대 (리링크풍 메뉴 띠). 메인은 광장(ShowHome → ShowLobby)이고, 여기는 Esc 메뉴에서 온다.</summary>
        private void ShowDesk()
        {
            ClearScreens();
            ApplyBackground(Art.Get("Backgrounds/bg_guild_desk") != null ? "Backgrounds/bg_guild_desk" : "Backgrounds/bg_title");
            Sound.Music("bgm_guild");
            DeskScreen.Build(overlayLayer, profile, this, new DeskScreen.Actions
            {
                Solo = ShowQuestCounter,
                Party = () => ShowPlazaFrom(ShowDesk),
                Deck = () => ShowDeck(ShowDesk),
                Supply = () => ShowGacha(ShowDesk),
                Archive = () => ShowCollection(ShowDesk),
                Settings = () => OpenSettings(null),
                Back = ShowHome,
                Blocked = () => settingsOpen,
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

        /// <summary>
        /// 공통 메뉴 틀 (리링크풍): 어두운 유리 판에 문장 + 제목, 접수대와 같은 메뉴 띠를 세로로. 광장 Esc 메뉴와 전투 일시정지가 같이 쓴다.
        /// 첫 항목이 골라진 채로 열리고 ↑↓ · Enter · Esc. danger는 옅은 붉은 글씨. 연출은 실제 시간이라 일시정지 중에도 움직인다.
        /// </summary>
        private RectTransform OpenMenu(string title, Action onClose, params (string label, Action action, bool danger, bool primary)[] items)
        {
            var menu = Ui.Rect(overlayLayer, "Menu").Fill();
            var dim = Ui.Rect(menu, "Dim").gameObject.AddComponent<Image>();
            dim.color = Kit.Night.WithAlpha(0.7f);
            dim.rectTransform.Fill();
            float h = 120 + items.Length * (KitBand.Height + 10) + 30;
            float w = KitBand.Width + 100;
            var panel = Kit.Glass(menu, "Panel", w, h);
            panel.color = Ui.Hex("#0C1424").WithAlpha(0.9f);
            panel.rectTransform.At(0.5f, 0.5f, 0, 0, w, h);
            Kit.Emblem(panel.transform, 56).rectTransform.TopLeft(34, 22, 56, 56);
            Kit.Label(panel.transform, title, 34, Kit.Text).rectTransform.TopLeft(104, 22, w - 140, 56);
            Kit.Hairline(panel.transform, 34, 94, w - 68, 0.6f);

            var list = Ui.Rect(panel.transform, "List");
            list.TopLeft(50, 116, KitBand.Width, h - 130);
            var kit = list.gameObject.AddComponent<KitMenu>();
            float openedAt = Time.unscaledTime;
            kit.Back = () => { if (Time.unscaledTime - openedAt > 0.15f) onClose(); };
            float y = 0;
            foreach (var (label, action, danger, primary) in items)
            {
                var band = KitBand.Create(list, "", label, null, null, action);
                ((RectTransform)band.transform).TopLeft(0, y, KitBand.Width, KitBand.Height);
                if (danger)
                    band.Tint(Ui.Hex("#F3A79C"));
                kit.Add(band);
                y += KitBand.Height + 10;
            }
            return menu;
        }

        /// <summary>전투 일시정지: 계속 · 설정 · 의뢰 포기(파티 나가기) · 타이틀로. 시간을 멈춘다.</summary>
        private void OpenPause()
        {
            if (settingsOpen || session == null)
                return;
            settingsOpen = true;
            Time.timeScale = 0f;
            RectTransform pause = null;
            void Close()
            {
                settingsOpen = false;
                Time.timeScale = 1f;
                if (pause != null)
                    Destroy(pause.gameObject);
                pause = null;
            }
            pause = OpenMenu(L.T("pause.title"), Close,
                (L.T("pause.resume"), Close, false, true),
                (L.T("pause.settings"), () => { Close(); OpenSettings(OpenPause); }, false, false),
                (L.T(coop != null ? "pause.leaveParty" : "pause.giveUp"), () => { Close(); if (coop != null) { LeaveCoop(); ShowHome(); } else if (DreamActive) EndDream(); else if (ProSortieActive && CurrentQuest.Id == "start-1") ReturnToGuild(); else if (festival) ShowFestivalSetup(); else ShowSetup(); }, true, false),
                (L.T(festival ? "festival.restart" : "lobby.menu.toTitle"), () => { Close(); FestivalRestart(); }, true, false));
        }

        private void ShowDeck() => ShowDeck(ShowHome);

        /// <summary>덱 편성. back은 돌아갈 곳 (출격 준비에서 왔으면 출격 준비로).</summary>
        private void ShowDeck(Action back)
        {
            ClearScreens();
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_guild");
            new DeckScreen(profile, Toast, back).Build(overlayLayer);
        }

        private void ShowGacha() => ShowGacha(ShowHome);

        /// <summary>길드 보급. back은 온 곳 (광장 보급소면 광장, 접수대면 접수대).</summary>
        private void ShowGacha(Action back)
        {
            ClearScreens();
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_guild");
            gacha = new GachaScreen(profile, this, Toast, back);
            gacha.Build(overlayLayer);
        }

        private void ShowCollection() => ShowCollection(ShowHome);

        private void ShowCollection(Action back)
        {
            ClearScreens();
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_guild");
            new CollectionScreen(profile, this, Toast, back).Build(overlayLayer);
        }

        // ───────────────────────── 출격 준비 (의뢰 게시판) ─────────────────────────

        private void ShowSetup()
        {
            ClearScreens();
            ApplyBackground(Art.Get("Backgrounds/bg_guild_desk") != null ? "Backgrounds/bg_guild_desk" : "Backgrounds/bg_title");
            Sound.Music("bgm_guild");
            SetupScreen.Build(overlayLayer, profile, CurrentQuest, myJob, this, new SetupScreen.Actions
            {
                Pick = job =>
                {
                    myJob = job;
                    profile.MainJob = job;
                    ProfileStore.Save(profile);
                },
                Go = StartBattle,
                EditDeck = () => ShowDeck(ShowSetup),
                ChangeQuest = ShowQuestCounter,
                Back = ShowQuestCounter, // 온 곳으로: 출격 준비는 의뢰 게시판에서 온다
                Blocked = () => settingsOpen,
            });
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
            if (r.DropCardId > 0) parts.Add(L.F("battle.reward.card", CardCatalog.Get(r.DropCardId).Name));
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
            path = path ?? QuestArt.BackdropPath(CurrentQuest);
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
            // 자동 촬영(-enemies)만: 마지막 무리(보스)부터 바로 시작해 적 그림을 확인한다
            if (autoShotLastWave)
                waves = new[] { waves[waves.Count - 1] };
            LaunchBattle(new BattleSetup
            {
                Arthurs = arthurs,
                Enemies = waves[0],
                NextWaves = waves.Skip(1).ToList(),
                Random = new SeededBattleRandom(Environment.TickCount),
                // 첫 전투 안내: 1턴에 동료 신호와 같은 속성이 내 손에도 있어 체인이 반드시 한 번 보인다
                OpeningChain = (festival || !GameSettings.TutorialDone || ProSortieActive) && q.Id == "start-1",
            });
        }

        /// <summary>혼자 출격과 협력이 같이 쓰는 전투 시작. 세션을 만들고 화면을 짓고 1턴을 시작한다.</summary>
        private void LaunchBattle(BattleSetup setup)
        {
            var q = CurrentQuest;
            nextTransition = ScreenTransition.Kind.Slash;
            nextCard = new ScreenTransition.Card
            {
                // 꿈은 레이드 그림(빙결룡) 대신 얼음 동굴 배경: 보스는 바로 뒤 등장 컷씬에서 처음 보인다
                Art = (q.Id == "dream" ? null : QuestArt.Get(q)) ?? QuestArt.Backdrop(q),
                Kicker = L.F("transition.kicker", L.T("result.kind." + q.Kind.ToString().ToLowerInvariant())),
                Title = q.Name,
                Detail = q.Description,
            };
            ClearScreens();
            ApplyBackground();
            Sound.Music(q.Music);
            battleLayer.anchoredPosition = Vector2.zero;
            shaking = false;
            resolving = false;
            damageDealt = 0;
            bestChainThisBattle = 0;
            Array.Clear(arthurDamage, 0, arthurDamage.Length);
            Array.Clear(arthurHealed, 0, arthurHealed.Length);
            Array.Clear(arthurTaken, 0, arthurTaken.Length);
            log.Clear();
            picked.Clear();
            enemyTarget = TargetRef.None;
            allyTarget = Me;
            session = new BattleSession(setup);
            // 보이는 HP를 새 전투 것으로 (전 전투의 배열이 남아 있으면 적 · 부위 수가 달라 어긋난다)
            SyncShown();
            SendPlazaStatus(2);

            BuildBattleView();
            Log($"<b>{q.Name}</b>");
            // 첫 턴(손패·안내)은 출격 카드가 걷힌 뒤에 시작한다
            afterIntro = () =>
            {
                if (coop == null)
                    BeginTutorialIfNeeded();
                // 꿈: 1턴 전에 하얀 왕 등장 컷씬 (BattleScreen.DreamBoss)
                if (DreamKing && !dreamIntroDone)
                {
                    dreamIntroDone = true;
                    StartCoroutine(DreamBossIntro(BeginTurn));
                    return;
                }
                BeginTurn();
            };
            if (!introHold)
                EndIntro();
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

            // 리링크풍 (Docs/UI_목업_전투_리링크.html): 상자 없이 그림 위에 어둠만 깐다. 위(제목·시간), 아래(손패), 왼쪽(파티).
            Kit.FadeUp(battleLayer, "Floor", Kit.Night, (0, 0.95f), (0.28f, 0.82f), (0.48f, 0f), (0.78f, 0f), (1, 0.6f)).rectTransform.Fill();
            Kit.Fade(battleLayer, "Left", Kit.Night, (0, 0.65f), (0.26f, 0f), (1, 0f)).rectTransform.Fill();

            BuildTopBar();
            BuildEnemies();
            BuildParty();
            BuildLog();
            BuildControls();

        }

        private void BuildTopBar()
        {
            // 왼쪽 위: 문장 + 의뢰 이름 + 지역 · WAVE (Cinzel), 아래 사라지는 실선
            var q = CurrentQuest;
            Kit.Emblem(battleLayer, 70).rectTransform.TopLeft(31, 22, 70, 70);
            // 지역 의뢰는 지역 이름을 떼고 (아래 줄에 따로), 레이드 · 던전은 이름 그대로
            var region = QuestCatalog.RegionOf(q);
            string shortName = region != null && q.Name.StartsWith(region.Name + " · ") ? q.Name.Substring(region.Name.Length + 3) : q.Name;
            Kit.Label(battleLayer, shortName, 34, Kit.Text).rectTransform.TopLeft(116, 20, 560, 46);
            waveLabel = Kit.Label(battleLayer, "", 14, Kit.Gold, face: Kit.Face.Title, look: Kit.Look.Shadow, spacing: 22);
            waveLabel.rectTransform.TopLeft(118, 66, 600, 24);
            Kit.Hairline(battleLayer, 120, 106, 576, 0.7f);

            // 가운데 위: TURN · 큰 숫자 · 단계 알약
            Kit.Label(battleLayer, "TURN", 14, Kit.Dim, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Shadow, spacing: 45)
                .rectTransform.At(0.5f, 1, 0, -26, 200, 20);
            turnLabel = Kit.Label(battleLayer, "1", 56, Color.white, TextAlignmentOptions.Center, Kit.Face.Title);
            turnLabel.rectTransform.At(0.5f, 1, 0, -70, 200, 64);
            phasePill = Ui.Rect(battleLayer, "Phase").gameObject.AddComponent<Image>();
            phasePill.sprite = KitArt.Draw("hexpill", 128, 100, pen => pen.Fill(1f, 8, 0, 92, 0, 100, 50, 92, 100, 8, 100, 0, 50));
            phasePill.raycastTarget = false;
            phasePill.rectTransform.At(0.5f, 1, 0, -118, 140, 26);
            phaseLabel = Kit.Label(phasePill.transform, "", 15, Ui.Hex("#0F2638"), TextAlignmentOptions.Center, look: Kit.Look.Plain);
            phaseLabel.rectTransform.Fill();
            SetPhase(L.T("battle.phase.plan"), false);

            // 오른쪽 위 묶음(시간 · 상성 고리 · 일지 한 줄) 뒤에 옅은 그늘: 밝은 하늘 배경에서도 읽히게
            var cornerShade = Kit.Fade(battleLayer, "CornerShade", Kit.Night, (0, 0f), (0.45f, 0.42f), (1, 0.55f));
            cornerShade.rectTransform.TopRight(0, 0, 640, 236);
            var cornerFoot = Kit.FadeUp(battleLayer, "CornerShadeFoot", Kit.Night, (0, 0f), (1, 0.4f));
            cornerFoot.rectTransform.TopRight(0, 236, 640, 40);

            // 오른쪽 위: 남은 시간 고리 (하늘색, 5초 아래면 붉게) + 큰 숫자 + TIME
            var ring = Ui.Rect(battleLayer, "Timer");
            ring.TopRight(36, 17, 130, 130);
            var back = ring.gameObject.AddComponent<Image>();
            back.sprite = KitArt.Draw("timerDisc", 128, 100, pen => pen.Fill(1f, Disc(50, 50, 46)));
            back.color = Kit.Night.WithAlpha(0.6f);
            back.raycastTarget = false;
            var groove = Ui.Rect(ring, "Groove").gameObject.AddComponent<Image>();
            groove.sprite = KitArt.Draw("timerRing", 160, 100, pen => pen.Width(4).Circle(50, 50, 45));
            groove.color = Kit.Edge.WithAlpha(0.22f);
            groove.raycastTarget = false;
            groove.rectTransform.Fill();
            timerFill = Ui.Rect(ring, "Fill").gameObject.AddComponent<Image>();
            timerFill.sprite = groove.sprite;
            timerFill.type = Image.Type.Filled;
            timerFill.fillMethod = Image.FillMethod.Radial360;
            timerFill.fillOrigin = (int)Image.Origin360.Top;
            timerFill.fillClockwise = false;
            timerFill.color = Kit.Cyan;
            timerFill.raycastTarget = false;
            timerFill.rectTransform.Fill();
            timerLabel = Kit.Label(ring, "20", 52, Color.white, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Glow);
            timerLabel.rectTransform.Fill();
            Kit.Label(battleLayer, "TIME", 13, Kit.Dim, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Shadow, spacing: 40)
                .rectTransform.TopRight(36, 152, 130, 20);
            BuildElementWheel();
        }

        /// <summary>다각형으로 쓴 원 (Pen.Fill용 좌표 배열).</summary>
        private static float[] Disc(float cx, float cy, float r)
        {
            var points = new float[64 * 2];
            for (int i = 0; i < 64; i++)
            {
                float a = i / 64f * Mathf.PI * 2;
                points[i * 2] = cx + r * Mathf.Cos(a);
                points[i * 2 + 1] = cy + r * Mathf.Sin(a);
            }
            return points;
        }

        /// <summary>가운데 위 단계 알약: 카드 고르기 · 공개는 하늘색, 적 행동은 붉은색.</summary>
        private void SetPhase(string text, bool danger)
        {
            if (phaseLabel == null)
                return;
            phaseLabel.text = text;
            phaseLabel.color = danger ? Color.white : Ui.Hex("#0F2638");
            phasePill.color = danger ? Ui.Hex("#B42A22") : Ui.Hex("#7CC4E2");
            phasePill.rectTransform.sizeDelta = new Vector2(Kit.Width(phaseLabel) + 44, 26);
        }

        /// <summary>
        /// 속성 상성 고리 (시간 왼쪽): 점선 원 위에 화 · 풍 · 빙, 가운데에 광 · 암. 아래에 「화 › 풍 › 빙 › 화 · 광 ⇄ 암」.
        /// 고른 대상의 속성은 흰 테, 그것에 강한 속성은 커지며 빛난다.
        /// </summary>
        private void BuildElementWheel()
        {
            wheelGlyphs.Clear();
            // 고리 뒤 어두운 원판: 밝은 하늘에서도 아이콘이 묻히지 않게
            elementWheel = Ui.Rect(battleLayer, "ElementWheel");
            elementWheel.TopRight(182, 6, 172, 172);
            var disc = Ui.Rect(elementWheel, "Disc").gameObject.AddComponent<Image>();
            disc.sprite = KitArt.Draw("timerDisc", 128, 100, pen => pen.Fill(1f, Disc(50, 50, 46)));
            disc.color = Kit.Night.WithAlpha(0.55f);
            disc.raycastTarget = false;
            disc.rectTransform.Fill();
            // 화 → 풍 → 빙 → 화 (시계 방향, 화살표가 가리키는 쪽에 2배). 붓 좌표는 y가 아래로.
            var arrows = Ui.Rect(elementWheel, "Arrows").gameObject.AddComponent<Image>();
            arrows.sprite = KitArt.Draw("wheelArrows", 192, 100, pen =>
            {
                pen.Width(2.2f);
                const float r = 35;
                foreach (float from in new[] { -90f, 30f, 150f })
                {
                    float a0 = (from + 24) * Mathf.Deg2Rad, a1 = (from + 120 - 26) * Mathf.Deg2Rad;
                    for (int i = 0; i < 12; i++)
                    {
                        float t0 = Mathf.Lerp(a0, a1, i / 12f), t1 = Mathf.Lerp(a0, a1, (i + 1) / 12f);
                        pen.Line(50 + r * Mathf.Cos(t0), 50 + r * Mathf.Sin(t0), 50 + r * Mathf.Cos(t1), 50 + r * Mathf.Sin(t1));
                    }
                    // 끝의 화살촉: 접선 방향으로 뾰족하게
                    var tip = new Vector2(50 + r * Mathf.Cos(a1 + 0.1f), 50 + r * Mathf.Sin(a1 + 0.1f));
                    var dir = new Vector2(-Mathf.Sin(a1), Mathf.Cos(a1));
                    var side = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                    var back = tip - dir * 7;
                    pen.Fill(1f, tip.x, tip.y, back.x + side.x * 4.5f, back.y + side.y * 4.5f, back.x - side.x * 4.5f, back.y - side.y * 4.5f);
                }
                // 광 ⇄ 암: 가운데 짧은 양쪽 화살표
                pen.Line(44, 66, 56, 66);
                pen.Fill(1f, 41, 66, 46, 63, 46, 69);
                pen.Fill(1f, 59, 66, 54, 63, 54, 69);
            });
            arrows.color = Kit.Gold.WithAlpha(0.85f);
            arrows.raycastTarget = false;
            arrows.rectTransform.Fill();
            var spots = new (Element element, Vector2 at, float size)[]
            {
                (Element.Fire, new Vector2(0, 60), 46), (Element.Wind, new Vector2(52, -30), 46), (Element.Ice, new Vector2(-52, -30), 46),
                (Element.Light, new Vector2(-19, 6), 32), (Element.Dark, new Vector2(19, 6), 32),
            };
            foreach (var (element, at, size) in spots)
            {
                var holder = Ui.Rect(elementWheel, element.ToString());
                holder.At(0.5f, 0.5f, at.x, at.y, size, size);
                var glow = Ui.Rect(holder, "Ring").gameObject.AddComponent<Image>();
                glow.sprite = KitArt.Glow;
                glow.color = Color.clear;
                glow.raycastTarget = false;
                glow.rectTransform.At(0.5f, 0.5f, 0, 0, size * 2.2f, size * 2.2f);
                var icon = Ui.Icon(holder, $"Icons/icon_element_{Ui.ElementKey(element)}", size);
                if (icon != null)
                    icon.rectTransform.Fill();
                else
                    Kit.Label(holder, CardText.ElementGlyph(element), 15, Ui.ElementColor(element), TextAlignmentOptions.Center, Kit.Face.Bold).rectTransform.Fill();
                holder.gameObject.AddComponent<CanvasGroup>();
                wheelGlyphs[element] = holder;
            }
            // 왼쪽: 고른 적의 속성과 약점 (큰 글씨 두 줄), 그 아래 상성 한 줄
            weakTitle = Kit.Label(battleLayer, "", 19, Kit.Text, TextAlignmentOptions.MidlineRight, look: Kit.Look.Shadow);
            weakTitle.rectTransform.TopRight(366, 44, 270, 28);
            weakLine = Kit.Label(battleLayer, "", 24, Kit.Gold, TextAlignmentOptions.MidlineRight, Kit.Face.Bold, Kit.Look.Shadow);
            weakLine.rectTransform.TopRight(366, 74, 270, 34);
            Kit.Label(battleLayer, L.T("battle.wheelCaption"), 15, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Shadow)
                .rectTransform.TopRight(366, 116, 270, 22);
        }

        private static string Tint(string text, Element element) => $"<color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(Ui.ElementColor(element), Color.white, 0.35f))}>{text}</color>";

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
            // 무리가 바뀌는 사이에는 대상이 지금 무리에 없을 수 있다
            var enemy = enemyTarget.Side == BattleSide.Enemy && enemyTarget.Index >= 0 && enemyTarget.Index < session.Enemies.Count ? session.Enemies[enemyTarget.Index] : null;
            Element? target = enemy?.Element;
            Element? strong = target.HasValue ? StrongAgainst(target.Value) : (Element?)null;
            foreach (var pair in wheelGlyphs)
            {
                bool isTarget = target == pair.Key;
                bool isStrong = strong == pair.Key;
                pair.Value.localScale = Vector3.one * (isStrong ? 1.3f : isTarget ? 1.08f : 0.9f);
                pair.Value.GetComponent<CanvasGroup>().alpha = isStrong || isTarget || !target.HasValue ? 1f : 0.45f;
                var glow = pair.Value.Find("Ring").GetComponent<Image>();
                glow.color = isStrong ? Kit.Gold.WithAlpha(0.85f) : isTarget ? Color.white.WithAlpha(0.45f) : Color.clear;
            }
            if (weakTitle != null)
            {
                if (enemy == null)
                {
                    weakTitle.text = L.T("battle.weak.none");
                    weakLine.text = "";
                }
                else
                {
                    var t = enemy.Element;
                    weakTitle.text = L.F("battle.weak.target", enemy.Name, Tint(CardText.ElementName(t), t));
                    var all = new[] { Element.Fire, Element.Wind, Element.Ice, Element.Light, Element.Dark };
                    string strongText = string.Join("·", all.Where(e => ElementChart.Multiplier(e, t) > 1).Select(e => Tint(CardText.ElementName(e), e)));
                    string weakText = string.Join("·", all.Where(e => ElementChart.Multiplier(e, t) < 1).Select(e => CardText.ElementName(e)));
                    weakLine.text = L.F("battle.weak.strong", strongText)
                        + (weakText.Length > 0 ? "   <size=70%><color=#8FA0B4>" + L.F("battle.weak.resist", weakText) + "</color></size>" : "");
                }
            }
            // 대상 속성이 바뀌면 손패의 ×2 · ×½ 표시를 다시 그린다
            if (handArea != null && !resolving && (!handTargetDrawn || handTargetElement != target) && !HoverLift.AnyDragging)
                RebuildHand();
        }

        /// <summary>손패 대상(적) 속성. 아군 대상 카드와는 상관없이 지금 노리는 적.</summary>
        private Element? HandTargetElement()
        {
            var enemy = enemyTarget.Side == BattleSide.Enemy && enemyTarget.Index >= 0 && enemyTarget.Index < session.Enemies.Count ? session.Enemies[enemyTarget.Index] : null;
            return enemy?.Element;
        }

        private void BuildEnemies()
        {
            enemyArea = Ui.Rect(battleLayer, "Enemies");
            enemyArea.At(0.5f, 1, 0, -380, 1100, 520);

            var enemies = session.Enemies;
            if (enemies.Count == 1 && enemies[0].Art == Encounters.WhiteKingArt)
            {
                // 꿈의 보스: 왕 + 떠 있는 결정 둘 (BattleScreen.DreamBoss)
                BuildWhiteKing(enemies[0]);
                var kingLabels = Ui.Rect(enemyArea, "Labels").Fill();
                foreach (var piece in pieces.Values)
                    piece.LiftLabels(kingLabels);
                BuildBossBar();
                return;
            }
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
                BuildBossBar();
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
                // 요정처럼 제 그림이 있는 적은 그 그림을 제 색으로, 구골은 속성 색을 입힌다
                string art = enemy.Art ?? "Enemies/enemy_golem";
                // 혼자 나오는 상대는 크게: 기사는 정사각 그림, 대련 상대는 마을 사람 전신 그림(세로)
                float w = 240, h = 240;
                if (enemies.Count == 1 && enemy.Art != null)
                {
                    if (enemy.Art.StartsWith("Characters/")) { w = 280; h = 440; }
                    else { w = 340; h = 340; }
                }
                AddPiece(i, -1, name, color, art, enemy.Art != null ? Color.white : tint, new Vector2((i - (enemies.Count - 1) / 2f) * 320, -55), w, h, element: enemy.Element);
            }
            BuildBossBar();
        }

        /// <summary>
        /// 적이 하나뿐이면 (기사 · 레이드) 위 가운데에 긴 보스 막대: 이름 · BOSS · 남은 % · 굵은 붉은 막대(흰 잔상), 그 아래 부위 막대.
        /// 그림 옆 이름표는 숨긴다. 무리가 바뀌면 다시 그린다.
        /// </summary>
        private void BuildBossBar()
        {
            if (bossBar != null)
                Destroy(bossBar.gameObject);
            bossBar = null;
            bossParts.Clear();
            if (session.Enemies.Count != 1)
                return;
            var boss = session.Enemies[0];
            foreach (var piece in pieces.Values)
                piece.HideLabels();

            const float w = 880;
            bossBar = Ui.Rect(battleLayer, "BossBar");
            bossBar.At(0.5f, 1, 0, -192, w, 100);
            var icon = Ui.Icon(bossBar, $"Icons/icon_element_{Ui.ElementKey(boss.Element)}", 29);
            if (icon != null)
                icon.rectTransform.TopLeft(0, 4, 29, 29);
            var name = Kit.Label(bossBar, boss.Name, 26, Kit.Text);
            name.rectTransform.TopLeft(38, 0, 600, 38);
            Kit.Label(bossBar, CurrentQuest != null && CurrentQuest.Kind == QuestKind.Spar ? "SPAR" : "BOSS", 14, Kit.Gold, face: Kit.Face.Title, look: Kit.Look.Shadow, spacing: 36)
                .rectTransform.TopLeft(38 + Kit.Width(name) + 14, 8, 140, 26);
            bossPct = Kit.Label(bossBar, "", 26, Color.white, TextAlignmentOptions.MidlineRight, Kit.Face.Title);
            bossPct.rectTransform.TopRight(0, 0, 160, 38);
            bossGhost = Bar(bossBar, 0, 42, w, 14, Ui.Hex("#E2735A"));
            float x = 0;
            foreach (var part in boss.Parts)
            {
                var tag = Kit.Label(bossBar, "PART", 12, Ui.Hex("#0F2638"), TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain, spacing: 20);
                var tagBack = Ui.Rect(bossBar, "PartTag").gameObject.AddComponent<Image>();
                tagBack.color = Kit.Cyan;
                tagBack.raycastTarget = false;
                tagBack.rectTransform.TopLeft(x, 66, 54, 18);
                tag.transform.SetParent(tagBack.transform, false);
                tag.rectTransform.Fill();
                Kit.Label(bossBar, part.Name, 16, Kit.Text, look: Kit.Look.Shadow).rectTransform.TopLeft(x + 60, 62, 160, 26);
                var label = Kit.Label(bossBar, "", 15, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Shadow);
                label.rectTransform.TopLeft(x + 60, 62, 200, 26);
                var bar = Bar(bossBar, x, 90, 264, 5, Ui.Hex("#E2735A"));
                bossParts.Add((part.Index, bar, label));
                x += 300;
            }
        }

        /// <summary>얇은 막대 (검은 길 · 옅은 테두리 · 흰 잔상 · 색 채움). 잔상 막대를 돌려준다.</summary>
        private static GhostBar Bar(Transform parent, float x, float y, float w, float h, Color color)
        {
            var track = Ui.Rect(parent, "Bar").gameObject.AddComponent<Image>();
            track.color = Color.black.WithAlpha(0.6f);
            track.raycastTarget = false;
            track.rectTransform.TopLeft(x, y, w, h);
            var edge = Ui.Rect(track.transform, "Edge").gameObject.AddComponent<Image>();
            edge.sprite = KitArt.Outline(Mathf.RoundToInt(w) + 2, Mathf.RoundToInt(h) + 2, 0.5f, 1);
            edge.color = Color.white.WithAlpha(0.25f);
            edge.raycastTarget = false;
            edge.rectTransform.Fill(inset: -1);
            var ghost = Ui.Rect(track.transform, "Ghost").gameObject.AddComponent<Image>();
            ghost.color = Color.white.WithAlpha(0.85f);
            ghost.raycastTarget = false;
            var fill = Ui.Rect(track.transform, "Fill").gameObject.AddComponent<Image>();
            fill.color = color;
            fill.raycastTarget = false;
            foreach (var r in new[] { ghost.rectTransform, fill.rectTransform })
            {
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
                r.offsetMin = r.offsetMax = Vector2.zero;
            }
            var bar = track.gameObject.AddComponent<GhostBar>();
            bar.Fill = fill.rectTransform;
            bar.Ghost = ghost.rectTransform;
            return bar;
        }

        private void RefreshBossBar()
        {
            if (bossBar == null || shownEnemies.Count != 1 || shownEnemyHp.Length != 1)
                return;
            var boss = shownEnemies[0];
            float ratio = Mathf.Clamp01(shownEnemyHp[0] / (float)boss.MaxHp);
            bossGhost.Set(ratio);
            bossPct.text = $"{Mathf.CeilToInt(ratio * 100)}%";
            foreach (var (part, bar, label) in bossParts)
            {
                var p = boss.Parts[part];
                int hp = shownPartHp[0][part];
                bar.Set(Mathf.Clamp01(hp / (float)p.MaxHp));
                label.text = hp <= 0 ? L.T("widget.destroyed") : $"{hp:N0} / {p.MaxHp:N0}";
            }
        }

        /// <summary>적 그림 하나를 놓는다. center는 그림(Shape)의 중심 위치 (적 구역 중심 기준).</summary>
        private void AddPiece(int enemyIndex, int partIndex, string name, Color color, string art, Color artTint, Vector2 center, float w, float h,
            bool flip = false, LabelSide side = LabelSide.Above, float tokensAt = 0.5f, Element? element = null)
        {
            var piece = PieceWidget.Build(enemyArea, name, color, art, artTint, w, h, () => OnPieceClicked(enemyIndex, partIndex), flip, side, tokensAt, element);
            if (partIndex < 0)
                piece.DestroyedText = L.T("widget.down");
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
                // 목업 ①: 왼쪽 위 파티 줄 (1.2배), 줄 사이 17
                widget.Root.TopLeft(26, 124 + i * (PartyWidget.Height + 17), PartyWidget.Width, PartyWidget.Height);
                party.Add(widget);
                // 아군 위의 숫자는 줄 오른쪽 바깥에서 떠오른다.
                var floatAt = Ui.Rect(widget.Root, "FloatAt");
                floatAt.At(1, 0.5f, 70, 0, 10, 10);
                partyFloatAt.Add(floatAt);

                // 신호: 줄 오른쪽 아래의 작은 띠 (하늘색 왼쪽 선 + 아이콘 + 글자). 아군이 낸 카드는 보이지 않고 신호만 보인다.
                var note = Ui.Rect(widget.Root, "Signal").gameObject.AddComponent<Image>();
                note.sprite = KitArt.Fade((0, 0.95f), (1, 0.55f));
                note.color = Ui.Hex("#122038");
                note.raycastTarget = false;
                note.rectTransform.BottomRight(0, 8, SignalNoteMaxWidth, SignalNoteHeight);
                var edge = Ui.Rect(note.transform, "Edge").gameObject.AddComponent<Image>();
                edge.color = Kit.Cyan;
                edge.raycastTarget = false;
                edge.rectTransform.anchorMin = Vector2.zero;
                edge.rectTransform.anchorMax = new Vector2(0, 1);
                edge.rectTransform.pivot = new Vector2(0, 0.5f);
                edge.rectTransform.offsetMin = Vector2.zero;
                edge.rectTransform.offsetMax = new Vector2(2, 0);
                var icon = Ui.Rect(note.transform, "Icon").gameObject.AddComponent<Image>();
                icon.rectTransform.At(0, 0.5f, 6 + 9, 0, 18, 18);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                var text = Kit.Label(note.transform, "", 15, Ui.Hex("#EAF8FF"), TextAlignmentOptions.MidlineLeft, look: Kit.Look.Plain);
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.enableAutoSizing = true;
                text.fontSizeMin = 11;
                text.fontSizeMax = 15;
                text.overflowMode = TextOverflowModes.Ellipsis;
                note.gameObject.SetActive(false);
                bubbles.Add(note.rectTransform);
                bubbleLabels.Add(text);
                bubbleIcons.Add(icon);
            }
        }

        private void BuildLog()
        {
            // 일지: 평소에는 시간 아래 오른쪽 정렬 한 줄 + 사라지는 실선, 누르면(Tab) 유리 판에 지난 줄이 펼쳐진다.
            journalCompact = Ui.Rect(battleLayer, "JournalTab");
            journalCompact.TopRight(36, 182, 420, 30);
            var hit = journalCompact.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            journalLast = Kit.Label(journalCompact, "", 16, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Shadow);
            journalLast.rectTransform.Fill();
            journalLast.overflowMode = TextOverflowModes.Ellipsis;
            Kit.Hairline(journalCompact, 0, 30, 420, 0.45f, toRight: false);
            var press = journalCompact.gameObject.AddComponent<KitPress>();
            press.Label = journalLast;
            press.Rest = Kit.Dim;
            press.Run = ToggleJournal;

            journalFull = Ui.Rect(battleLayer, "Journal");
            journalFull.TopRight(36, 222, 420, 340);
            var panel = Kit.Glass(journalFull, "Panel", 420, 340);
            panel.color = Ui.Hex("#0C1424").WithAlpha(0.9f);
            panel.rectTransform.Fill();
            Kit.Label(panel.transform, L.T("battle.journalFull"), 20, Kit.Cyan).rectTransform.TopLeft(18, 10, 300, 30);
            Kit.Hairline(panel.transform, 18, 44, 384, 0.4f);
            var page = Ui.Rect(panel.transform, "Page");
            page.Inset(18, 12, 14, 54);
            page.gameObject.AddComponent<RectMask2D>();
            logLabel = Kit.Label(page, "", 15, Kit.Text, TextAlignmentOptions.BottomLeft, look: Kit.Look.Plain);
            logLabel.textWrappingMode = TextWrappingModes.Normal;
            logLabel.rectTransform.Fill();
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
            // 손패 (카드 앞면은 그대로, 0.86배): 목업 ①의 아래 가운데에서 조금 왼쪽
            handArea = Ui.Rect(battleLayer, "Hand");
            handArea.At(0.5f, 0, -166, 252, 1200, 340);
            handArea.localScale = Vector3.one * HandScale;
            handGroup = handArea.gameObject.AddComponent<CanvasGroup>();

            // 손패 위 효과 설명: 카드에 마우스를 올리면 전문이 뜬다 (카드에는 숫자만 있으므로).
            var hintPlate = Kit.Fade(battleLayer, "HandHint", Kit.Night, (0, 0), (0.12f, 0.92f), (0.88f, 0.92f), (1, 0));
            hintPlate.rectTransform.At(0.5f, 0, -166, 578, 1000, 72);
            Kit.Fade(hintPlate.transform, "Top", Kit.Cyan, (0, 0), (0.2f, 0.6f), (0.8f, 0.6f), (1, 0)).rectTransform.TopLeft(0, 0, 1000, 1);
            handHint = Kit.Label(hintPlate.transform, "", 18, Kit.Text, TextAlignmentOptions.Center, look: Kit.Look.Plain);
            handHint.lineSpacing = 8;
            handHint.rectTransform.Fill();
            handHintGroup = hintPlate.gameObject.AddComponent<CanvasGroup>();
            handHintGroup.alpha = 0;

            var controls = Ui.Rect(battleLayer, "Controls").Fill();
            controlsGroup = controls.gameObject.AddComponent<CanvasGroup>();
            // 고르는 동안만 보이는 것 (코스트 · 신호 · 확정 · 패스): 공개 연출 중에는 통째로 숨긴다
            var actions = Ui.Rect(controls, "Actions").Fill();
            actionsGroup = actions.gameObject.AddComponent<CanvasGroup>();

            // 왼쪽 아래: 내 반신 + 이름 + 큰 HP (Cinzel, 초록 → 노랑 → 빨강)
            var me = session.Arthurs[Me];
            BuildCharacterHud(controls);
            var myName = Kit.Label(controls, $"{L.T("hero." + Ui.JobKey(me.Job))} · {CardText.JobName(me.Job)}", 18, Kit.Gold, look: Kit.Look.Shadow);
            myName.rectTransform.BottomLeft(30, 136, 280, 26);
            myHpLabel = Kit.Label(controls, "", 46, Kit.Hp, face: Kit.Face.Title);
            myHpLabel.rectTransform.BottomLeft(26, 74, 360, 58);
            var myBar = Ui.Rect(controls, "MyHp").gameObject.AddComponent<Image>();
            myBar.color = Kit.Edge.WithAlpha(0.18f);
            myBar.raycastTarget = false;
            myBar.rectTransform.BottomLeft(30, 66, 300, 6);
            myHpFill = Ui.Rect(myBar.transform, "Fill").gameObject.AddComponent<Image>();
            myHpFill.color = Kit.Hp;
            myHpFill.raycastTarget = false;
            myHpFill.rectTransform.anchorMin = Vector2.zero;
            myHpFill.rectTransform.anchorMax = Vector2.one;
            myHpFill.rectTransform.offsetMin = myHpFill.rectTransform.offsetMax = Vector2.zero;
            deckLabel = Kit.Label(controls, "", 15, Kit.Dim, look: Kit.Look.Shadow);
            deckLabel.textWrappingMode = TextWrappingModes.Normal;
            deckLabel.rectTransform.BottomLeft(300, 140, 90, 44);

            // 손패 위 왼쪽: COST + 마름모 보석 + 남은 / 전체
            Kit.Label(actions, "COST", 16, Kit.Dim, face: Kit.Face.Title, look: Kit.Look.Shadow, spacing: 20).rectTransform.TopLeft(422, 566, 100, 30);
            coinRow = Ui.Rect(actions, "Coins");
            coinRow.TopLeft(500, 566, 300, 30);
            costLabel = Kit.Label(actions, "", 24, Color.white, face: Kit.Face.Title);
            costLabel.rectTransform.TopLeft(522, 564, 300, 34);

            // 오른쪽 아래: 신호 (비스듬한 남색 띠 2×3) + 결정 (붉은 확정, 남색 패스)
            // 첫 전투 안내가 가리킬 자리 (신호 묶음)
            Ui.Rect(actions, "SignalArea").BottomRight(283, 92, 396, 186);
            signalHeader = Kit.Label(actions, "", 14, Kit.Dim, face: Kit.Face.Title, look: Kit.Look.Shadow, spacing: 30);
            signalHeader.rectTransform.BottomRight(283, 248, 396, 24);
            var signals = new[]
            {
                (SignalKind.Attack, L.T("signal.attack")), (SignalKind.NeedDefense, L.T("signal.defense")), (SignalKind.NeedHeal, L.T("signal.heal")),
                (SignalKind.Buff, L.T("signal.buff")), (SignalKind.FocusPart, L.T("signal.part")), (SignalKind.Chain, L.T("signal.chain")),
            };
            for (int i = 0; i < signals.Length; i++)
            {
                var kind = signals[i].Item1;
                var band = Ui.Rect(actions, "Signal").gameObject.AddComponent<Image>();
                band.sprite = KitArt.Chevron(194, 43, 14, (0, 0.92f), (1, 0.45f));
                band.color = Ui.Hex("#122038");
                band.rectTransform.BottomRight(283 + (1 - i % 2) * 202, 194 - (i / 2) * 51, 194, 43);
                Kit.Fade(band.transform, "Top", Kit.Edge, (0, 0.45f), (1, 0)).rectTransform.TopLeft(14, 0, 180, 1);
                var icon = Ui.Icon(band.transform, SignalIcon(kind), 24);
                if (icon != null)
                    icon.rectTransform.At(0, 0.5f, 38, 0, 24, 24);
                Kit.Label(band.transform, signals[i].Item2, 17, Kit.Text, look: Kit.Look.Plain).rectTransform.TopLeft(58, 0, 136, 43);
                var button = Ui.MakeButton(band, () => SendMySignal(kind), null, 1.02f, sound: false);
                var colors = button.colors;
                colors.highlightedColor = colors.selectedColor = new Color(1.6f, 1.9f, 2.2f, 1);
                colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);
                button.colors = colors;
                signalButtons.Add(button);
            }

            // 확정: 붉은 밀랍색 띠 (규칙 VIII), 패스: 남색 띠
            var go = Ui.Rect(actions, "Confirm").gameObject.AddComponent<Image>();
            go.sprite = KitArt.Chevron(264, 77, 28, (0, 0.9f), (1, 1));
            go.color = Kit.Wax;
            go.rectTransform.BottomRight(0, 154, 264, 77);
            Kit.Fade(go.transform, "Top", Color.white, (0, 0.6f), (1, 0.2f)).rectTransform.TopLeft(28, 0, 236, 1);
            confirmLabel = Kit.Label(go.transform, L.T("battle.confirm"), 34, Color.white, face: Kit.Face.Bold);
            confirmLabel.rectTransform.TopLeft(62, 0, 130, 77);
            Kit.Label(go.transform, "ENTER", 14, Color.white.WithAlpha(0.8f), TextAlignmentOptions.MidlineRight, Kit.Face.Title, Kit.Look.Plain, spacing: 24)
                .rectTransform.TopRight(30, 0, 100, 77);
            confirmButton = Ui.MakeButton(go, Confirm, null, 1.02f);
            var pass = Ui.Rect(actions, "Pass").gameObject.AddComponent<Image>();
            pass.sprite = KitArt.Chevron(180, 50, 18, (0, 0.95f), (1, 0.95f));
            pass.color = Ui.Hex("#122038");
            pass.rectTransform.BottomRight(0, 94, 180, 50);
            Kit.Label(pass.transform, L.T("battle.pass"), 19, Kit.Text, TextAlignmentOptions.Center, look: Kit.Look.Plain).rectTransform.TopLeft(18, 0, 162, 50);
            passButton = Ui.MakeButton(pass, Pass, null, 1.02f);

            // 맨 아래 키 안내줄 (누를 수도 있다). 실제 키는 HandleKeys가 받는다.
            Kit.KeyActions(controls, null,
                new Kit.KeyAction { Cap = "1~5", Label = L.T("battle.key.cards") },
                new Kit.KeyAction { Cap = "Q" },
                new Kit.KeyAction { Cap = "E", Label = L.T("battle.key.target"), Run = () => CycleTarget(1) },
                new Kit.KeyAction { Cap = "Tab", Label = L.T("battle.key.journal"), Run = ToggleJournal },
                new Kit.KeyAction { Cap = "H", Label = L.T("battle.key.rules"), Run = ToggleRules },
                new Kit.KeyAction { Cap = "Esc", Label = L.T("battle.key.menu"), Run = OpenPause },
                new Kit.KeyAction { Cap = "Enter", Label = L.T("battle.confirm"), Primary = true, Run = Confirm });
        }

        private const float HandScale = 0.86f;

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
            DreamTurnArrange();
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
                    aiHeed[i] = null;
                    aiSubmitAt[i] = UnityEngine.Random.Range(1.5f, 6f);
                    aiSignalAt[i] = UnityEngine.Random.value < 0.7f ? UnityEngine.Random.Range(0.6f, aiSubmitAt[i] - 0.3f) : -1;
                }
            }

            FixTargets();
            foreach (var bubble in bubbles)
                bubble.gameObject.SetActive(false);

            Log(L.F("battle.turnLog", session.Turn, session.Cost));
            SetPhase(L.T("battle.phase.plan"), false);
            SyncShown();
            RebuildIntents();
            RebuildHand();
            RefreshView();
            StartCoroutine(FadeGroup(handGroup, 1, 0.25f));
            StartCoroutine(FadeGroup(controlsGroup, 1, 0.25f));
            StartCoroutine(FadeGroup(actionsGroup, 1, 0.25f));
            handGroup.interactable = controlsGroup.interactable = true;
            handGroup.blocksRaycasts = true;
            StartCoroutine(Banner(L.F("battle.turnBanner", session.Turn), Kit.Gold, 0.45f, L.F("battle.costSub", session.Cost), small: true));
            // 첫 전투 안내(개막 체인): 손패·동료 칸이 다 선 뒤, 그 속성을 쥔 동료가 바로 체인 신호를 보낸다 (안내 1f가 가리킬 수 있게)
            if (coop == null && session.Turn == 1 && session.OpeningChainElement.HasValue)
            {
                int ally = Enumerable.Range(0, session.Arthurs.Count).FirstOrDefault(i => i != Me && session.Arthurs[i].IsAlive
                    && session.Arthurs[i].Hand.Any(c => c.Card.Element == session.OpeningChainElement.Value));
                if (ally != Me)
                {
                    aiSignalAt[ally] = -1;
                    Signal(ally, SignalKind.Chain, session.OpeningChainElement.Value);
                }
            }
            DreamTurnSignal();
            TutorialOnTurn(session.Turn);
        }

        private void Update()
        {
            // 멈춤 안전망 (예외 연속 · 연출 멈춤 · 요원 키 Ctrl+Shift+R)
            if (TickSafetyNet())
                return;
            TickFestivalIdle();
            PlayTimeTick();
            PulseTelegraphs();
            TickSteam();
            TickCoop();
            PumpPlaza();
            SyncPlazaIdentity();
            UpdateLobby();
            // 보스 연출(꿈) 동안은 시계 · 일시정지 · 안내 키를 멈춘다. 넘기기는 연출이 직접 받는다
            if (bossEventHold)
                return;
            // 안내 말풍선이 떠 있으면 키보드로 넘긴다: E · Enter · Space · 패드 A 다음, Esc 안내 건너뛰기 (일시정지 대신)
            if (tutorialHold && tutorialBox != null && !settingsOpen && TutorialKeys())
                return;
            // 전투 규칙 창 (H): 여닫기, 열려 있는 동안 혼자면 시간도 멈춘다
            if (session != null && !settingsOpen && !introHold && !tutorialHold && RulesKeys())
                return;
            if (session != null && !settingsOpen && !introHold && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                OpenPause();
            if (session == null || resolving || introHold || session.Phase != BattlePhase.Planning || settingsOpen)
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
                        session.Submit(i, BattleAI.ChoosePlays(session, i, aiHeed[i]));
                        RefreshView();
                    }
                }
            }

            timerFill.fillAmount = clockRunning ? Mathf.Clamp01(timeLeft / PlanSeconds) : 1f;
            timerFill.color = clockRunning && timeLeft < 5 ? Ui.Hex("#F07A6A") : Kit.Cyan;
            timerLabel.text = clockRunning ? Mathf.CeilToInt(Mathf.Max(timeLeft, 0)).ToString() : "…";
            timerLabel.color = clockRunning && timeLeft < 5 ? Ui.Hex("#FFB4A8") : Color.white;

            if (rulesPanel == null)
            {
                HandleKeys();
                HandleGamepad();
            }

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
            if (keyboard.qKey.wasPressedThisFrame)
                CycleTarget(-1);
            if (keyboard.eKey.wasPressedThisFrame)
                CycleTarget(1);
            if (keyboard.tabKey.wasPressedThisFrame)
                ToggleJournal();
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
                        session.Submit(i, BattleAI.ChoosePlays(session, i, aiHeed[i]));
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
            SetPhase(L.T("battle.phase.reveal"), false);
            ShowWarning(null);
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

        /// <summary>
        /// 카드를 끌어다 놓았을 때: 적 위에 놓으면 그 적을 노리고 카드를 고른다. 손패 위쪽(전장)에 놓으면 고른다.
        /// 고른 카드를 손패 쪽으로 도로 끌어내리면 뺀다. 그 밖엔 제자리로.
        /// </summary>
        private void OnCardDropped(int instanceId, Vector2 screen)
        {
            if (MyTurnLocked)
            {
                RebuildHand();
                return;
            }
            var canvas = handArea.GetComponentInParent<Canvas>();
            var cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            bool selected = picked.Contains(instanceId);
            foreach (var pair in pieces)
            {
                var shape = pair.Value.Shape;
                if (shape != null && shape.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(shape, screen, cam))
                {
                    OnPieceClicked(pair.Key.enemy, pair.Key.part);
                    if (!selected)
                        ToggleCard(instanceId);
                    else
                        RebuildHand();
                    Sound.Play("sfx_card_play", "sfx_button", 0.6f);
                    return;
                }
            }
            // 손패 영역의 위쪽 가장자리보다 위면 「낸다」, 아래면 「도로 넣는다」
            var corners = new Vector3[4];
            handArea.GetWorldCorners(corners);
            float handTop = RectTransformUtility.WorldToScreenPoint(cam, corners[1]).y;
            float handMid = RectTransformUtility.WorldToScreenPoint(cam, (corners[0] + corners[1]) * 0.5f).y;
            if (screen.y > handTop - 40 && !selected)
            {
                ToggleCard(instanceId);
                Sound.Play("sfx_card_play", "sfx_button", 0.6f);
                return;
            }
            if (screen.y < handMid && selected)
            {
                ToggleCard(instanceId);
                return;
            }
            RebuildHand();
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
                // 공개가 빨리 끝나 손패를 다시 짓는 사이에 카드가 이미 사라졌을 수 있다 (한 장씩 0.05초 간격으로 보내므로)
                if (lift == null)
                    continue;
                lift.enabled = false;
                var rect = (RectTransform)lift.transform;
                var start = rect.anchoredPosition;
                var group = lift.gameObject.AddComponent<CanvasGroup>();
                StartCoroutine(Tween(0.32f, t =>
                {
                    // 공개가 빨리 끝나 손패를 다시 짓는 사이에 카드가 사라졌을 수 있다
                    if (rect == null || group == null)
                        return;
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
            var cards = BattleAI.ChoosePlays(session, index, aiHeed[index]).Select(p => arthur.FindInHand(p.InstanceId).Card).ToList();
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
            Log($"<color=#7A6A50>{session.Arthurs[index].Name} › {text}</color>");

            ShowSignalNote(index, text, Art.Get(SignalIcon(kind)));
            Sound.Play("sfx_memo", "sfx_button", 0.6f);
            RefreshView();
            AlliesHear(signal);
        }

        private const float SignalNoteMaxWidth = 168, SignalNoteHeight = 26;

        /// <summary>
        /// 파티 줄 오른쪽 아래 신호 띠: 하늘색 선 · 아이콘 · 글자. 띠는 글자 길이에 맞춰 오른쪽에서 왼쪽으로 늘고(HP 숫자를 덮지 않게 최대 폭까지),
        /// 넘치면 글자가 작아진다. 신호와 대답(BattleScreen.Heed)이 같이 쓴다.
        /// </summary>
        private void ShowSignalNote(int index, string text, Sprite icon)
        {
            var note = bubbles[index];
            var label = bubbleLabels[index];
            bubbleIcons[index].sprite = icon;
            bubbleIcons[index].enabled = icon != null;
            float left = icon != null ? 30 : 12, right = 10;
            label.text = text;
            label.fontSize = 15;
            float width = Mathf.Min(SignalNoteMaxWidth, left + label.GetPreferredValues(text, 999, SignalNoteHeight).x + right);
            note.BottomRight(0, 8, width, SignalNoteHeight);
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0, 0.5f);
            rect.offsetMin = new Vector2(left, 0);
            rect.offsetMax = new Vector2(-right, 0);
            note.gameObject.SetActive(true);
            StartCoroutine(Pop(note));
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
            shownEnemies = session.Enemies.ToList();
            shownWave = session.Wave;
            shownPartHp = session.Enemies.Select(e => e.Parts.Select(p => p.Hp).ToArray()).ToArray();
        }

        private void RefreshView()
        {
            // 첫 턴 전(등장 연출 중)엔 보이는 HP가 아직 없다. 그 사이 파티 · 적을 눌러도 그냥 넘긴다 (몽키 테스트에서 찾음)
            if (session == null || shownArthurHp == null || shownEnemyHp == null || shownPartHp == null
                || shownArthurHp.Length < party.Count)
                return;
            bool planning = session.Phase == BattlePhase.Planning && !resolving;
            for (int i = 0; i < party.Count; i++)
                party[i].Refresh(session.Arthurs[i], shownArthurHp[i], Ready(i), planning, i == allyTarget && allyTarget != Me);

            foreach (var pair in pieces)
            {
                // 무리가 바뀌는 사이(전 무리의 그림이 아직 남아 있을 때)에는 지금 무리에 없는 적을 건너뛴다
                if (pair.Key.enemy >= shownEnemies.Count || pair.Key.enemy >= shownEnemyHp.Length)
                    continue;
                var enemy = shownEnemies[pair.Key.enemy];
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

            turnLabel.text = session.Turn.ToString();
            if (waveLabel != null)
            {
                var region = QuestCatalog.RegionOf(CurrentQuest);
                string place = region != null ? region.Name : L.T("result.kind." + CurrentQuest.Kind.ToString().ToLowerInvariant());
                waveLabel.text = session.WaveCount > 1 ? $"{place}  ·  WAVE {shownWave} / {session.WaveCount}" : place;
            }
            int remaining = session.Cost - PickedCost;
            RebuildCoins(remaining, session.Cost);
            var me = session.Arthurs[Me];
            deckLabel.text = L.F("battle.deckCount", me.DrawPileCount, me.DiscardCount).Replace(" · ", "\n");
            float myRatio = Mathf.Clamp01(shownArthurHp[Me] / (float)me.MaxHp);
            var myColor = myRatio > 0.5f ? Kit.Hp : myRatio > 0.25f ? Ui.Hex("#E9D27A") : Ui.Hex("#F3A79C");
            myHpLabel.text = $"{shownArthurHp[Me]:N0} <size=40%><color=#C9EEC2>/ {me.MaxHp:N0}</color></size>";
            myHpLabel.color = myColor;
            myHpFill.color = myColor;
            myHpFill.rectTransform.anchorMax = new Vector2(myRatio, 1);
            RefreshBossBar();
            RefreshCharacterHud();
            RefreshElementWheel();
            int signalsLeft = BattleRules.SignalsPerTurn - session.Signals.Count(s => s.ArthurIndex == Me);
            signalHeader.text = $"SIGNAL  <color=#9FE1F7>{L.F("battle.signalsLeft", signalsLeft)}</color>";

            bool locked = MyTurnLocked;
            confirmButton.interactable = !locked;
            passButton.interactable = !locked;
            foreach (var button in signalButtons)
                button.interactable = planning && me.IsAlive && signalsLeft > 0;
            confirmLabel.text = !me.IsAlive ? L.T("battle.down")
                : session.HasSubmitted(Me) && planning ? L.T("battle.wait")
                : L.T("battle.confirm");
        }

        /// <summary>코스트: 마름모 보석 (남은 만큼 하늘색으로 차고, 고른 카드에 쓴 만큼은 테두리만) + 남은 / 전체.</summary>
        private void RebuildCoins(int remaining, int cost)
        {
            Ui.Clear(coinRow);
            float step = cost > 7 ? 26 : 34;
            for (int i = 0; i < cost; i++)
            {
                bool on = i >= cost - remaining;
                var gem = Kit.Diamond(coinRow, "Gem", on ? Ui.Hex("#BFEFFF") : Kit.Cyan.WithAlpha(0.9f), 19);
                gem.rectTransform.anchorMin = gem.rectTransform.anchorMax = new Vector2(0, 0.5f);
                gem.rectTransform.anchoredPosition = new Vector2(12 + i * step, 0);
                if (!on)
                {
                    var hole = Kit.Diamond(gem.transform, "Hole", Kit.Night, 14);
                    hole.rectTransform.localEulerAngles = Vector3.zero;
                }
                else
                {
                    var glow = Ui.Rect(gem.transform, "Glow").gameObject.AddComponent<Image>();
                    glow.sprite = KitArt.Glow;
                    glow.color = Kit.Cyan.WithAlpha(0.6f);
                    glow.raycastTarget = false;
                    glow.rectTransform.At(0.5f, 0.5f, 0, 0, 40, 40);
                    glow.transform.SetAsFirstSibling();
                }
            }
            costLabel.text = $"{remaining} / {cost}";
            costLabel.rectTransform.TopLeft(500 + 12 + cost * step + 4, 564, 200, 34);
        }

        /// <summary>적이 이번 턴에 할 행동을 부위 위에 꼬리표로 꽂는다. 전체 공격과 강화는 봉랍 테두리에 부위 발밑이 빛난다.</summary>
        private void RebuildIntents()
        {
            EnemyAction warning = null;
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
                    if (action.TargetsAll && warning == null)
                        warning = action;
                }
            }
            ShowWarning(warning);
        }

        /// <summary>
        /// 전체 공격 경고 띠 (목업 ③): 위 가운데 붉은 띠에 「! THIS TURN · 기술 이름 · 전체 공격 위력」.
        /// 붉은색은 결정 버튼과 같은 계열이지만 띠 모양이 달라 헷갈리지 않는다. null이면 숨긴다.
        /// </summary>
        private void ShowWarning(EnemyAction action)
        {
            if (warnBand == null)
            {
                warnBand = Ui.Rect(battleLayer, "Warning");
                warnBand.At(0.5f, 1, 0, -210, 1100, 50);
                var band = warnBand.gameObject.AddComponent<Image>();
                band.sprite = KitArt.Fade((0, 0), (0.18f, 0.94f), (0.82f, 0.94f), (1, 0));
                band.color = Ui.Hex("#A01E1A");
                band.raycastTarget = false;
                foreach (float y in new[] { 0f, 49f })
                    Kit.Fade(warnBand, "Line", Ui.Hex("#FFBEAA"), (0, 0), (0.2f, 0.7f), (0.8f, 0.7f), (1, 0)).rectTransform.TopLeft(0, y, 1100, 1);
                var bang = Kit.Diamond(warnBand, "Bang", Color.white, 22);
                bang.rectTransform.At(0.5f, 0.5f, -330, 0, 26, 26);
                Kit.Label(bang.transform, "!", 20, Ui.Hex("#A01E1A"), TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain).rectTransform.localEulerAngles = new Vector3(0, 0, -45);
                warnLabel = Kit.Label(warnBand, "", 22, Color.white, TextAlignmentOptions.Center);
                warnLabel.rectTransform.Fill();
                warnLabel.rectTransform.offsetMin = new Vector2(40, 0);
            }
            // 보스 막대가 있으면 그 아래, 없으면 적 이름 위
            warnBand.anchoredPosition = new Vector2(0, bossBar != null ? -272 : -210);
            warnBand.gameObject.SetActive(action != null);
            if (action != null)
                warnLabel.text = $"<size=60%>THIS TURN</size>   {action.Name} · {L.T("battle.warn.all")}  <color=#FFD2A8><b>{action.Power:N0}</b></color>";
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

        private const float FanTilt = 5f, FanDrop = 8f, FanRaise = 26f;

        /// <summary>
        /// 손패 i번째 카드의 자리 (카드 아래 가운데 기준)와 기울기. 가운데에서 멀수록 더 기울고 둥글게 처진다.
        /// </summary>
        private static (Vector2 position, float rotation) FanSlot(int i, int count, float spacing)
        {
            float offset = i - (count - 1) / 2f;
            return (new Vector2(offset * spacing, -CardWidget.Height / 2 + FanRaise - offset * offset * FanDrop), -offset * FanTilt);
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
            // 카드가 많으면 간격을 좁혀 손패가 오른쪽 신호 · 확정 판 밑으로 들어가 가려지지 않게.
            // 부채꼴은 바깥 카드 윗모서리가 기운 만큼 더 벌어지므로 그 몫을 빼고 920 안에
            float spacing = hand.Count > 1 ? Mathf.Min(168f, (920f - CardWidget.Width) / (hand.Count - 1)) : 168f;
            handTargetElement = HandTargetElement();
            handTargetDrawn = true;
            handSpacing = spacing;

            for (int i = 0; i < hand.Count; i++)
            {
                var card = hand[i];
                int id = card.InstanceId;
                int order = picked.IndexOf(id);
                bool selected = order >= 0;
                bool usable = !locked && card.Card.Cost <= budget;
                var rect = CardWidget.Build(handArea, card, me.Job, selected, usable, () => ToggleCard(id));
                rect.name = "HandCard" + i;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                // 아래 가운데를 축으로 돌려야 위쪽이 벌어지며 부채꼴이 된다 (가운데 축이면 카드가 제자리에서 돌기만 해 한데 뭉쳐 보였다)
                rect.pivot = new Vector2(0.5f, 0f);

                var (position, rotation) = FanSlot(i, hand.Count, spacing);
                // 고른 카드는 기운 방향 그대로 위로 빠진다 (예전엔 똑바로 서서 이웃 카드를 덮었다)
                if (selected)
                    position += (Vector2)(Quaternion.Euler(0, 0, rotation) * new Vector2(0, 58));
                var lift = rect.gameObject.AddComponent<HoverLift>();
                lift.Place(position, rotation, i, selected);
                if (!locked)
                    lift.Dropped = screen => OnCardDropped(id, screen);
                string description = CardHint(card);
                lift.RightClicked = () => ShowCardDetail(card);
                lift.Hovered = on =>
                {
                    if (handHint == null || (on && resolving))
                        return;
                    if (on)
                        handHint.text = description;
                    handHintGroup.alpha = on ? 1 : 0;
                };

                if (selected)
                {
                    // 고른 카드: 하늘빛 후광 + 흰 테두리, 위 가운데 하늘색 순서 마름모 (규칙 VIII)
                    var halo = Ui.Rect(rect, "Halo").gameObject.AddComponent<Image>();
                    halo.sprite = KitArt.Glow;
                    halo.color = Kit.Cyan.WithAlpha(0.85f);
                    halo.raycastTarget = false;
                    halo.rectTransform.Fill();
                    halo.rectTransform.offsetMin = new Vector2(-70, -70);
                    halo.rectTransform.offsetMax = new Vector2(70, 70);
                    halo.transform.SetAsFirstSibling();
                    var ring = Ui.Rect(rect, "Ring").gameObject.AddComponent<Image>();
                    ring.sprite = KitArt.Outline((int)CardWidget.Width + 8, (int)CardWidget.Height + 8, 14, 3);
                    ring.color = Ui.Hex("#DFF6FF");
                    ring.raycastTarget = false;
                    ring.rectTransform.Fill();
                    ring.rectTransform.offsetMin = new Vector2(-4, -4);
                    ring.rectTransform.offsetMax = new Vector2(4, 4);
                    var badge = Ui.Rect(rect, "Order");
                    badge.At(0.5f, 1, 0, 6, 44, 44);
                    var glow = Ui.Rect(badge, "Glow").gameObject.AddComponent<Image>();
                    glow.sprite = KitArt.Glow;
                    glow.color = Kit.Cyan.WithAlpha(0.9f);
                    glow.raycastTarget = false;
                    glow.rectTransform.At(0.5f, 0.5f, 0, 0, 90, 90);
                    Kit.Diamond(badge, "Edge", Color.white, 32);
                    var gem = Kit.Diamond(badge, "Gem", Ui.Hex("#7CC4E2"), 28);
                    Kit.Label(badge, (order + 1).ToString(), 22, Ui.Hex("#0F2638"), TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain).rectTransform.Fill();
                }
                // 지금 노리는 적에게 이 카드가 2배(약점)인지 반감인지: 카드 위쪽 한가운데 알약
                var category = card.Card.Category;
                if (handTargetElement.HasValue && (category == SkillCategory.Physical || category == SkillCategory.Magic))
                {
                    double multiplier = ElementChart.Multiplier(card.Card.Element, handTargetElement.Value);
                    if (multiplier != 1.0)
                    {
                        bool good = multiplier > 1;
                        var pill = Ui.Rect(rect, "Affinity").gameObject.AddComponent<Image>();
                        pill.sprite = KitArt.Draw("hexpill", 128, 100, pen => pen.Fill(1f, 8, 0, 92, 0, 100, 50, 92, 100, 8, 100, 0, 50));
                        pill.color = good ? Kit.Gold : Ui.Hex("#3A4250");
                        pill.raycastTarget = false;
                        pill.rectTransform.At(0.5f, 1, 0, -62, good ? 118 : 96, 32);
                        var text = Kit.Label(pill.transform, good ? L.T("battle.weak.cardStrong") : L.T("battle.weak.cardResist"), good ? 19 : 17,
                            good ? Ui.Hex("#2A1A06") : Ui.Hex("#C9D2DE"), TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain);
                        text.rectTransform.Fill();
                        if (good)
                        {
                            var shine = Ui.Rect(pill.transform, "Glow").gameObject.AddComponent<Image>();
                            shine.sprite = KitArt.Glow;
                            shine.color = Kit.Gold.WithAlpha(0.5f);
                            shine.raycastTarget = false;
                            shine.rectTransform.At(0.5f, 0.5f, 0, 0, 200, 90);
                            shine.transform.SetAsFirstSibling();
                        }
                    }
                }
                var key = Kit.Label(rect, (i + 1).ToString(), 18, Kit.Dim, TextAlignmentOptions.Bottom, Kit.Face.Title, Kit.Look.Shadow);
                key.rectTransform.Fill();
                key.rectTransform.offsetMin = new Vector2(0, -30);
            }

            // 고른 카드는 이웃 카드에 가려지지 않게 맨 위로 (나머지는 원래 순서)
            HoverLift.Reorder(handArea);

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
            // 숨긴 손패가 마우스를 받으면 공개 중에 카드 설명 띠가 적 위로 떴다
            handGroup.blocksRaycasts = false;
            StartCoroutine(FadeGroup(handGroup, 0, 0.2f));
            StartCoroutine(FadeGroup(actionsGroup, 0, 0.2f));
            telegraphed.Clear();
            RefreshView();

            var played = events.Where(e => e.Type == BattleEventType.CardPlayed).ToList();
            var slots = new List<RectTransform>();
            RectTransform row = null;
            if (played.Count > 0)
            {
                row = Ui.Rect(fxLayer, "Reveal");
                // 카드는 겹치지 않게 늘 같은 간격. 많으면 줄 전체를 줄이고, 왼쪽 아래 내 초상(x 400까지)을 비켜 오른쪽으로 민다
                float spacing = RevealWidth + 14;
                float natural = played.Count * spacing - 14;
                float fit = Mathf.Min(1f, RevealRowMax / natural);
                row.At(0.5f, 0, Mathf.Max(-150f, -560f + natural * fit / 2 + 16), 200, 10, 10);
                row.localScale = Vector3.one * fit;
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

                // 처리 순서 줄: 같은 갈래(지원 · 방어 · 치유 · 방해 · 공격)가 이어지는 칸 위에 영문 이름과 실선
                revealGroups.Clear();
                for (int i = 0; i < played.Count;)
                {
                    string group = GroupName(played[i].CardId);
                    int j = i;
                    while (j + 1 < played.Count && GroupName(played[j + 1].CardId) == group)
                        j++;
                    float left = (i - mid) * spacing - RevealWidth / 2, right = (j - mid) * spacing + RevealWidth / 2;
                    var label = Kit.Label(row, group, 14, Kit.Dim, TextAlignmentOptions.BottomLeft, Kit.Face.Title, Kit.Look.Shadow, spacing: 30);
                    label.rectTransform.At(0.5f, 0.5f, (left + right) / 2, RevealHeight / 2 + 88, right - left, 24);
                    var line = Kit.Fade(row, "GroupLine", Color.white, (0, 0.35f), (1, 0.35f));
                    line.rectTransform.At(0.5f, 0.5f, (left + right) / 2, RevealHeight / 2 + 74, right - left, 1);
                    for (int k = i; k <= j; k++)
                        revealGroups[k] = (label, line);
                    i = j + 1;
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

                // 체인: 같은 속성 카드가 불빛 테두리로 이어지고, 왼쪽에 「n CHAIN ×1.x」와 체인에 든 사람 얼굴 (목업 ②)
                int chainRow = 0;
                var lanes = new List<(int lane, int from, int to)>();
                foreach (var chain in events.Where(e => e.Type == BattleEventType.Chain))
                {
                    Sound.Play("sfx_chain");
                    var linked = Enumerable.Range(0, played.Count).Where(i => played[i].Element == chain.Element).ToList();
                    // 체인마다 높이가 다른 줄 하나: 든 카드에만 고리 (예전엔 고리가 카드 아래를 한 줄로 이어 체인이 아닌 카드까지 묶여 보였다)
                    // 줄 높이: 이미 그은 줄과 칸이 겹치지 않으면 가장 낮은 줄을 쓴다 (겹칠 때만 한 칸 위로)
                    int from = linked[0], to = linked[linked.Count - 1], lane = 0;
                    while (lanes.Any(l => l.lane == lane && l.from <= to && from <= l.to))
                        lane++;
                    lanes.Add((lane, from, to));
                    StartCoroutine(ChainLane(row, slots, linked, chain.Element, lane));
                    foreach (int i in linked)
                    {
                        ChainGlow(slots[i], chain.Element);
                        yield return new WaitForSeconds(0.1f);
                    }
                    bestChainThisBattle = Mathf.Max(bestChainThisBattle, chain.Chain);
                    Log(L.F("battle.chainLog", CardText.ElementName(chain.Element), chain.Chain, BattleRules.ChainMultiplier(chain.Chain)));
                    var members = played.Where(p => p.Element == chain.Element).Select(p => p.ActorIndex).Distinct().ToList();
                    chainBoxes.Add(ChainBox(chain.Element, chain.Chain, members, chainRow++));
                    yield return new WaitForSeconds(0.55f);
                    // 넷이 한 속성으로 이었다: 넷의 얼굴이 차례로 들어오는 컷인
                    if (chain.Chain >= BattleRules.MaxArthurs && members.Count >= BattleRules.MaxArthurs)
                        yield return FullChainCutIn(chain.Element, members);
                }
            }

            int current = -1;
            var homes = slots.Select(slotRect => slotRect.anchoredPosition).ToList();
            foreach (var e in events)
            {
                if (row != null && IsAfterPlayerPhase(e.Type))
                {
                    currentSlot = null;
                    SetPhase(L.T("battle.phase.enemy"), true);
                    foreach (var box in chainBoxes)
                        StartCoroutine(FadeOutAndDestroy(box));
                    chainBoxes.Clear();
                    yield return FadeOutAndDestroy(row);
                    row = null;
                }

                if (e.Type == BattleEventType.CardPlayed)
                {
                    if (current >= 0 && !played[current].Fizzled)
                    {
                        // 끝난 카드는 흐려지며 제자리 · 제 크기로 (커진 채 남으면 옆 카드를 덮었다)
                        var done = slots[current];
                        var doneHome = homes[current];
                        done.GetComponent<CanvasGroup>().alpha = 0.4f;
                        var from = done.anchoredPosition;
                        float fromScale = done.localScale.x;
                        StartCoroutine(Tween(0.15f, t =>
                        {
                            if (done == null)
                                return;
                            done.localScale = Vector3.one * Mathf.Lerp(fromScale, 1f, t);
                            done.anchoredPosition = Vector2.Lerp(from, doneHome, t);
                        }));
                    }
                    current++;
                    if (e.Fizzled)
                    {
                        // 앞 카드로 적이 다 쓰러졌다: 효과 없이 흐려진다 (체인 수에는 들어 있다)
                        slots[current].GetComponent<CanvasGroup>().alpha = 0.4f;
                        Log(e.Message);
                        yield return new WaitForSeconds(0.08f);
                        continue;
                    }
                    // 지금 처리하는 갈래 이름은 하늘색
                    foreach (var pair in revealGroups)
                    {
                        bool now = pair.Key == current;
                        if (pair.Value.label != null)
                            pair.Value.label.color = now ? Kit.Cyan : Kit.Dim;
                        if (pair.Value.line != null)
                            pair.Value.line.color = now ? Kit.Cyan : Color.white;
                    }
                    var slot = slots[current];
                    currentSlot = slot;
                    slot.SetAsLastSibling();
                    var home = homes[current];
                    StartCoroutine(Tween(0.15f, t =>
                    {
                        if (slot == null)
                            return;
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
            foreach (var box in chainBoxes)
                StartCoroutine(FadeOutAndDestroy(box));
            chainBoxes.Clear();

            SyncShown();
            RefreshView();
            yield return new WaitForSeconds(0.3f);
            Time.timeScale = 1f;

            // 꿈: 3턴의 브레스까지 (또는 전투가 끝나면) 하얗게 끊기고 깨어난다
            if (DreamActive && (session.Phase == BattlePhase.Ended || session.Turn >= DreamTurns))
            {
                StartCoroutine(WakeFromDream());
                yield break;
            }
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

        private readonly Dictionary<int, (TextMeshProUGUI label, Image line)> revealGroups = new Dictionary<int, (TextMeshProUGUI, Image)>();
        private readonly List<RectTransform> chainBoxes = new List<RectTransform>();

        /// <summary>처리 순서 갈래의 영문 이름 (BattleRules.ResolvePriority 순서: 지원 → 방어 → 치유 → 방해 → 공격).</summary>
        private static string GroupName(int cardId)
        {
            switch (CardCatalog.Get(cardId).Category)
            {
                case SkillCategory.Support: return "SUPPORT";
                case SkillCategory.Defense: return "DEFENSE";
                case SkillCategory.Heal: return "HEAL";
                case SkillCategory.Hinder: return "HINDER";
                default: return "ATTACK";
            }
        }

        /// <summary>체인에 든 공개 카드: 속성 색 후광이 카드 뒤에 켜진다.</summary>
        private void ChainGlow(RectTransform slot, Element element)
        {
            var glow = Ui.Rect(slot, "ChainGlow").gameObject.AddComponent<Image>();
            glow.sprite = KitArt.Glow;
            glow.color = Color.Lerp(Ui.ElementColor(element), Color.white, 0.25f).WithAlpha(0.9f);
            glow.raycastTarget = false;
            glow.rectTransform.Fill();
            glow.rectTransform.offsetMin = new Vector2(-60, -60);
            glow.rectTransform.offsetMax = new Vector2(60, 60);
            glow.transform.SetAsFirstSibling();
            StartCoroutine(Pop(slot));
        }

        /// <summary>
        /// 왼쪽 체인 표시 (목업 ②): 속성 아이콘 · 「n CHAIN」 기울임 · 주황 「×1.4」, 아래에 네 사람 마름모 얼굴 (체인에 든 사람만 밝게).
        /// 여러 속성이 동시에 터지면 아래로 쌓는다.
        /// </summary>
        private RectTransform ChainBox(Element element, int chain, List<int> members, int index)
        {
            var box = Ui.Rect(fxLayer, "ChainBox");
            // 첫 체인은 왼쪽 (목업 ②). 같은 턴에 더 터지면 오른쪽 가장자리에 (공개 중엔 신호 · 확정 판이 비어 있다).
            // 예전엔 둘째 상자를 첫 상자 바로 옆에 붙여, 첫 상자의 배율과 둘째의 속성 아이콘이 맞붙고 얼굴 줄이 공개 줄의 갈래 이름에 닿았다.
            const float boxW = 470;
            float boxX = index == 0 ? 36 : 1920 - 36 - boxW;
            float boxY = index <= 1 ? 548 : 548 - 150 * (index - 1);
            box.TopLeft(boxX, boxY, boxW, 140);
            var icon = Ui.Icon(box, $"Icons/icon_element_{Ui.ElementKey(element)}", 56);
            if (icon != null)
                icon.rectTransform.TopLeft(0, 8, 56, 56);
            var title = Kit.Label(box, $"{chain} CHAIN", 70, Color.white, face: Kit.Face.Title, look: Kit.Look.Glow);
            title.fontStyle = FontStyles.Italic;
            title.rectTransform.TopLeft(66, -6, 420, 84);
            // 배율은 들판 위에서도 읽히게 크고 빛나게
            Kit.Label(box, $"×{BattleRules.ChainMultiplier(chain):0.0}", 38, Ui.Hex("#FFB547"), face: Kit.Face.Title, look: Kit.Look.Shadow)
                .rectTransform.TopLeft(66 + Kit.Width(title) + 12, 18, 140, 52);
            for (int i = 0; i < session.Arthurs.Count; i++)
            {
                bool inChain = members.Contains(i);
                var face = Kit.DiamondPortrait(box, Art.Get($"Characters/arthur_bust_{Ui.JobKey(session.Arthurs[i].Job)}"), 34, inChain);
                face.TopLeft(8 + i * 56, 92, 34, 34);
                face.gameObject.AddComponent<CanvasGroup>().alpha = inChain ? 1f : 0.35f;
            }
            StartCoroutine(Pop(box));
            return box;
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
                        if (e.ActorSide == BattleSide.Ally && e.ActorIndex >= 0 && e.ActorIndex < arthurDamage.Length)
                            arthurDamage[e.ActorIndex] += e.Value;
                        var piece = PieceFor(e.TargetIndex, e.PartIndex);
                        if (e.PartIndex >= 0)
                            shownPartHp[e.TargetIndex][e.PartIndex] = Mathf.Max(0, shownPartHp[e.TargetIndex][e.PartIndex] - e.Value);
                        // 무기 궤적(베기 · 찌르기 · 강타 …) → 맞는 순간 속성 터짐, 파편, 붉게 물들며 밀려남. 치명타는 잠깐 멈춘다.
                        // 구슬 투사체는 핵 · 카드 없는 피해에만 (나머지는 궤적이 적 위에서 바로 돈다)
                        var elementColor = Ui.ElementColor(e.Element);
                        var hitCard = e.CardId > 0 ? CardCatalog.Get(e.CardId) : null;
                        var style = HitStyles.Of(hitCard);
                        bool particles = HasHitFx;
                        if (currentSlot != null && (!particles || style == HitStyle.Core || style == HitStyle.Plain))
                            yield return Projectile(currentSlot, piece.Shape, elementColor, e.IsCritical);
                        if (particles)
                        {
                            float lead = PlayAttackFx(style, e.Element, HitStyles.IsLightning(hitCard), e.IsCritical, piece.Shape);
                            if (lead > 0)
                                yield return new WaitForSeconds(lead);
                        }
                        bool heavy = style == HitStyle.Great || style == HitStyle.Smash || style == HitStyle.Core;
                        StartCoroutine(Punch(piece.Shape, heavy ? 0.1f : 0.07f, 0.18f));
                        StartCoroutine(HitReaction(piece, style == HitStyle.Thrust ? 34 : heavy ? 26 : 18));
                        if (heavy && !e.IsCritical)
                            StartCoroutine(Shake(6, 0.18f));
                        if (!particles)
                        {
                            Burst(piece.Shape, "Effects/fx_hit", Color.Lerp(Color.white, elementColor, 0.5f), e.IsCritical ? 300 : 230);
                            bool magic = hitCard != null && hitCard.Category == SkillCategory.Magic;
                            Sound.Play(magic ? "sfx_magic" : "sfx_hit");
                        }
                        else if (style == HitStyle.Plain)
                        {
                            Sound.Play("sfx_hit");
                        }
                        Particles(piece.Shape, Color.Lerp(elementColor, Color.white, 0.3f), e.IsCritical ? 18 : 8, e.IsCritical ? 420 : 300);
                        if (e.IsCritical)
                        {
                            if (!particles)
                                Burst(piece.Shape, "Effects/fx_critical", Color.white, 360);
                            Sound.Play("sfx_critical");
                            StartCoroutine(Shake(10, 0.25f));
                            yield return HitStop(0.09f);
                            Float(piece.Shape, L.F("battle.crit", e.Value), Kit.Gold, 58);
                        }
                        else
                        {
                            Float(piece.Shape, e.Value.ToString("N0"), Kit.Atk, 52);
                        }
                        Log(e.Message);
                        yield return new WaitForSeconds(e.IsCritical ? 0.32f : 0.2f);
                    }
                    else
                    {
                        shownArthurHp[e.TargetIndex] = Mathf.Max(0, shownArthurHp[e.TargetIndex] - e.Value);
                        if (e.TargetIndex < arthurTaken.Length)
                            arthurTaken[e.TargetIndex] += e.Value;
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
                    if (e.ActorSide == BattleSide.Ally && e.ActorIndex >= 0 && e.ActorIndex < arthurHealed.Length)
                        arthurHealed[e.ActorIndex] += e.Value;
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
                    var target = e.TargetSide == BattleSide.Enemy ? (BattleUnit)shownEnemies[e.TargetIndex] : session.Arthurs[e.TargetIndex];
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
                    StartCoroutine(DownMark(StampAnchor(piece.Shape), "BREAK", L.T("stamp.break"), Kit.Cyan));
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
                    StartCoroutine(DownMark(StampAnchor(piece.Shape), "DEFEATED", L.T("stamp.kill"), Color.white));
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
                    bool big = shownEnemies[e.ActorIndex].Intents.Any(i => i.Action.TargetsAll && e.Message.Contains(i.Action.Name));
                    Log($"<color=#9B2F25>{e.Message}</color>");
                    string name = e.Message.Contains("「") ? e.Message.Substring(e.Message.IndexOf('「')) : e.Message;
                    if (big)
                    {
                        // 큰 기술: 보스 그림이 화면을 가로지르는 컷인 + 붉은 물듦
                        StartCoroutine(Vignette(Ui.Wax, 0.6f));
                        yield return CutIn(PieceFor(e.ActorIndex, -1).ArtImage.sprite, name, shownEnemies[e.ActorIndex].Name);
                    }
                    else
                    {
                        yield return Banner(name, Ui.Wax, 0.45f, shownEnemies[e.ActorIndex].Name, small: true);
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
                    Sound.Play("sfx_wave", "sfx_stamp", 0.7f);
                    shownWave = e.Value;
                    // 전열 교체: 적 그림을 지우고 새 무리를 세운다. 아서는 그대로.
                    Log($"<color=#8A5A1A><b>{e.Message}</b></color>");
                    // 쓰러진 적과 도장(연출층)을 치우고 새 무리를 세운다
                    foreach (var piece in pieces.Values)
                        piece.ClearTokens();
                    pieces.Clear();
                    telegraphed.Clear();
                    // 앞 무리를 친 타격 이펙트가 「WAVE」 띠 위에 남아 겹치지 않게 걷는다
                    if (hitFx != null)
                        hitFx.Clear();
                    yield return FadeOutAndDestroy(enemyArea);
                    foreach (Transform child in fxLayer)
                        if (child.name == "StampAt" || child.name == "FloatText")
                            Destroy(child.gameObject);
                    yield return Banner($"WAVE {e.Value}", Ui.Gold, 0.5f, e.Message, small: true);
                    foreach (Transform child in fxLayer)
                        if (child.name == "StampAt" || child.name == "FloatText")
                            Destroy(child.gameObject);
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

        /// <summary>전투 → 결과: 띠가 전투 화면을 덮은 사이에 결과를 얹고 걷어 낸다.</summary>
        private void ShowResult() => transition.Sweep(ShowResultNow);

        private void ShowResultNow()
        {
            bool victory = session.Outcome == BattleOutcome.Victory;
            resolving = false;
            var q = CurrentQuest;
            lastReward = victory ? profile.ApplyReward(q) : new List<(string, string)>();
            var records = profile.RecordBattle(q.Id, victory, session.Turn, bestChainThisBattle, damageDealt);
            foreach (var (rname, rvalue) in records)
                lastReward.Add((L.F("result.record", rname), rvalue));
            ProfileStore.Save(profile);

            // 아서별 기여: 모두 준 피해를 보이고, 사제는 회복 · 수호자는 받아 낸 피해를 한 줄 더. MVP는 준 피해가 가장 큰 사람 (이겼을 때만).
            int mvp = victory ? Enumerable.Range(0, session.Arthurs.Count).OrderByDescending(i => arthurDamage[i]).First() : -1;
            var heroes = session.Arthurs.Select((a, i) => new ResultScreen.Hero
            {
                Job = a.Job,
                Player = coop != null && i < coop.Roster.Length && coop.Roster[i] != null && !coop.Roster[i].IsAi ? coop.Roster[i].Name : null,
                Hp = a.Hp,
                MaxHp = a.MaxHp,
                Damage = arthurDamage[i],
                RoleLabel = a.Job == Job.Priest ? L.T("result.contrib.heal") : a.Job == Job.Guardian ? L.T("result.contrib.taken") : null,
                RoleValue = a.Job == Job.Priest ? arthurHealed[i] : a.Job == Job.Guardian ? arthurTaken[i] : 0,
                Mvp = i == mvp,
            }).ToList();

            Kit.KeyAction[] actions;
            if (coop != null)
            {
                // 협력: 파티는 그대로 광장으로 돌아간다 (호스트가 다음 의뢰를 고른다)
                actions = new[]
                {
                    new Kit.KeyAction { Cap = "Enter", Label = L.T("result.plaza"), Key = Key.Enter, Primary = true, Run = ShowPlaza },
                    festival
                        ? new Kit.KeyAction { Cap = "Q", Label = L.T("festival.restart"), Key = Key.Q, Run = FestivalRestart }
                        : new Kit.KeyAction { Cap = "Q", Label = L.T("result.home"), Key = Key.Q, Run = () => { LeaveCoop(); ShowDesk(); } },
                };
            }
            else if (ProSortieActive && q.Id == "start-1" && !FestivalCoopLaptop)
            {
                // 프롤로그의 첫 정찰: 이기든 지든 길드 홀로 돌아가 마르그리트에게 (귀환 도장)
                var list = new List<Kit.KeyAction>
                {
                    new Kit.KeyAction { Cap = "Enter", Label = L.T("pro.result.guild"), Key = Key.Enter, Primary = true, Run = ReturnToGuild },
                    new Kit.KeyAction { Cap = "R", Label = L.T("result.again"), Key = Key.R, Run = StartBattle },
                };
                if (festival)
                    list.Add(new Kit.KeyAction { Cap = "Q", Label = L.T("festival.restart"), Key = Key.Q, Run = FestivalRestart });
                actions = list.ToArray();
            }
            else if (festival)
            {
                // 체험: 광장으로(노트북은 파티 모집으로) · 다시 하기 · 처음부터
                actions = new[]
                {
                    FestivalCoopLaptop
                        ? new Kit.KeyAction { Cap = "Enter", Label = L.T("home.plaza"), Key = Key.Enter, Primary = true, Run = FestivalCoopEntry }
                        : new Kit.KeyAction { Cap = "Enter", Label = L.T("result.plaza"), Key = Key.Enter, Primary = true, Run = FestivalToTown },
                    new Kit.KeyAction { Cap = "R", Label = L.T("result.again"), Key = Key.R, Run = StartBattle },
                    new Kit.KeyAction { Cap = "Q", Label = L.T("festival.restart"), Key = Key.Q, Run = FestivalRestart },
                };
            }
            else
            {
                // 이겼으면 다음 의뢰로, 졌으면 다시 하기가 주요 동작
                var next = victory ? QuestCatalog.NextNormal(profile.ClearedQuests) : null;
                bool hasNext = next != null && next != q && QuestCatalog.IsUnlocked(next, profile.ClearedQuests);
                var list = new List<Kit.KeyAction>();
                if (hasNext)
                    list.Add(new Kit.KeyAction { Cap = "Enter", Label = L.F("result.next", next.Name.Split('·').Last().Trim()), Key = Key.Enter, Primary = true, Run = () => { quest = next; setupRegion = null; ShowSetup(); } });
                list.Add(new Kit.KeyAction { Cap = hasNext ? "R" : "Enter", Label = L.T("result.again"), Key = hasNext ? Key.R : Key.Enter, Primary = !hasNext, Run = StartBattle });
                list.Add(new Kit.KeyAction { Cap = "F", Label = L.T("result.setup"), Key = Key.F, Run = ShowSetup });
                list.Add(new Kit.KeyAction { Cap = "Q", Label = L.T("result.home"), Key = Key.Q, Run = ShowDesk });
                actions = list.ToArray();
            }

            ResultScreen.Build(overlayLayer, new ResultScreen.Data
            {
                Victory = victory,
                Quest = q.Name,
                Kind = L.T("result.kind." + q.Kind.ToString().ToLowerInvariant()),
                Turns = session.Turn,
                TurnGoal = q.TurnGoal,
                Damage = damageDealt,
                BestChain = bestChainThisBattle,
                AllAlive = session.Arthurs.All(a => a.IsAlive),
                Rewards = lastReward,
                Heroes = heroes,
                Hint = victory ? null : DefeatHint(),
                Say = L.T((victory ? "result.sayWin." : "result.sayLose.") + Ui.JobKey(myJob)),
                SayWho = L.T("hero." + Ui.JobKey(myJob)),
                Actions = actions,
                Blocked = () => settingsOpen,
                Backdrop = QuestArt.Get(q),
            }, this);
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
        /// <summary>
        /// 쓰러뜨림 · 부위 파괴 표시 (리링크풍): 양끝이 사라지는 어두운 띠 위에 Cinzel 영문(DEFEATED · BREAK)과 작은 한글.
        /// 붉은 도장은 결정 버튼 색과 겹쳐서 쓰지 않는다.
        /// </summary>
        private IEnumerator DownMark(Transform parent, string english, string korean, Color color)
        {
            var mark = Kit.Fade(parent, "DownMark", Kit.Night, (0, 0), (0.2f, 0.85f), (0.8f, 0.85f), (1, 0));
            var rect = mark.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(360, 70);
            rect.anchoredPosition = Vector2.zero;
            foreach (float y in new[] { 0f, 69f })
                Kit.Fade(rect, "Line", color, (0, 0), (0.25f, 0.8f), (0.75f, 0.8f), (1, 0)).rectTransform.TopLeft(0, y, 360, 1);
            var title = Kit.Label(rect, english, 30, color, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Glow, spacing: 16);
            title.rectTransform.TopLeft(0, 2, 360, 42);
            Kit.Label(rect, korean.Replace("\n", " "), 15, Kit.Dim, TextAlignmentOptions.Center, look: Kit.Look.Plain).rectTransform.TopLeft(0, 42, 360, 24);
            var group = mark.gameObject.AddComponent<CanvasGroup>();
            Sound.Play("sfx_stamp", "sfx_card_play", 0.7f);
            yield return Tween(0.16f, t =>
            {
                rect.localScale = new Vector3(Mathf.Lerp(1.6f, 1f, t), Mathf.Lerp(0.2f, 1f, t), 1);
                group.alpha = t;
            });
        }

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
            // 처음 화면으로 되돌린 뒤 남은 공개 연출이 이미 지워진 것을 부를 수 있다
            if (rect == null)
                yield break;
            var group = rect.GetComponent<CanvasGroup>();
            if (group == null)
                group = rect.gameObject.AddComponent<CanvasGroup>();
            yield return Tween(0.2f, t => { if (group != null) group.alpha = 1 - t; });
            if (rect != null)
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
            Sound.Play("sfx_cutin", "sfx_critical", 0.6f);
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

        /// <summary>
        /// 체인 줄: 체인에 든 카드들 위로 속성 색 줄이 왼쪽에서 오른쪽으로 그어지고, 든 카드 위에만 고리와 짧은 눈금이 선다.
        /// 체인마다 줄 높이(lane)가 달라 두 체인이 겹치지 않고, 빠진 카드 위로는 줄만 지나간다.
        /// 예전에는 고리를 카드 아래 한 높이에 촘촘히 늘어놓아, 체인이 둘이면 사슬이 겹치고 체인이 아닌 카드까지 묶여 보였다.
        /// </summary>
        private IEnumerator ChainLane(RectTransform row, List<RectTransform> slots, List<int> linked, Element element, int lane)
        {
            if (row == null || linked.Count < 2)
                yield break;
            var color = Color.Lerp(Ui.ElementColor(element), Color.white, 0.2f);
            float y = RevealHeight / 2 + ChainLaneBase + lane * ChainLaneStep;
            float left = slots[linked[0]].anchoredPosition.x, right = slots[linked[linked.Count - 1]].anchoredPosition.x;

            var holder = Ui.Rect(row, "ChainLane");
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f);
            holder.anchoredPosition = Vector2.zero;
            holder.sizeDelta = Vector2.zero;
            // 카드 뒤에 깐다: 지금 처리하는 카드가 커지며 올라와도 줄을 덮을 뿐 줄이 카드를 가르지 않는다
            holder.SetAsFirstSibling();

            var glow = Ui.Rect(holder, "Glow").gameObject.AddComponent<Image>();
            glow.sprite = KitArt.Glow;
            glow.color = color.WithAlpha(0.45f);
            glow.raycastTarget = false;
            var line = Ui.Rect(holder, "Line").gameObject.AddComponent<Image>();
            line.color = color;
            line.raycastTarget = false;
            foreach (var rect in new[] { glow.rectTransform, line.rectTransform })
            {
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0, 0.5f);
                rect.anchoredPosition = new Vector2(left, y);
            }

            var sprite = Art.Get("Icons/icon_signal_chain");
            foreach (int i in linked)
            {
                float x = slots[i].anchoredPosition.x;
                // 눈금: 줄에서 카드 윗변까지
                var tick = Ui.Rect(holder, "Tick").gameObject.AddComponent<Image>();
                tick.color = color;
                tick.raycastTarget = false;
                tick.rectTransform.anchorMin = tick.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                tick.rectTransform.pivot = new Vector2(0.5f, 1);
                tick.rectTransform.anchoredPosition = new Vector2(x, y);
                tick.rectTransform.sizeDelta = new Vector2(3, y - RevealHeight / 2);
            }

            // 줄이 그어진다
            yield return Tween(0.22f, t =>
            {
                if (line == null)
                    return;
                float w = (right - left) * t;
                line.rectTransform.sizeDelta = new Vector2(w, 4);
                glow.rectTransform.sizeDelta = new Vector2(w, 22);
                glow.rectTransform.anchoredPosition = new Vector2(left, y);
            });
            // 든 카드 위에만 고리
            foreach (int i in linked)
            {
                if (holder == null)
                    yield break;
                var link = Ui.Rect(holder, "Link").gameObject.AddComponent<Image>();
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
                    link.color = color;
                }
                var rect = link.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(24, 24);
                rect.anchoredPosition = new Vector2(slots[i].anchoredPosition.x, y);
                StartCoroutine(Pop(rect));
                yield return new WaitForSeconds(0.05f);
            }
        }

        private const float ChainLaneBase = 16f, ChainLaneStep = 20f;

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
        /// <summary>떠오르는 숫자 (리링크풍): Cinzel 기울임 굵게, 아래로 번지는 그림자. 피해는 주황, 회복은 초록.</summary>
        private void Float(RectTransform at, string text, Color color, int size, float rise = 0, Color? outline = null)
        {
            var label = Kit.Label(fxLayer, text, size * 1.15f, color, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Shadow);
            label.name = "FloatText";
            label.fontStyle = FontStyles.Italic | FontStyles.Bold;
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(520, size + 40);
            rect.position = at.position;
            rect.anchoredPosition += new Vector2(UnityEngine.Random.Range(-36f, 36f), rise + UnityEngine.Random.Range(-10f, 10f));
            StartCoroutine(FloatUp(label));
        }

        private static IEnumerator FloatUp(TextMeshProUGUI label)
        {
            var rect = label.rectTransform;
            var start = rect.anchoredPosition;
            var color = label.color;
            // 웨이브가 바뀌면 연출층의 숫자를 먼저 지운다. 그 뒤로는 손대지 않는다
            yield return Tween(0.18f, t => { if (rect != null) rect.localScale = Vector3.one * (1.5f - 0.5f * t); });
            yield return Tween(0.8f, t =>
            {
                if (rect == null) return;
                rect.anchoredPosition = start + new Vector2(0, 70 * t);
                label.color = color.WithAlpha(t < 0.5f ? 1 : 1 - (t - 0.5f) * 2);
            });
            if (label != null)
                Destroy(label.gameObject);
        }

        /// <summary>
        /// 화면을 가로지르는 띠 (턴 시작, 웨이브, 승패): 양끝이 사라지는 남색 띠, 위아래 stripe 색 실선, 가운데 Cinzel 큰 글자 + 작은 한 줄.
        /// fx는 글자 뒤에 깔 이펙트 그림.
        /// </summary>
        private IEnumerator Banner(string text, Color stripe, float hold, string sub = null, bool small = false, string fx = null)
        {
            float height = small ? 104 : 150;
            var band = Kit.Fade(fxLayer, "Banner", Kit.Night, (0, 0), (0.22f, 0.9f), (0.78f, 0.9f), (1, 0));
            band.rectTransform.At(0.5f, 0.5f, 0, 70, 2000, height);
            foreach (float y in new[] { 0f, height - 1 })
                Kit.Fade(band.transform, "Line", stripe, (0, 0), (0.25f, 0.85f), (0.75f, 0.85f), (1, 0)).rectTransform.TopLeft(0, y, 2000, 1);

            if (fx != null)
            {
                var glow = Ui.Icon(band.transform, fx, height * 2.2f);
                if (glow != null)
                {
                    glow.rectTransform.At(0.5f, 0.5f, 0, 0, height * 2.2f, height * 2.2f);
                    glow.color = Color.white.WithAlpha(0.8f);
                }
            }

            var label = Kit.Label(band.transform, text, small ? 50 : 72, Color.white, TextAlignmentOptions.Center, Kit.Face.Title, spacing: 8);
            label.enableVertexGradient = true;
            var top = Color.Lerp(stripe, Color.white, 0.75f);
            label.colorGradient = new VertexGradient(top, top, stripe, stripe);
            label.rectTransform.Fill(0, sub != null ? 0.32f : 0, 1, 1);
            if (sub != null)
                Kit.Label(band.transform, sub, small ? 20 : 24, Kit.Text, TextAlignmentOptions.Center).rectTransform.Fill(0, 0.04f, 1, 0.38f);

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
