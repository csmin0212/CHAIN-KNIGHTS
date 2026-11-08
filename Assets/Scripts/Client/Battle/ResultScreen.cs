using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 의뢰 결과 리링크풍. Docs/UI_목업_리링크.html ④를 1.2배로 옮겼다.
    /// 왼쪽 위 금빛 QUEST COMPLETE, 평가 마름모(C~S+)와 기록 · 평가 길, 오른쪽 추가 목표와 보수, 아래 네 사람 카드(MVP), 아래 키 안내.
    /// 전투 세션 없이 Data만으로 그려서 자동 촬영(-result)에서도 쓴다.
    /// </summary>
    public static class ResultScreen
    {
        public sealed class Hero
        {
            public Job Job;
            /// <summary>협력에서 사람이 맡은 자리면 그 사람 이름 (없으면 영웅 이름만).</summary>
            public string Player;
            public int Hp, MaxHp;
            /// <summary>준 피해 (모두 같은 잣대라 MVP도 이것으로 정한다).</summary>
            public int Damage;
            /// <summary>역할 기여 한 줄 (사제 회복, 수호자 받아 낸 피해). 없으면 null.</summary>
            public string RoleLabel;
            public int RoleValue;
            public bool Mvp;
        }

        public sealed class Data
        {
            public bool Victory;
            public string Quest;
            /// <summary>제목 옆 알약 (FIELD · DUNGEON · RAID · SPAR).</summary>
            public string Kind;
            public int Turns, Damage, BestChain;
            public bool AllAlive;
            /// <summary>「n턴 안에 끝내기」의 n. 의뢰마다 다르다 (QuestDef.TurnGoal).</summary>
            public int TurnGoal = ResultGrade.TurnGoal;
            public List<(string name, string amount)> Rewards = new List<(string, string)>();
            public List<Hero> Heroes = new List<Hero>();
            /// <summary>졌을 때 한두 줄 조언.</summary>
            public string Hint;
            /// <summary>내 대표의 한마디와 그 이름 (result.sayWin.{job} / result.sayLose.{job}). 비우면 없음.</summary>
            public string Say, SayWho;
            public Kit.KeyAction[] Actions;
            public Func<bool> Blocked;
            /// <summary>흐린 배경 (의뢰 일러스트). null이면 길드 홀 저녁(bg_result).</summary>
            public Sprite Backdrop;
        }

        public static void Build(Transform layer, Data data, MonoBehaviour host)
        {
            var dark = Ui.Rect(layer, "Night").gameObject.AddComponent<Image>();
            dark.color = Kit.Night;
            dark.rectTransform.Fill();
            Kit.Blurred(layer, data.Backdrop ?? Art.Get("Backgrounds/bg_result") ?? Art.Get("Backgrounds/bg_title"), 0.45f);

            int grade = ResultGrade.Grade(data.Victory, data.Turns, data.AllAlive, data.BestChain, data.TurnGoal);
            Title(layer, data, host);
            if (grade >= 0)
                Rank(layer, grade, host);
            Stats(layer, data, grade, host);
            Missions(layer, data);
            Rewards(layer, data);
            Say(layer, data, host);
            Cards(layer, data, host);
            Kit.KeyActions(layer, data.Blocked, data.Actions);
            if (data.Victory && data.Rewards.Count > 0)
                Sound.Play("sfx_reward", "sfx_button", 0.5f);
        }

        /// <summary>금빛 영문 제목 + 종류 알약과 의뢰 이름 + 아래 사라지는 실선.</summary>
        private static void Title(Transform layer, Data data, MonoBehaviour host)
        {
            var title = Kit.Label(layer, data.Victory ? "QUEST COMPLETE" : "QUEST FAILED", 77, Color.white, face: Kit.Face.Title, spacing: 4);
            title.enableVertexGradient = true;
            title.colorGradient = data.Victory
                ? new VertexGradient(Ui.Hex("#FFF4CF"), Ui.Hex("#FFF4CF"), Ui.Hex("#B5853E"), Ui.Hex("#B5853E"))
                : new VertexGradient(Ui.Hex("#F3D6CF"), Ui.Hex("#F3D6CF"), Ui.Hex("#8E3A2F"), Ui.Hex("#8E3A2F"));
            title.rectTransform.TopLeft(72, 34, 960, 96);
            host.StartCoroutine(Appear(title.rectTransform, 0f, -40, 0));

            float x = Mathf.Max(1056, 72 + Kit.Width(title) + 48);
            var kind = Kit.Label(layer, data.Kind, 14, Kit.Gold, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain, spacing: 15);
            float kindWidth = Kit.Width(kind) + 30;
            var pill = Ui.Rect(layer, "KindPill").gameObject.AddComponent<Image>();
            pill.sprite = KitArt.Outline((int)kindWidth, 22, 11, 2, filled: true);
            pill.color = Kit.Gold.WithAlpha(0.2f);
            pill.rectTransform.TopLeft(x, 77, kindWidth, 22);
            var edge = Ui.Rect(pill.transform, "Edge").gameObject.AddComponent<Image>();
            edge.sprite = KitArt.Outline((int)kindWidth, 22, 11, 1);
            edge.color = Kit.Gold.WithAlpha(0.5f);
            edge.rectTransform.Fill();
            kind.transform.SetParent(pill.transform, false);
            kind.rectTransform.Fill();
            Kit.Label(layer, data.Quest, 24, Kit.Dim).rectTransform.TopLeft(x + kindWidth + 12, 70, 700, 36);

            var rule = Kit.Fade(layer, "TitleRule", Color.white, (0, 0.75f), (0.7f, 0.15f), (1, 0));
            rule.rectTransform.TopLeft(72, 144, 1848, 1);
        }

        /// <summary>평가 등급 그림 파일 키: C·B·A·S·S+ → c·b·a·s·splus (Art/UI/rank_{key}.png, 에셋_목록 §12).</summary>
        public static string RankArtKey(int grade) => ResultGrade.Letters[grade].Replace("+", "plus").ToLowerInvariant();

        /// <summary>
        /// 평가 엠블럼. 그림(UI/rank_{c,b,a,s,splus})이 있으면 그 한 장을 300×300으로 세우고, 없으면 코드로 그린다
        /// (목업 .rank: 은빛 마름모, 진홍 리본, 큰 글자). 평가 길이 다 켜진 뒤 쾅 하고 내려앉는다.
        /// </summary>
        private static void Rank(Transform layer, int grade, MonoBehaviour host)
        {
            var root = Ui.Rect(layer, "Rank");
            root.At(0, 1, 234, -312, 300, 300);

            var art = Art.Get("UI/rank_" + RankArtKey(grade));
            if (art != null)
            {
                var glow = Ui.Rect(root, "Halo").gameObject.AddComponent<Image>();
                glow.sprite = KitArt.Glow;
                glow.color = (grade >= 3 ? Ui.Hex("#FFE2A0") : Ui.Hex("#AABEFF")).WithAlpha(0.5f);
                glow.raycastTarget = false;
                glow.rectTransform.At(0.5f, 0.5f, 0, 0, 400, 400);
                var emblem = Ui.Rect(root, "Emblem").gameObject.AddComponent<Image>();
                emblem.sprite = art;
                emblem.preserveAspect = true;
                emblem.raycastTarget = false;
                emblem.rectTransform.At(0.5f, 0.5f, 0, 0, 300, 300);
                host.StartCoroutine(Slam(root, 0.55f + 0.12f * 5));
                return;
            }

            var halo = Ui.Rect(root, "Halo").gameObject.AddComponent<Image>();
            halo.sprite = KitArt.Glow;
            halo.color = Ui.Hex("#AABEFF").WithAlpha(0.55f);
            halo.raycastTarget = false;
            halo.rectTransform.At(0.5f, 0.5f, 0, 0, 380, 380);
            var ring = Ui.Rect(root, "Ring").gameObject.AddComponent<Image>();
            ring.sprite = KitArt.Orb(Ui.Hex("#39406A"), Ui.Hex("#39406A"), Ui.Hex("#39406A"), true);
            ring.rectTransform.At(0.5f, 0.5f, 0, 0, 290, 290);
            var rim = Ui.Rect(root, "Rim").gameObject.AddComponent<Image>();
            rim.sprite = KitArt.Orb(Ui.Hex("#FFFFFF"), Ui.Hex("#E6E9F5"), Ui.Hex("#C7CCE0"), true);
            rim.rectTransform.At(0.5f, 0.5f, 0, 0, 280, 280);
            var shield = Ui.Rect(root, "Shield").gameObject.AddComponent<Image>();
            shield.sprite = KitArt.Orb(Ui.Hex("#F7F4FF"), Ui.Hex("#9DA7C7"), Ui.Hex("#5A6487"), true);
            shield.rectTransform.At(0.5f, 0.5f, 0, 0, 268, 268);

            var ribbon = Ui.Rect(root, "Ribbon").gameObject.AddComponent<Image>();
            ribbon.sprite = KitArt.Draw("ribbon", 128, 100, pen => pen.Fill(1f, 0, 0, 100, 0, 92, 50, 100, 100, 0, 100, 8, 50));
            ribbon.color = Ui.Hex("#B42A4C");
            ribbon.rectTransform.At(0.5f, 0.5f, 0, -84, 228, 36);

            string letter = ResultGrade.Letters[grade];
            string text = letter.EndsWith("+") ? $"{letter.TrimEnd('+')}<size=60%><voffset=0.55em>+</voffset></size>" : letter;
            var label = Kit.Label(root, text, 132, Ui.Hex("#3D2B78"), TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain);
            label.rectTransform.At(0.5f, 0.5f, 0, 8, 300, 160);

            foreach (Transform child in root)
                child.GetComponent<Graphic>().raycastTarget = false;
            host.StartCoroutine(Slam(root, 0.55f + 0.12f * 5));
        }

        /// <summary>걸린 턴 · 준 피해, 평가 길 (C → S+), 최대 체인 (목업 .rstats).</summary>
        private static void Stats(Transform layer, Data data, int grade, MonoBehaviour host)
        {
            float left = grade >= 0 ? 456 : 84;
            float chainY = grade >= 0 ? 392 : 300;
            var rows = new (string key, string value, int count)[]
            {
                (L.T("result.turns"), L.F("result.turnsShort", data.Turns), 0),
                (L.T("result.damage"), null, data.Damage),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var (key, value, count) = rows[i];
                float y = 180 + i * 50;
                Kit.Label(layer, key, 24, Kit.Dim).rectTransform.TopLeft(left, y, 240, 48);
                var v = Kit.Label(layer, value ?? "0", 36, Kit.Text);
                v.rectTransform.TopLeft(left + 240, y - 2, 520, 50);
                if (value == null)
                    host.StartCoroutine(CountUp(v, count, 0.2f));
            }

            // 평가 길: 가로 선 위 마름모 다섯 개, 이룬 단계까지 하늘색으로 차례로 켜진다 (진 판에는 없다)
            var track = Ui.Rect(layer, "Track");
            track.gameObject.SetActive(grade >= 0);
            track.TopLeft(left, 282, 768, 84);
            var line = Kit.Fade(track, "Line", Color.white, (0, 1), (1, 1));
            line.rectTransform.TopLeft(24, 39, 720, 4);
            line.color = Ui.Hex("#9DE0C3");
            for (int i = 0; i < ResultGrade.Letters.Length; i++)
            {
                var node = Ui.Rect(track, "Node");
                node.TopLeft(24 + i * 144 - 7, 13, 58, 58);
                var glow = Ui.Rect(node, "Glow").gameObject.AddComponent<Image>();
                glow.sprite = KitArt.Glow;
                glow.color = Kit.Cyan.WithAlpha(0);
                glow.raycastTarget = false;
                glow.rectTransform.At(0.5f, 0.5f, 0, 0, 90, 90);
                Kit.Diamond(node, "Edge", Color.white, 41);
                var fill = Kit.Diamond(node, "Fill", Ui.Hex("#2A3550"), 37);
                Kit.Label(node, ResultGrade.Letters[i], 18, Color.white, TextAlignmentOptions.Center, Kit.Face.Title).rectTransform.Fill();
                if (i <= grade)
                    host.StartCoroutine(LightNode(fill, glow, 0.55f + 0.12f * i));
            }

            Kit.Label(layer, L.T("result.bestChain"), 26, Kit.Cyan).rectTransform.TopLeft(left, chainY, 200, 70);
            var chain = Kit.Label(layer, $"{data.BestChain}<space=0.35em>CHAIN", 77, Ui.Hex("#E8F8FF"), face: Kit.Face.Title, look: Kit.Look.Glow);
            chain.fontStyle = FontStyles.Italic;
            chain.rectTransform.TopLeft(left + 200, chainY - 20, 560, 96);

            if (!data.Victory && !string.IsNullOrEmpty(data.Hint))
            {
                var hint = Kit.Label(layer, data.Hint, 21, Ui.Hex("#F3C9BF"), TextAlignmentOptions.TopLeft);
                hint.textWrappingMode = TextWrappingModes.Normal;
                hint.lineSpacing = 18;
                hint.rectTransform.TopLeft(84, 420, 1180, 160);
            }
        }

        /// <summary>네 사람 카드 바로 위, 내 대표의 한마디: 금빛 이름 + 「말」. 조언 글과 카드 사이 한 줄.</summary>
        private static void Say(Transform layer, Data data, MonoBehaviour host)
        {
            if (string.IsNullOrEmpty(data.Say))
                return;
            string who = string.IsNullOrEmpty(data.SayWho) ? "" : $"<color=#E0B64A>{data.SayWho}</color>  ";
            var line = Kit.Label(layer, who + "「" + data.Say + "」", 24, Kit.Text, TextAlignmentOptions.MidlineLeft);
            line.rectTransform.TopLeft(84, 586, 1200, 40);
            host.StartCoroutine(Appear(line.rectTransform, 0.9f, -30, 0));
        }

        /// <summary>오른쪽 추가 목표 세 개 (목업 .missions): 이룬 것은 초록 체크, 못 이룬 것은 빈 칸.</summary>
        private static void Missions(Transform layer, Data data)
        {
            const float x = 1332, w = 516;
            Header(layer, L.T("result.missions"), x, 180, w);
            var met = ResultGrade.Missions(data.Turns, data.AllAlive, data.BestChain, data.TurnGoal);
            var names = new[]
            {
                L.F("result.mission.chain", ResultGrade.ChainGoal),
                L.T("result.mission.alive"),
                L.F("result.mission.turns", data.TurnGoal),
            };
            for (int i = 0; i < names.Length; i++)
            {
                float y = 228 + i * 44;
                bool done = data.Victory && met[i];
                var box = Ui.Rect(layer, "Check").gameObject.AddComponent<Image>();
                box.sprite = KitArt.Outline(31, 31, 4, 2, filled: done);
                box.color = done ? Ui.Hex("#3FAE6A") : Color.white.WithAlpha(0.45f);
                box.raycastTarget = false;
                box.rectTransform.TopLeft(x, y + 4, 31, 31);
                if (done)
                {
                    var tick = Ui.Rect(box.transform, "Tick").gameObject.AddComponent<Image>();
                    tick.sprite = KitArt.Icon("check");
                    tick.raycastTarget = false;
                    tick.rectTransform.Fill();
                }
                Kit.Label(layer, names[i], 24, done ? Kit.Text : Kit.Dim).rectTransform.TopLeft(x + 48, y, w - 48, 40);
            }
        }

        /// <summary>추가 목표 아래 보수 (이름은 흐리게 왼쪽, 양은 금색 오른쪽). 다섯 줄까지.</summary>
        private static void Rewards(Transform layer, Data data)
        {
            const float x = 1332, w = 516;
            Header(layer, L.T("result.reward"), x, 384, w);
            if (data.Rewards.Count == 0)
            {
                Kit.Label(layer, L.T("result.noRewardLine"), 22, Kit.Dim).rectTransform.TopLeft(x, 428, w, 34);
                return;
            }
            for (int i = 0; i < data.Rewards.Count && i < 5; i++)
            {
                float y = 428 + i * 38;
                var (name, amount) = data.Rewards[i];
                Kit.Label(layer, name, 22, Kit.Dim).rectTransform.TopLeft(x, y, w - 160, 34);
                Kit.Label(layer, amount, 26, Kit.Gold, TextAlignmentOptions.MidlineRight).rectTransform.TopLeft(x + w - 240, y - 2, 240, 38);
            }
        }

        /// <summary>가운데 정렬 소제목 + 아래 가는 선 (목업 .missions .h).</summary>
        private static void Header(Transform layer, string text, float x, float y, float w)
        {
            Kit.Label(layer, text, 23, Kit.Dim, TextAlignmentOptions.Center).rectTransform.TopLeft(x, y, w, 32);
            var rule = Kit.Fade(layer, "HeaderRule", Color.white, (0, 0.35f), (1, 0.35f));
            rule.rectTransform.TopLeft(x, y + 38, w, 1);
        }

        /// <summary>아래 네 사람 카드 (목업 .rcards): 이름, 기여, 웃는(진 날은 곤란한) 전신, HP와 직업. MVP는 하늘빛 테두리와 금 마름모.</summary>
        private static void Cards(Transform layer, Data data, MonoBehaviour host)
        {
            const float left = 72, bottom = 84, h = 360, gap = 26;
            float w = (1920 - left * 2 - gap * 3) / 4;
            for (int i = 0; i < data.Heroes.Count && i < 4; i++)
            {
                var hero = data.Heroes[i];
                var card = Ui.Rect(layer, "Card:" + hero.Job);
                card.BottomLeft(left + i * (w + gap), bottom, w, h);

                if (hero.Mvp)
                {
                    var glow = Ui.Rect(card, "Glow").gameObject.AddComponent<Image>();
                    glow.sprite = KitArt.Glow;
                    glow.color = Kit.Cyan.WithAlpha(0.35f);
                    glow.raycastTarget = false;
                    glow.rectTransform.Fill();
                    glow.rectTransform.offsetMin = new Vector2(-60, -60);
                    glow.rectTransform.offsetMax = new Vector2(60, 60);
                }
                var window = Ui.Rect(card, "Window").gameObject.AddComponent<Image>();
                window.color = Ui.Hex("#0C1424").WithAlpha(0.7f);
                window.raycastTarget = false;
                window.rectTransform.Fill();
                window.gameObject.AddComponent<RectMask2D>();

                string key = Ui.JobKey(hero.Job);
                var art = Art.Get($"Characters/arthur_full_{key}_{(data.Victory ? "smile" : "trouble")}") ?? Art.Get($"Characters/arthur_full_{key}");
                if (art != null)
                {
                    var figure = Ui.Rect(window.transform, "Figure").gameObject.AddComponent<Image>();
                    figure.sprite = art;
                    figure.raycastTarget = false;
                    float fh = 396, fw = fh * art.rect.width / art.rect.height;
                    figure.rectTransform.anchorMin = figure.rectTransform.anchorMax = new Vector2(0.5f, 1);
                    figure.rectTransform.pivot = new Vector2(0.5f, 1);
                    figure.rectTransform.anchoredPosition = new Vector2(0, -12);
                    figure.rectTransform.sizeDelta = new Vector2(fw, fh);
                    if (hero.Hp <= 0)
                        figure.color = new Color(0.4f, 0.4f, 0.46f, 1);
                }

                var band = Kit.Fade(window.transform, "NameBand", Color.black, (0, 0), (0.5f, 0.6f), (1, 0));
                band.rectTransform.TopLeft(0, 0, w, 38);
                string name = string.IsNullOrEmpty(hero.Player) ? L.T("hero." + key) : $"{hero.Player} <size=72%><color=#B8C0CD>{L.T("hero." + key)}</color></size>";
                Kit.Fit(Kit.Label(window.transform, name, 23, Kit.Text, TextAlignmentOptions.Center), 16).rectTransform.TopLeft(0, 0, w, 38);

                Kit.Label(window.transform, L.T("result.contrib.damage"), 17, Kit.Gold).rectTransform.TopLeft(17, 77, 300, 24);
                var contrib = Kit.Label(window.transform, "0", 26, Color.white);
                contrib.rectTransform.TopLeft(17, 101, 300, 34);
                host.StartCoroutine(CountUp(contrib, hero.Damage, 0.3f + 0.08f * i));
                if (hero.RoleLabel != null)
                {
                    Kit.Label(window.transform, hero.RoleLabel, 17, Kit.Hp).rectTransform.TopLeft(17, 143, 300, 24);
                    var role = Kit.Label(window.transform, "0", 22, Ui.Hex("#D9F5D3"));
                    role.rectTransform.TopLeft(17, 165, 300, 30);
                    host.StartCoroutine(CountUp(role, hero.RoleValue, 0.4f + 0.08f * i));
                }

                var foot = Kit.FadeUp(window.transform, "Foot", Kit.Night, (0, 0.95f), (0.6f, 0.95f), (1, 0));
                foot.rectTransform.Fill(0, 0, 1, 0);
                foot.rectTransform.offsetMax = new Vector2(0, 110);
                string hp = hero.Hp > 0
                    ? $"<color=#9BE38F>HP {hero.Hp:N0}</color><size=80%><color=#C9EEC2> / {hero.MaxHp:N0}</color></size>"
                    : $"<color=#E2735A>{L.T("result.down")}</color>";
                Kit.Label(window.transform, hp, 22, Kit.Text, TextAlignmentOptions.Center).rectTransform.BottomLeft(0, 46, w, 30);
                Kit.Fade(window.transform, "FootRule", Color.white.WithAlpha(0.2f), (0, 1), (1, 1)).rectTransform.TopLeft(20, h - 42, w - 40, 1);
                Kit.Label(window.transform, CardText.JobName(hero.Job), 19, Kit.Text, TextAlignmentOptions.Center).rectTransform.BottomLeft(0, 8, w, 30);

                var edge = Ui.Rect(card, "Edge").gameObject.AddComponent<Image>();
                edge.sprite = KitArt.Outline(Mathf.RoundToInt(w), (int)h, 1, hero.Mvp ? 2 : 1);
                edge.color = hero.Mvp ? Ui.Hex("#DFF6FF") : Kit.Gold.WithAlpha(0.6f);
                edge.raycastTarget = false;
                edge.rectTransform.Fill();

                if (hero.Mvp)
                {
                    var badge = Ui.Rect(card, "Mvp");
                    badge.TopLeft(-12, -17, 89, 89);
                    var rim = Ui.Rect(badge, "Rim").gameObject.AddComponent<Image>();
                    rim.sprite = KitArt.Orb(Color.white, Color.white, Ui.Hex("#FFF2B8"), true);
                    rim.rectTransform.Fill(0.08f, 0.08f, 0.92f, 0.92f);
                    var gem = Ui.Rect(badge, "Gem").gameObject.AddComponent<Image>();
                    gem.sprite = KitArt.Orb(Ui.Hex("#FFF2B8"), Ui.Hex("#E2B04F"), Ui.Hex("#B07A25"), true);
                    gem.rectTransform.Fill(0.11f, 0.11f, 0.89f, 0.89f);
                    Kit.Label(badge, "MVP", 22, Ui.Hex("#5A3410"), TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Plain).rectTransform.Fill();
                    rim.raycastTarget = gem.raycastTarget = false;
                }
                host.StartCoroutine(Appear(card, 0.15f + 0.07f * i, 0, -40));
            }
        }

        // ───────────── 연출 ─────────────

        private static IEnumerator Appear(RectTransform rect, float delay, float dx, float dy)
        {
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            var end = rect.anchoredPosition;
            rect.anchoredPosition = end + new Vector2(dx, dy);
            yield return new WaitForSecondsRealtime(delay);
            yield return Anim.Tween(0.32f, t =>
            {
                if (rect == null)
                    return;
                float k = Anim.Ease(t);
                group.alpha = k;
                rect.anchoredPosition = end + new Vector2(dx, dy) * (1 - k);
            });
        }

        private static IEnumerator CountUp(TextMeshProUGUI label, int value, float delay)
        {
            label.text = "0";
            yield return new WaitForSecondsRealtime(delay);
            yield return Anim.Tween(0.6f, t =>
            {
                if (label != null)
                    label.text = Mathf.RoundToInt(value * Anim.Ease(t)).ToString("N0");
            });
        }

        private static IEnumerator LightNode(Image fill, Image glow, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            Sound.Play("sfx_chain", "sfx_button", 0.3f);
            yield return Anim.Tween(0.18f, t =>
            {
                if (fill == null)
                    return;
                fill.color = Color.Lerp(Ui.Hex("#2A3550"), Ui.Hex("#6CC3E6"), t);
                glow.color = Kit.Cyan.WithAlpha(0.8f * t);
            });
        }

        /// <summary>평가 마름모: 크게 투명하게 있다가 제자리로 쾅.</summary>
        private static IEnumerator Slam(RectTransform rank, float delay)
        {
            var group = rank.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            yield return new WaitForSecondsRealtime(delay);
            Sound.Play("sfx_stamp", "sfx_critical", 0.6f);
            yield return Anim.Tween(0.22f, t =>
            {
                if (rank == null)
                    return;
                group.alpha = t;
                rank.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, t);
            });
            if (rank != null)
                yield return Anim.Punch(rank, 0.06f, 0.18f);
        }
    }
}
