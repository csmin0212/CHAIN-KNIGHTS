using System;
using System.Collections;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using ChainKnights.Core.Town;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 프롤로그 (Docs/설계_프롤로그.md). 새 게임과 체험 모드가 같이 쓴다.
    /// 누구의 아침으로(넷 중 하나) → 그 사람의 아침(소설 글) → 그 자리 사람과 대화 → 걸어서 길드 홀 게시판 →
    /// 쪽지 한 장에 손 넷 → 접수대 등록(파티 이름 · 도장) → 마르그리트와 첫 정찰 → 정산 → 길드 홀로 귀환 → 성문 밖 보른에게.
    /// 진행은 마을 표식: pro:start · pro:morning · pro:board · pro:returned(졌을 때) · pro:done. 대사는 Core.Town.TownScript.Prologue.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private enum ProStage { None, Morning, Walk, Sortie, Born }

        private bool proseOpen;
        private RectTransform objectiveChip, objectiveArrow, walkHint;
        private Text objectiveText;
        // 길 안내: 목적지가 화면 안이면 바닥 고리 + 위에서 까딱이는 화살촉, 밖이면 내 캐릭터 둘레를 도는 화살표 + 남은 거리
        private RectTransform navRing, navHead, navOrbit;
        private Text navDistance;

        private ProStage Stage()
        {
            if (!TownProgress.Has(profile, "pro:start"))
                return ProStage.None;
            if (!TownProgress.Has(profile, "pro:morning"))
                return ProStage.Morning;
            if (!TownProgress.Has(profile, "pro:board"))
                return ProStage.Walk;
            if (!TownProgress.Has(profile, "pro:done"))
                return ProStage.Sortie;
            var born2 = TownData.Quest("born-2");
            return born2 != null && !TownProgress.Accepted(profile, born2) && !TownProgress.Reported(profile, born2) ? ProStage.Born : ProStage.None;
        }

        /// <summary>등록을 마치고 첫 정찰 중 (정산 뒤 길드 홀로 돌아간다). 협력 전투는 아니다.</summary>
        private bool ProSortieActive => coop == null && TownProgress.Has(profile, "pro:board") && !TownProgress.Has(profile, "pro:done");

        /// <summary>새 게임 · 체험: 꿈(레이드, BattleScreen.Dream) → 깨어나는 글 → 누구의 아침으로.</summary>
        private void BeginPrologue() => BeginDream();

        // ───────────────────────── 누구의 아침으로 ─────────────────────────

        /// <summary>네 사람의 입상이 나란히. ←→로 고르면 그 사람이 한 줄, Enter · 클릭으로 그 사람의 아침이 열린다.</summary>
        private void ShowProloguePick()
        {
            ClearScreens();
            ApplyBackground("Backgrounds/bg_title");
            Sound.Music("bgm_title");
            var root = Ui.Rect(overlayLayer, "ProloguePick").Fill();
            var dim = Ui.Rect(root, "Dim").gameObject.AddComponent<Image>();
            dim.color = Ui.Ink.WithAlpha(0.66f);
            dim.rectTransform.Fill(inset: -200);
            dim.raycastTarget = false;

            var title = Ui.Heading(root, L.T("pro.pick.title"), Ui.H1, Ui.GoldHi, TextAnchor.MiddleCenter);
            title.rectTransform.At(0.5f, 1, 0, -96, 900, 60);
            title.AddOutline(0.8f, 2);

            var jobs = PlayerProfile.Jobs.ToArray();
            var figures = new Image[jobs.Length];
            var plates = new RectTransform[jobs.Length];
            for (int i = 0; i < jobs.Length; i++)
            {
                var job = jobs[i];
                float x = (i - 1.5f) * 420;
                var slot = Ui.Rect(root, "Slot_" + Ui.JobKey(job));
                slot.At(0.5f, 0.5f, x, 40, 400, 700);
                var figure = Ui.Figure(slot, job, 400, 640, out var art);
                figure.anchorMin = figure.anchorMax = new Vector2(0.5f, 0);
                figure.pivot = new Vector2(0.5f, 0);
                figure.anchoredPosition = new Vector2(0, 60);
                if (art.sprite != null)
                    art.AddShadow(0.6f, 10);
                figures[i] = art;
                var plate = Ui.Plate(slot, "Name", 0.92f, 8, Ui.Ink, Ui.GoldDark);
                plate.rectTransform.At(0.5f, 0, 0, 30, 260, 56);
                plate.raycastTarget = false;
                Ui.Label(plate.transform, $"<b>{Ui.CharacterName(job)}</b>  <color=#9A9AA6>{CardText.JobName(job)}</color>", Ui.H3, Ui.GoldHi, TextAnchor.MiddleCenter).rectTransform.Fill();
                plates[i] = plate.rectTransform;
                // 마우스: 올리면 고르고, 누르면 시작
                var hit = Ui.Rect(slot, "Hit").gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                hit.rectTransform.Fill();
                int index = i;
                Ui.MakeButton(hit, () => PickMorning(jobs[index]), hoverScale: 1f, sound: false);
                var hover = hit.gameObject.AddComponent<HoverNotify>();
                hover.Enter = () => pickCursor = index;
            }

            var quote = Ui.Plate(root, "Quote", 0.9f, 10, Ui.Ink, Ui.GoldDark);
            quote.rectTransform.At(0.5f, 0, 0, 120, 1000, 74);
            quote.raycastTarget = false;
            var quoteText = Ui.Label(quote.transform, "", Ui.H3, Ui.Text, TextAnchor.MiddleCenter, serifFont: true);
            quoteText.rectTransform.Inset(24, 0, 24, 0);
            var hint = Ui.Label(root, L.T("pro.pick.hint"), Ui.Small, Ui.Dim, TextAnchor.MiddleRight);
            hint.rectTransform.BottomRight(40, 40, 500, 24);

            pickCursor = Array.IndexOf(jobs, profile.MainJob);
            if (pickCursor < 0) pickCursor = 0;
            StartCoroutine(RunProloguePick(jobs, figures, plates, quoteText));
        }

        private int pickCursor;
        private bool pickDone;

        private IEnumerator RunProloguePick(Job[] jobs, Image[] figures, RectTransform[] plates, Text quote)
        {
            pickDone = false;
            int shown = -1;
            float openedAt = Time.unscaledTime;
            while (!pickDone)
            {
                var keyboard = Keyboard.current;
                var pad = Gamepad.current;
                if (keyboard != null)
                {
                    if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame || (pad != null && pad.dpad.left.wasPressedThisFrame))
                        pickCursor = (pickCursor + jobs.Length - 1) % jobs.Length;
                    if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame || (pad != null && pad.dpad.right.wasPressedThisFrame))
                        pickCursor = (pickCursor + 1) % jobs.Length;
                    bool go = keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame || (pad != null && pad.buttonSouth.wasPressedThisFrame);
                    if (go && Time.unscaledTime - openedAt > 0.3f)
                    {
                        PickMorning(jobs[pickCursor]);
                        yield break;
                    }
                    if (keyboard.escapeKey.wasPressedThisFrame)
                    {
                        if (festival) FestivalRestart();
                        else ShowTitle();
                        yield break;
                    }
                }
                if (shown != pickCursor)
                {
                    shown = pickCursor;
                    Sound.Play("sfx_card_flip", "sfx_button", 0.3f);
                    quote.text = $"<color=#F4D67B><b>{Ui.CharacterName(jobs[shown])}</b></color>   「{L.T("pro.pick.line." + Ui.JobKey(jobs[shown]))}」";
                }
                float k = 1 - Mathf.Exp(-14 * Time.unscaledDeltaTime);
                for (int i = 0; i < jobs.Length; i++)
                {
                    bool on = i == pickCursor;
                    if (figures[i] != null)
                    {
                        figures[i].color = Color.Lerp(figures[i].color, on ? Color.white : Ui.Hex("#5A5A66"), k);
                        var t = figures[i].transform.parent;
                        t.localScale = Vector3.Lerp(t.localScale, Vector3.one * (on ? 1.04f : 0.94f), k);
                    }
                    plates[i].localScale = Vector3.Lerp(plates[i].localScale, Vector3.one * (on ? 1.06f : 0.94f), k);
                }
                yield return null;
            }
        }

        private void PickMorning(Job job)
        {
            if (pickDone)
                return;
            pickDone = true;
            Sound.Play("sfx_stamp", "sfx_button", 0.6f);
            BeginMorning(job);
        }

        // ───────────────────────── 그 사람의 아침 ─────────────────────────

        private static (string map, Vector2 at, int facing) MorningSpot(Job job)
        {
            switch (job)
            {
                case Job.Warrior: return ("plaza", new Vector2(270, 1440), 2);   // 집 앞 (올가가 다가와 있다)
                case Job.Guardian: return ("field", new Vector2(1860, 1580), 2); // 성문 앞 (보른)
                case Job.Mage: return ("inn", new Vector2(330, 620), 2);         // 여관 계단 아래 (베르타)
                default: return ("plaza", new Vector2(800, 660), 2);             // 우물가 (할머니)
            }
        }

        private static string MorningNpc(Job job)
        {
            switch (job)
            {
                case Job.Warrior: return "olga";
                case Job.Guardian: return "born";
                case Job.Mage: return "innkeeper";
                default: return "granny";
            }
        }

        /// <summary>아침의 글. 1 다음의 1b는 꿈의 잔향 한 줄 (Docs/요청_꿈_대화_스토리.md). 비어 있는 줄은 건너뛴다.</summary>
        private static string[] MorningLines(Job job) =>
            new[] { "1", "1b", "2", "3", "4", "5" }
                .Select(i => L.T($"pro.morning.{Ui.JobKey(job)}.{i}"))
                .Where(s => s.Length > 0 && !s.StartsWith("pro.morning."))
                .ToArray();

        private void BeginMorning(Job job)
        {
            myJob = job;
            profile.MainJob = job;
            // 올가의 옛 첫 인사(intro)는 프롤로그가 대신한다
            TownProgress.Set(profile, "pro:start");
            TownProgress.Set(profile, "intro");
            TownProgress.Set(profile, "morning:" + Ui.JobKey(job));
            ProfileStore.Save(profile);
            var (map, at, facing) = MorningSpot(job);
            townMapId = map;
            lobbyPos = at;
            lobbyFacing = facing;
            ShowLobby();
            var npc = TownData.Npc(MorningNpc(job));
            ShowProse(MorningLines(job), () => StartDialogue("pro.m." + Ui.JobKey(job), npc));
        }

        /// <summary>
        /// 소설 글: 맵 위에 어둠을 깔고 가운데 단에 한 줄씩. 지난 줄은 흐려지고 새 줄이 한 자씩 찍힌다.
        /// E · Space · 클릭으로 넘기고, Esc는 끝까지 넘긴다. 다 읽으면 어둠이 걷히고 done.
        /// </summary>
        private void ShowProse(string[] lines, Action done)
        {
            proseOpen = true;
            var root = Ui.Rect(overlayLayer, "Prose").Fill();
            var dim = Ui.Rect(root, "Dim").gameObject.AddComponent<Image>();
            dim.color = Ui.Ink.WithAlpha(0);
            dim.rectTransform.Fill(inset: -200);
            var text = Ui.Label(root, "", 26, Ui.Hex("#EDE3CF"), TextAnchor.UpperLeft, serifFont: true);
            text.rectTransform.At(0.5f, 0.5f, 0, 30, 1120, 860);
            text.lineSpacing = 1.4f;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var hint = Ui.Label(root, L.T("pro.prose.next") + "     " + L.T("pro.prose.skip"), Ui.Small, Ui.Dim.WithAlpha(0.8f), TextAnchor.MiddleRight);
            hint.rectTransform.BottomRight(48, 40, 500, 24);
            hint.raycastTarget = false;
            bool clicked = false;
            // 클릭 자리는 따로 (버튼 색조가 어둠 판의 알파를 바꾸지 않게)
            var hit = Ui.Rect(root, "Hit").gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.rectTransform.Fill(inset: -200);
            Ui.MakeButton(hit, () => clicked = true, hoverScale: 1f, sound: false);
            StartCoroutine(RunProse(root, dim, text, lines, () => { bool c = clicked; clicked = false; return c; }, done));
        }

        private IEnumerator RunProse(RectTransform root, Image dim, Text text, string[] lines, Func<bool> click, Action done)
        {
            yield return Tween(0.45f, t => dim.color = Ui.Hex("#07080B").WithAlpha(0.99f * t));
            string past = "";
            bool skipAll = false;
            for (int i = 0; i < lines.Length && !skipAll; i++)
            {
                string line = lines[i];
                float shown = 0;
                bool typing = true;
                while (typing)
                {
                    shown += Time.unscaledDeltaTime * 30f;
                    int n = Mathf.Min(line.Length, (int)shown);
                    text.text = past + line.Substring(0, n);
                    if (n >= line.Length)
                        typing = false;
                    if (ProseKey(out bool esc) || click() || TakeProseNudge())
                    {
                        typing = false;
                        skipAll = esc;
                    }
                    yield return null;
                }
                text.text = past + line;
                if (skipAll)
                    break;
                // 다 찍히면 넘김을 기다린다 (마지막 줄 뒤에도 한 번)
                while (true)
                {
                    if (ProseKey(out bool esc) || click() || TakeProseNudge())
                    {
                        skipAll = esc;
                        break;
                    }
                    yield return null;
                }
                past += $"<color=#EDE3CF6E>{line}</color>\n\n";
                Sound.Play("sfx_card_flip", "sfx_button", 0.18f);
            }
            var group = root.gameObject.AddComponent<CanvasGroup>();
            yield return Tween(0.4f, t => group.alpha = 1 - t);
            Destroy(root.gameObject);
            proseOpen = false;
            done?.Invoke();
        }

        /// <summary>확인용 실행이 글을 한 칸 넘길 때.</summary>
        private bool proseNudge;

        private bool TakeProseNudge()
        {
            bool nudged = proseNudge;
            proseNudge = false;
            return nudged;
        }

        private static bool ProseKey(out bool escape)
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
            return escape
                || (keyboard != null && (keyboard.eKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                || (pad != null && pad.buttonSouth.wasPressedThisFrame);
        }

        // ───────────────────────── 맵 위의 사람들 ─────────────────────────

        /// <summary>
        /// BuildTownWorld 끝에서: 가렌의 아침이면 올가가 집 앞에 와 있고, 프롤로그 동안 길드 홀에는 대표가 아닌 셋이 있다
        /// (게시판 앞을 기웃거리다가, 등록 뒤에는 접수대 둘레에).
        /// </summary>
        private void StagePrologueActors()
        {
            var stage = Stage();
            if (stage == ProStage.None)
                return;
            if (stage == ProStage.Morning && myJob == Job.Warrior && townMapId == "plaza")
            {
                var olga = lobbyActors.FirstOrDefault(a => a.Npc != null && a.Npc.Key == "olga");
                if (olga != null)
                {
                    olga.Pos = olga.Home = olga.Target = new Vector2(480, 1400);
                    olga.Wanders = false;
                    olga.Facing = 1;
                }
            }
            if (townMapId != "hall" || (stage != ProStage.Walk && stage != ProStage.Sortie))
                return;
            foreach (var job in PlayerProfile.Jobs)
            {
                if (job == myJob)
                    continue;
                var (pos, facing) = HallSpot(job, stage == ProStage.Sortie);
                var actor = AddLobbyActor(Ui.CharacterName(job), CardText.JobName(job), job, pos, isNpc: true, sheet: Ui.JobKey(job));
                actor.Facing = facing;
                actor.Home = actor.Target = pos;
            }
        }

        private static (Vector2 pos, int facing) HallSpot(Job job, bool afterBoard)
        {
            if (afterBoard)
                switch (job)
                {
                    case Job.Warrior: return (new Vector2(880, 600), 2);
                    case Job.Guardian: return (new Vector2(1430, 600), 1);
                    case Job.Mage: return (new Vector2(760, 470), 2);
                    default: return (new Vector2(1540, 470), 1);
                }
            switch (job)
            {
                case Job.Warrior: return (new Vector2(1640, 780), 3);  // 게시판 앞
                case Job.Guardian: return (new Vector2(2000, 560), 1); // 난로 옆
                case Job.Mage: return (new Vector2(420, 640), 3);      // 책장 앞
                default: return (new Vector2(1500, 420), 3);           // 탁자 옆
            }
        }

        // ───────────────────────── 할 일 (왼쪽 위 칩 + 목적지 ▼) ─────────────────────────

        private string ObjectiveLabel()
        {
            switch (Stage())
            {
                case ProStage.Walk: return L.T("pro.goal.board");
                case ProStage.Sortie: return L.T(profile.HasCleared("start-1") ? "pro.goal.report" : "pro.goal.retry");
                case ProStage.Born: return L.T("pro.goal.born");
                default: return null;
            }
        }

        /// <summary>지금 맵에서 가리킬 곳 (발 기준)과 ▼를 얼마나 위에 띄울지. 다른 맵이면 그쪽으로 가는 문.</summary>
        private Vector2? ObjectivePoint(out float lift)
        {
            lift = 50;
            var stage = Stage();
            if (stage != ProStage.Walk && stage != ProStage.Sortie && stage != ProStage.Born)
                return null;
            bool toBorn = stage == ProStage.Born;
            switch (townMapId)
            {
                case "hall":
                    if (toBorn) return new Vector2(1152, 70);
                    if (stage == ProStage.Walk) { lift = 0; return new Vector2(1800, 950); }
                    lift = AvatarH + 56;
                    return new Vector2(1152, 786);
                case "plaza":
                    return toBorn ? new Vector2(1920, 110) : new Vector2(1920, 1420);
                case "field":
                    if (toBorn)
                    {
                        lift = AvatarH + 56;
                        var born = lobbyActors.FirstOrDefault(a => a.Npc != null && a.Npc.Key == "born");
                        return born != null ? born.Pos : new Vector2(2100, 1740);
                    }
                    return new Vector2(1920, 1960);
                case "inn":
                case "supply":
                case "smithy":
                case "house":
                    return new Vector2(1152, 80);
                case "alley":
                    return new Vector2(90, 750);
                default:
                    return null;
            }
        }

        /// <summary>맵을 세운 뒤 · 대화가 끝난 뒤. 할 일이 없으면 칩과 ▼를 걷는다.</summary>
        private void RefreshObjective()
        {
            if (lobbyHud == null)
                return;
            string label = ObjectiveLabel();
            if (label == null)
            {
                if (objectiveChip != null) Destroy(objectiveChip.gameObject);
                if (objectiveArrow != null) Destroy(objectiveArrow.gameObject);
                if (walkHint != null) Destroy(walkHint.gameObject);
                objectiveChip = objectiveArrow = walkHint = null;
                navRing = navHead = navOrbit = null;
                navDistance = null;
                return;
            }
            if (objectiveChip == null)
            {
                var chip = Ui.Plate(lobbyHud, "Objective", 0.92f, 6, Ui.Ink, Ui.GoldDark);
                chip.rectTransform.TopLeft(24, 116, 380, 56);
                chip.raycastTarget = false;
                var mark = Ui.Box(chip.transform, "Mark", Ui.Gold, 2);
                mark.rectTransform.TopLeft(0, 0, 4, 56);
                mark.raycastTarget = false;
                var eyebrow = Ui.Label(chip.transform, L.T("pro.goal.eyebrow"), Ui.Caption, Ui.Gold, TextAnchor.UpperLeft, bold: true);
                eyebrow.rectTransform.TopLeft(18, 8, 300, 16);
                eyebrow.raycastTarget = false;
                objectiveText = Ui.Label(chip.transform, "", Ui.Body + 1, Ui.Text, TextAnchor.UpperLeft, bold: true);
                objectiveText.rectTransform.TopLeft(18, 26, 350, 24);
                objectiveText.raycastTarget = false;
                objectiveChip = chip.rectTransform;
                StartCoroutine(Pop(objectiveChip));
            }
            if (objectiveText.text != label)
            {
                objectiveText.text = label;
                StartCoroutine(Pop(objectiveChip));
            }
            if (objectiveArrow == null)
                BuildNavMarker();
            if (Stage() == ProStage.Walk && walkHint == null)
            {
                var plate = Ui.Plate(lobbyHud, "WalkHint", 0.86f, 18, Ui.Ink, Ui.Line);
                plate.rectTransform.At(0.5f, 0, 0, 80, 560, 38);
                plate.raycastTarget = false;
                Ui.Label(plate.transform, L.T("pro.walkhint"), Ui.Small, Ui.Text, TextAnchor.MiddleCenter).rectTransform.Fill();
                walkHint = plate.rectTransform;
            }
            else if (Stage() != ProStage.Walk && walkHint != null)
            {
                Destroy(walkHint.gameObject);
                walkHint = null;
            }
        }

        /// <summary>
        /// 길 안내 표식. 한 가지 색 기호 대신 그린 화살: 어두운 테 · 금빛 몸 · 밝은 왼쪽 면(두 톤) · 뒤에 은은한 빛.
        /// 화면 안: 목적지 바닥에 퍼지는 고리 + 그 위 까딱이는 화살촉. 화면 밖: 내 캐릭터 둘레를 돌며 그쪽을 가리키고 남은 거리.
        /// </summary>
        private void BuildNavMarker()
        {
            objectiveArrow = Ui.Rect(lobbyLabels, "Nav");
            objectiveArrow.anchorMin = objectiveArrow.anchorMax = new Vector2(0.5f, 0.5f);
            objectiveArrow.sizeDelta = Vector2.zero;
            objectiveArrow.anchoredPosition = Vector2.zero;

            // 바닥 고리 (납작한 타원 두 겹이 퍼진다)
            navRing = Ui.Rect(objectiveArrow, "Ring");
            navRing.anchorMin = navRing.anchorMax = new Vector2(0.5f, 0.5f);
            navRing.sizeDelta = new Vector2(120, 44);
            for (int i = 0; i < 2; i++)
            {
                var ring = Ui.Rect(navRing, "Wave" + i).gameObject.AddComponent<Image>();
                ring.sprite = KitArt.Draw("navRing", 160, 100, pen => pen.Width(5).Circle(50, 50, 44));
                ring.color = Kit.Gold;
                ring.raycastTarget = false;
                ring.rectTransform.Fill();
            }
            var core = Ui.Rect(navRing, "Core").gameObject.AddComponent<Image>();
            core.sprite = KitArt.Glow;
            core.color = Kit.Gold.WithAlpha(0.55f);
            core.raycastTarget = false;
            core.rectTransform.At(0.5f, 0.5f, 0, 0, 90, 34);

            navHead = NavArrow(objectiveArrow, "Head", 46);
            navOrbit = NavArrow(objectiveArrow, "Orbit", 54);
            navDistance = Ui.Label(objectiveArrow, "", Ui.Small, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);
            navDistance.AddOutline(0.95f, 2);
            navDistance.raycastTarget = false;
            navDistance.rectTransform.anchorMin = navDistance.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            navDistance.rectTransform.sizeDelta = new Vector2(120, 28);
        }

        /// <summary>위를 가리키는 화살 하나 (테 · 몸 · 밝은 면 · 빛). 회전은 부모가.</summary>
        private static RectTransform NavArrow(Transform parent, string name, float size)
        {
            var root = Ui.Rect(parent, name);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(size, size);
            var glow = Ui.Rect(root, "Glow").gameObject.AddComponent<Image>();
            glow.sprite = KitArt.Glow;
            glow.color = Kit.Gold.WithAlpha(0.45f);
            glow.raycastTarget = false;
            glow.rectTransform.At(0.5f, 0.5f, 0, 0, size * 2.4f, size * 2.4f);
            var shape = KitArt.Draw("navArrow", 128, 100, pen => pen.Fill(1f, 50, 6, 94, 76, 50, 56, 6, 76));
            var edge = Ui.Rect(root, "Edge").gameObject.AddComponent<Image>();
            edge.sprite = shape;
            edge.color = Ui.Hex("#2A1A06");
            edge.raycastTarget = false;
            edge.rectTransform.At(0.5f, 0.5f, 0, -1, size * 1.22f, size * 1.22f);
            var body = Ui.Rect(root, "Body").gameObject.AddComponent<Image>();
            body.sprite = shape;
            body.color = Kit.Gold;
            body.raycastTarget = false;
            body.rectTransform.Fill();
            var face = Ui.Rect(root, "Face").gameObject.AddComponent<Image>();
            face.sprite = KitArt.Draw("navArrowFace", 128, 100, pen => pen.Fill(1f, 50, 10, 50, 54, 12, 72));
            face.color = Ui.Hex("#FFF1C4");
            face.raycastTarget = false;
            face.rectTransform.Fill();
            return root;
        }

        /// <summary>매 프레임: 길 안내 표식을 옮긴다. 대화 · 글 · 메뉴 중엔 숨긴다.</summary>
        private void UpdateObjectiveArrow()
        {
            if (objectiveArrow == null)
                return;
            bool quiet = dialogue != null || proseOpen || lobbyMenu != null || townList != null;
            float lift = 0;
            var point = quiet ? null : ObjectivePoint(out lift);
            objectiveArrow.gameObject.SetActive(point.HasValue);
            if (point.HasValue && navRing != null)
            {
                var foot = LobbyScreen(point.Value);
                var at = LobbyScreen(point.Value + new Vector2(0, lift));
                const float edgeX = 900, edgeY = 470;
                bool inside = Mathf.Abs(at.x) <= edgeX && Mathf.Abs(at.y) <= edgeY;
                float time = Time.unscaledTime;
                float bob = Mathf.Sin(time * 4f) * 7;
                navRing.gameObject.SetActive(inside);
                navHead.gameObject.SetActive(inside);
                navOrbit.gameObject.SetActive(!inside);
                navDistance.gameObject.SetActive(!inside);
                if (inside)
                {
                    // 고리는 문 · 게시판 같은 곳(lift 0)에만: 사람 머리 위를 가리킬 땐 바닥 고리 없이 화살촉만
                    navRing.gameObject.SetActive(lift < 1);
                    navRing.anchoredPosition = foot;
                    for (int i = 0; i < 2; i++)
                    {
                        float t = Mathf.Repeat(time * 0.8f + i * 0.5f, 1f);
                        var wave = (RectTransform)navRing.GetChild(i);
                        wave.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.15f, t);
                        wave.GetComponent<Image>().color = Kit.Gold.WithAlpha((1 - t) * 0.9f);
                    }
                    navHead.anchoredPosition = at + new Vector2(0, 46 + bob);
                    navHead.localEulerAngles = new Vector3(0, 0, 180);
                }
                else
                {
                    // 내 캐릭터 가슴께를 중심으로 반지름 150 둘레에서 목적지 쪽을 가리킨다 (화면 끝에 따로 떨어져 있지 않게)
                    var me = lobbyMe != null ? LobbyScreen(lobbyMe.Pos + new Vector2(0, AvatarH * 0.45f)) : Vector2.zero;
                    var dir = (at - me).normalized;
                    if (dir.sqrMagnitude < 0.01f)
                        dir = Vector2.up;
                    float radius = 150 + bob * 0.8f;
                    navOrbit.anchoredPosition = me + dir * radius;
                    navOrbit.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90);
                    navDistance.rectTransform.anchoredPosition = me + dir * (radius + 50);
                    float meters = lobbyMe != null ? Vector2.Distance(lobbyMe.Pos, point.Value) / 48f : 0;
                    navDistance.text = L.F("town.navDistance", Mathf.Max(1, Mathf.RoundToInt(meters)));
                }
            }
            if (objectiveChip != null)
                objectiveChip.gameObject.SetActive(dialogue == null && !proseOpen);
            if (walkHint != null)
                walkHint.gameObject.SetActive(dialogue == null && !proseOpen);
        }

        // ───────────────────────── 등록: 파티 이름 ─────────────────────────

        /// <summary>대화 중 파티 이름 칸 (모험가 등록증). 쓴 이름에 따라 다음 줄이 갈린다: 마르그리트 · 길드장이면 다시, 모험가 · 용사면 한마디.</summary>
        private void AskPartyName()
        {
            var view = dialogue;
            if (view == null)
                return;
            view.WaitingName = true;
            view.Next.gameObject.SetActive(false);
            partyNameSubmit = name =>
            {
                partyNameSubmit = null;
                string next = PartyNameNode(name);
                bool refused = next == "pro.name.clerk" || next == "pro.name.master";
                profile.Name = refused ? NameEntry.DefaultName : name;
                ProfileStore.Save(profile);
                if (!refused && lobbyMe?.Tag != null)
                {
                    var tag = lobbyMe.Tag.GetComponentInChildren<Text>();
                    if (tag != null) tag.text = profile.Name;
                }
                StartCoroutine(ResumeAfterName(view, next));
            };
            NameEntry.Build(overlayLayer, profile.Name, name => partyNameSubmit?.Invoke(name), L.T("pro.name.ask"), L.T("pro.name.label"));
        }

        /// <summary>파티 이름 칸이 떠 있는 동안의 제출 (확인용 실행이 이름을 넣을 때도 쓴다).</summary>
        private Action<string> partyNameSubmit;

        private IEnumerator ResumeAfterName(DialogueView view, string next)
        {
            // 등록 Enter가 그대로 다음 줄을 넘기지 않게 한 박자 쉰다
            yield return null;
            view.WaitingName = false;
            if (dialogue == view)
                GoToDialogueNode(next);
        }

        private static string PartyNameNode(string name)
        {
            string lower = name.ToLowerInvariant();
            if (name == "마르그리트" || lower == "marguerite")
                return "pro.name.clerk";
            if (name.Contains("길드장") || lower.Contains("guildmaster") || lower.Contains("guild master"))
                return "pro.name.master";
            if (name == NameEntry.DefaultName)
                return "pro.name.plain";
            if (name.Contains("용사") || lower.Contains("hero"))
                return "pro.name.hero";
            return "pro.stamp";
        }

        // ───────────────────────── 귀환 ─────────────────────────

        /// <summary>정산 뒤 「길드로」: 길드 홀 접수대 앞에 서고 마르그리트가 맞는다 (이겼으면 귀환 도장, 졌으면 다시).</summary>
        private void ReturnToGuild()
        {
            townMapId = "hall";
            lobbyPos = new Vector2(1152, 520);
            lobbyFacing = 3;
            ShowLobby();
            StartDialogue("pro.return", TownData.Npc("clerk"));
        }

        /// <summary>옛 저장: 보른의 첫 정찰을 끝냈으면 접수원 의뢰(같은 정찰)도 끝난 것으로.</summary>
        private void MigrateTownQuests()
        {
            var born1 = TownData.Quest("born-1");
            if (born1 != null && TownProgress.Reported(profile, born1))
                TownProgress.Set(profile, "q:clerk-0:done");
        }

        // ───────────────────────── 도장 · 받은 물건 ─────────────────────────

        /// <summary>봉랍 도장: 붉은 원이 비스듬히 떨어져 찍히고(쿵), 잠깐 머물다 사라진다.</summary>
        private IEnumerator SealFx(string label)
        {
            var root = Ui.Rect(overlayLayer, "Seal");
            root.At(0.5f, 0.5f, 0, 90, 250, 250);
            root.localRotation = Quaternion.Euler(0, 0, 12);
            var disc = Ui.Circle(root, "Disc", Ui.Wax.WithAlpha(0.94f));
            disc.rectTransform.Fill();
            disc.raycastTarget = false;
            disc.AddShadow(0.6f, 8);
            var ring = Ui.Rect(disc.transform, "Ring").gameObject.AddComponent<Image>();
            ring.sprite = UiSprites.Ring(6);
            ring.color = Ui.Hex("#F6D9C4").WithAlpha(0.85f);
            ring.rectTransform.Fill(inset: 16);
            ring.raycastTarget = false;
            var text = Ui.Label(disc.transform, label, label.Length <= 2 ? 62 : label.Length == 3 ? 52 : 42, Ui.Hex("#FFF2E6"), TextAnchor.MiddleCenter, bold: true, serifFont: true);
            text.rectTransform.Fill();
            text.raycastTarget = false;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            yield return Tween(0.14f, t =>
            {
                float s = Mathf.Lerp(1.9f, 1f, t * t);
                root.localScale = Vector3.one * s;
                group.alpha = t;
            });
            Sound.Play("sfx_stamp", "sfx_button");
            StartCoroutine(ShakeTown());
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Tween(0.35f, t => group.alpha = 1 - t);
            Destroy(root.gameObject);
        }

        /// <summary>받은 물건 한 장: 화면 위쪽 가운데 금테 판에 그림(있으면)과 이름.</summary>
        private IEnumerator ItemFx(string name, string iconPath)
        {
            var plate = Ui.Plate(overlayLayer, "Item", 0.95f, 12, Ui.Ink, Ui.Gold);
            plate.rectTransform.At(0.5f, 1, 0, -150, 560, 150);
            plate.raycastTarget = false;
            plate.AddShadow(0.7f, 10);
            var icon = Art.Get(iconPath);
            float textX = 34;
            if (icon != null)
            {
                var image = Ui.Rect(plate.transform, "Icon").gameObject.AddComponent<Image>();
                image.sprite = icon;
                image.preserveAspect = true;
                image.raycastTarget = false;
                image.rectTransform.TopLeft(24, 15, 120, 120);
                textX = 162;
            }
            var title = Ui.Label(plate.transform, name, Ui.H2, Ui.GoldHi, TextAnchor.MiddleLeft, bold: true, serifFont: true);
            title.rectTransform.TopLeft(textX, 34, 560 - textX - 24, 44);
            var from = Ui.Label(plate.transform, L.T("item.from"), Ui.Small, Ui.Dim, TextAnchor.MiddleLeft);
            from.rectTransform.TopLeft(textX, 84, 560 - textX - 24, 24);
            Sound.Play("sfx_reward", "sfx_button");
            yield return Pop(plate.rectTransform);
            yield return new WaitForSecondsRealtime(2.4f);
            var group = plate.gameObject.AddComponent<CanvasGroup>();
            yield return Tween(0.4f, t => group.alpha = 1 - t);
            Destroy(plate.gameObject);
        }
    }
}
