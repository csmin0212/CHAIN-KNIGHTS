using System;
using System.Collections;
using System.Linq;
using ChainKnights.Client.Menu;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Profile;
using ChainKnights.Core.Text;
using ChainKnights.Core.Town;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 체험 모드 (페스티벌, 손님 한 사람에 10분). 실행 인자 -festival 또는 타이틀의 「체험 시작」.
    /// 동선: 타이틀 → 이름 → 출격 준비(직업) → 첫 의뢰 전투(안내) → 정산 → 광장(보른 의뢰를 끝낸 상태).
    /// 저장은 디스크에 쓰지 않고(ProfileStore.ReadOnly) 타이틀로 돌아올 때마다 새 사람으로 시작한다.
    /// 3분 동안 입력이 없으면 타이틀로 돌아간다 (손님이 자리를 떴을 때).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const float FestivalIdleSeconds = 300f;
        /// <summary>돌아가기 이만큼 전부터 「아무 키나 누르면 계속」 띠를 띄운다.</summary>
        private const float FestivalWarnSeconds = 15f;
        private RectTransform idleWarn;
        private Text idleWarnText;
        private bool festival;
        private bool atTitle;
        private float lastInputAt;

        private static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        /// <summary>-coopjoin 뒤의 주소. 없거나 다음 인자가 옵션이면 빈 문자열.</summary>
        private static string CoopJoinArg()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-coopjoin");
            if (at < 0)
                return null;
            return at + 1 < args.Length && !args[at + 1].StartsWith("-") ? args[at + 1] : "";
        }

        /// <summary>타이틀에서 아무 키: 새 사람. 꿈부터 프롤로그로.</summary>
        private void BeginFestival()
        {
            BeginFestivalGuest();
            BeginPrologue();
        }

        /// <summary>새 손님 한 사람을 준비한다 (저장 없음, -name이 있으면 그 이름).</summary>
        private void BeginFestivalGuest()
        {
            festival = true;
            ProfileStore.ReadOnly = true;
            profile = PlayerProfile.CreateNew();
            var args = Environment.GetCommandLineArgs();
            int nameArg = Array.IndexOf(args, "-name");
            if (nameArg >= 0 && nameArg + 1 < args.Length && !string.IsNullOrWhiteSpace(args[nameArg + 1]))
                profile.Name = args[nameArg + 1].Trim();
            myJob = profile.MainJob;
            quest = QuestCatalog.Regions[0].Quests[0];
            setupRegion = null;
            townMapId = "plaza";
            lobbyPos = new Vector2(1920, 690);
            lobbyFacing = 0;
            lobbyChat.Clear();
            lastInputAt = Time.unscaledTime;
            // 이름은 접수대에서 파티 이름으로 묻는다 (-name이 있으면 그 이름이 칸에 미리 들어 있다)
            PlayTimeGuestStart();
        }

        /// <summary>
        /// 타이틀의 「튜토리얼 건너뛰기」(Tab): 새 사람으로 시작하되 꿈 · 아침 · 등록 · 첫 정찰을 끝낸 상태로 바로 광장.
        /// 서버 · 협동 확인처럼 안내를 볼 틈이 없을 때. 저장은 쓰지 않는다 (체험 모드 그대로).
        /// </summary>
        private void SkipToTown()
        {
            BeginFestivalGuest();
            foreach (var flag in new[] { "pro:dream", "pro:start", "intro", "morning:" + Ui.JobKey(myJob), "pro:morning", "pro:registered", "pro:short",
                "pro:board", "q:clerk-0:accepted", "q:clerk-0:done", "q:born-1:accepted", "q:born-1:done", "pro:done" })
                TownProgress.Set(profile, flag);
            var first = QuestCatalog.Regions[0].Quests[0];
            if (!profile.ClearedQuests.Contains(first.Id))
                profile.ClearedQuests.Add(first.Id);
            ShowLobby();
        }

        /// <summary>출격 준비: 직업만 고른다. 의뢰는 첫 의뢰로 고정, Esc는 타이틀.</summary>
        private void ShowFestivalSetup()
        {
            quest = QuestCatalog.Regions[0].Quests[0];
            ClearScreens();
            ApplyBackground(Art.Get("Backgrounds/bg_guild_desk") != null ? "Backgrounds/bg_guild_desk" : "Backgrounds/bg_title");
            Sound.Music("bgm_guild");
            SetupScreen.Build(overlayLayer, profile, CurrentQuest, myJob, this, new SetupScreen.Actions
            {
                Pick = job => { myJob = job; profile.MainJob = job; },
                Go = StartBattle,
                EditDeck = () => ShowDeck(ShowFestivalSetup),
                ChangeQuest = () => Toast(L.T("festival.onlyFirst")),
                Back = FestivalRestart,
                Blocked = () => settingsOpen,
            });
        }

        /// <summary>정산 뒤 광장. 올가의 첫 대화는 지나갔고 보른의 정찰 의뢰는 받아 둔 것으로 — 이겼으면 보고만 남는다.</summary>
        private void FestivalToTown()
        {
            TownProgress.Set(profile, "intro");
            var born = TownData.Quest("born-1");
            if (born != null && !TownProgress.Accepted(profile, born))
                TownProgress.Set(profile, "q:" + born.Id + ":accepted");
            townMapId = "plaza";
            lobbyPos = new Vector2(1920, 690);
            lobbyFacing = 0;
            ShowLobby();
            // 올가 인트로를 건너뛰고 들어오므로 할 일을 알려 준다: 토스트 한 줄 + 핍이 한마디
            Toast(L.T("festival.townHint"));
            StartCoroutine(FestivalTownGreeting());
        }

        private IEnumerator FestivalTownGreeting()
        {
            yield return new WaitForSeconds(1.2f);
            if (!lobbyActive || dialogue != null)
                yield break;
            var pip = lobbyActors.FirstOrDefault(a => a.Npc != null && a.Npc.Key == "pip");
            if (pip != null)
            {
                pip.Facing = lobbyMe != null && lobbyMe.Pos.x < pip.Pos.x ? 1 : 2;
                LobbySay(pip, L.T("festival.pipHint"), 6f);
            }
        }

        /// <summary>협동 시연 노트북: -coophost면 방을 열고, -coopjoin이면 참가 화면(최근 방 목록)으로.</summary>
        private void FestivalCoopEntry()
        {
            if (HasArg("-coophost"))
            {
                quest = QuestCatalog.Regions[0].Quests[0];
                plazaBack = FestivalToTown;
                HostRoom();
                return;
            }
            string address = CoopJoinArg();
            if (address == null)
            {
                FestivalToTown();
                return;
            }
            if (address.Length > 0)
                joinAddress = address;
            plazaJoinTab = true;
            ShowPlazaFrom(FestivalToTown);
        }

        private bool FestivalCoopLaptop => festival && (HasArg("-coophost") || CoopJoinArg() != null);

        /// <summary>「처음부터」: 방·광장 연결을 끊고 타이틀로. 다음 아무 키가 새 사람이다.</summary>
        private void FestivalRestart() => FestivalRestart("menu");

        private void FestivalRestart(string reason)
        {
            PlayTimeGuestEnd(reason);
            LeaveCoop();
            LeavePlaza();
            ShowTitle();
        }

        /// <summary>입력이 5분 없으면 타이틀로 (타이틀에서는 세지 않는다). 마지막 15초는 화면 위에 남은 초를 띄운다.</summary>
        private void TickFestivalIdle()
        {
            if (!festival || atTitle)
            {
                HideIdleWarn();
                return;
            }
            if (AnyInput())
            {
                lastInputAt = Time.unscaledTime;
                HideIdleWarn();
                return;
            }
            float left = FestivalIdleSeconds - (Time.unscaledTime - lastInputAt);
            if (left <= 0)
            {
                HideIdleWarn();
                FestivalRestart("idle");
                return;
            }
            if (left <= FestivalWarnSeconds)
                ShowIdleWarn(Mathf.CeilToInt(left));
        }

        /// <summary>화면 위 가운데 띠: 「아무 키나 누르면 계속 · 12초」. 어떤 화면 위에서도 보이게 overlayLayer 맨 위.</summary>
        private void ShowIdleWarn(int seconds)
        {
            if (idleWarn == null)
            {
                idleWarn = Ui.Rect(overlayLayer, "IdleWarn");
                idleWarn.At(0.5f, 1, 0, -46, 620, 52);
                var plate = Ui.Plate(idleWarn, "Bg", 0.94f, 10, Ui.Ink, Ui.GoldDark);
                plate.rectTransform.Fill();
                plate.raycastTarget = false;
                plate.AddShadow(0.6f, 6);
                idleWarnText = Ui.Label(idleWarn, "", Ui.H3, Ui.GoldHi, TextAnchor.MiddleCenter, bold: true);
                idleWarnText.rectTransform.Fill();
                idleWarnText.raycastTarget = false;
                StartCoroutine(Pop(idleWarn));
            }
            idleWarn.SetAsLastSibling();
            idleWarnText.text = L.F("festival.idleWarn", seconds);
        }

        private void HideIdleWarn()
        {
            if (idleWarn != null)
                Destroy(idleWarn.gameObject);
            idleWarn = null;
            idleWarnText = null;
        }

        private static bool AnyInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.isPressed)
                return true;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.delta.ReadValue().sqrMagnitude > 0.5f || mouse.scroll.ReadValue().sqrMagnitude > 0.5f))
                return true;
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonNorth.isPressed || pad.buttonWest.isPressed
                || pad.leftStick.ReadValue().sqrMagnitude > 0.04f || pad.dpad.ReadValue().sqrMagnitude > 0.04f || pad.startButton.isPressed))
                return true;
            return false;
        }
    }
}
