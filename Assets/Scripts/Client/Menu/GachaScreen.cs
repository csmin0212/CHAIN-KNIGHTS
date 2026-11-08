using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.Battle;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using ChainKnights.Core.Profile;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 카드 뽑기 (길드 보급) 리링크풍. 상자가 흔들리고(★5가 있으면 금빛으로 더 세게) 열리면, 카드가 뒷면으로 날아가 자리 잡고
    /// 한 장씩 뒤집힌다. ★4 이상은 빛이 터진다. 왼쪽은 수량 띠와 접수원 한마디, 오른쪽은 보급 안내 유리 판,
    /// 오른쪽 아래 붉은 띠가 결정 (규칙 VIII), 맨 아래 키 안내줄.
    /// </summary>
    public sealed class GachaScreen
    {
        private const float CardWidth = 160, CardHeight = 224;
        private const float LeftX = 41, LeftWidth = 320, PanelX = 1480, PanelWidth = 400, PanelHeight = 700;
        private const int GoWidth = 440, GoHeight = 74;

        private readonly PlayerProfile profile;
        private readonly MonoBehaviour host;
        private readonly Action<string> toast;
        private readonly Action onBack;
        private readonly IBattleRandom random = new SeededBattleRandom(Environment.TickCount);

        private Transform layer;
        private RectTransform chest, glow, table, fx, wallet;
        private Image glowImage, goBand;
        private RectTransform tabs;
        private int pullCount = GuildSupply.TenPull;
        private TextMeshProUGUI goLabel, goDetail, receipt, receiptSummary;
        private TextMeshProUGUI hint;
        private bool busy;
        public bool IsBusy => busy;

        public GachaScreen(PlayerProfile profile, MonoBehaviour host, Action<string> toast, Action onBack)
        {
            this.profile = profile;
            this.host = host;
            this.toast = toast;
            this.onBack = onBack;
        }

        public void Build(Transform layer)
        {
            this.layer = layer;
            Kit.Blurred(layer, Art.Get("Backgrounds/bg_guild_desk") ?? Art.Get("Backgrounds/bg_title"), 0.5f);
            // 상자와 카드가 놓이는 바닥: 아래쪽을 어둡게
            Kit.FadeUp(layer, "Stage", Kit.Night, (0, 0.85f), (0.6f, 0f), (1, 0)).rectTransform.Fill();
            Kit.TitleBlock(layer, L.T("supply.title"), null);

            // 왼쪽: 수량 띠 + 접수원 한마디
            tabs = Ui.Rect(layer, "SupplyTabs");
            tabs.TopLeft(LeftX, 176, LeftWidth, 170);
            RefreshTabs();
            // 접수원 쪽지(「10장 보급 · ★4 이상 1장 확정」)는 탭과 아래 줄이 이미 말하는 것이라 뺐다 (2026-11-08)

            // 가운데: 보급 상자와 뒤의 빛
            glow = Ui.Rect(layer, "Glow");
            glow.At(0.5f, 0.5f, -80, 90, 520, 520);
            glowImage = glow.gameObject.AddComponent<Image>();
            glowImage.raycastTarget = false;
            if (!Art.TryApply(glowImage, "Gacha/gacha_glow", Color.white.WithAlpha(0.55f)))
            {
                glowImage.sprite = KitArt.Glow;
                glowImage.color = Kit.Gold.WithAlpha(0.35f);
            }
            chest = Ui.Rect(layer, "Chest");
            chest.At(0.5f, 0.5f, -80, 60, 320, 320);
            var chestImage = chest.gameObject.AddComponent<Image>();
            chestImage.raycastTarget = false;
            if (!Art.TryApply(chestImage, "Gacha/gacha_chest", Color.white))
            {
                chestImage.sprite = UiSprites.Rounded(6);
                chestImage.type = Image.Type.Sliced;
                chestImage.color = Ui.GoldDark;
            }
            chestImage.AddShadow(0.6f, 8);

            Rates(layer);

            table = Ui.Rect(layer, "Table");
            table.TopLeft(400, 200, 1040, 640);
            hint = Kit.Label(table, "", 24, Kit.Dim, TextAlignmentOptions.Center);
            hint.rectTransform.Fill(0, 0, 1, 0);
            hint.rectTransform.offsetMin = new Vector2(0, -72);
            hint.rectTransform.offsetMax = new Vector2(0, -32);

            GoBand(layer);
            fx = Ui.Rect(layer, "Fx").Fill();

            Kit.KeyActions(layer, () => busy,
                new Kit.KeyAction { Cap = "Q", Key = Key.Q, Run = () => PickCount(1) },
                new Kit.KeyAction { Cap = "E", Label = L.T("supply.keyCount"), Key = Key.E, Run = () => PickCount(GuildSupply.TenPull) },
                new Kit.KeyAction { Cap = "Esc", Label = L.T("setup.keyBack"), Key = Key.Escape, Run = () => { if (!busy) onBack(); } },
                new Kit.KeyAction { Cap = "Enter", Label = L.T("supply.go"), Key = Key.Enter, Primary = true, Run = () => Pull(pullCount) });
            RefreshWallet();
        }

        private void PickCount(int count)
        {
            if (busy || pullCount == count)
                return;
            pullCount = count;
            Sound.Play("sfx_card_flip", "sfx_button", 0.3f);
            RefreshTabs();
            RefreshWallet();
        }

        /// <summary>수량 띠 두 개 (덱 편성의 직업 띠와 같은 모양): 고른 것은 하늘색.</summary>
        private void RefreshTabs()
        {
            Ui.Clear(tabs);
            int row = 0;
            foreach (int count in new[] { 1, GuildSupply.TenPull })
            {
                int value = count;
                bool on = pullCount == count;
                var band = Ui.Rect(tabs, "Count").gameObject.AddComponent<Image>();
                band.sprite = KitArt.Chevron((int)LeftWidth, 74, 22, (0, 1f), (0.6f, 0.7f), (1, 0.15f));
                band.color = on ? Kit.Sky.WithAlpha(0.85f) : Kit.Navy.WithAlpha(0.88f);
                band.rectTransform.TopLeft(0, row * 84, LeftWidth, 74);
                Kit.Fade(band.transform, "Top", on ? Color.white : Kit.Edge.WithAlpha(0.45f), (0, 1), (1, 0)).rectTransform.TopLeft(22, 0, LeftWidth - 22, 1);
                // 한국어는 「10장 보급   ★4 보장」을 나란히, 긴 언어(영어)는 제목 아래 한 줄로
                bool stack = L.Language != "ko";
                var title = Kit.Fit(Kit.Label(band.transform, L.F("supply.count", count), 28, Color.white, look: on ? Kit.Look.Glow : Kit.Look.Shadow), 20);
                title.rectTransform.TopLeft(48, stack ? 4 : 0, LeftWidth - 60, stack ? 40 : 74);
                string note = count == GuildSupply.TenPull ? L.T("supply.tenShort") : L.F("supply.costShort", count * GuildSupply.TokensPerPull);
                var noteLabel = Kit.Fit(Kit.Label(band.transform, note, stack ? 15 : 17, on ? Ui.Hex("#EAF8FF") : Kit.Dim, stack ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain), 12);
                if (stack) noteLabel.rectTransform.TopLeft(50, 42, LeftWidth - 80, 26);
                else noteLabel.rectTransform.TopRight(24, 0, 200, 74);
                var press = band.gameObject.AddComponent<KitPress>();
                press.Label = title;
                press.Rest = title.color;
                press.Hover = on ? title.color : Kit.Cyan;
                press.Run = () => PickCount(value);
                row++;
            }
        }

        /// <summary>접수원 한마디 (유리 판 + 마름모 얼굴).</summary>
        private void Clerk(Transform layer)
        {
            const float y = 370, h = 150;
            var note = Kit.Glass(layer, "ClerkNote", LeftWidth, h);
            note.rectTransform.TopLeft(LeftX, y, LeftWidth, h);
            var face = Kit.DiamondPortrait(note.transform, Art.Get("Characters/npc_clerk_bust_smile") ?? Art.Get("Characters/npc_clerk_bust"), 58, false);
            face.TopLeft(24, 22, 58, 58);
            Kit.Label(note.transform, L.T("name.clerk").Split('·')[0].Trim(), 20, Kit.Gold).rectTransform.TopLeft(110, 14, LeftWidth - 124, 30);
            var text = Kit.Label(note.transform, L.T("supply.tenNote").Replace("\n", " "), 19, Kit.Text, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.lineSpacing = 10;
            text.rectTransform.TopLeft(110, 48, LeftWidth - 128, h - 56);
        }

        /// <summary>오른쪽 아래 결정 띠 (붉은 밀랍색) + 그 왼쪽에 수량 · 비용 · 보장 한 줄. 증표가 모자라면 흐리게.</summary>
        private void GoBand(Transform layer)
        {
            goBand = Ui.Rect(layer, "GoBand").gameObject.AddComponent<Image>();
            goBand.sprite = KitArt.Chevron(GoWidth, GoHeight, 30, (0, 0.85f), (1, 1));
            goBand.rectTransform.BottomRight(0, 102, GoWidth, GoHeight);
            Kit.Fade(goBand.transform, "Top", Color.white, (0, 0.6f), (1, 0.2f)).rectTransform.TopLeft(30, 0, GoWidth - 30, 1);
            goLabel = Kit.Fit(Kit.Label(goBand.transform, L.T("supply.go"), 34, Color.white, face: Kit.Face.Bold), 24);
            goLabel.rectTransform.TopLeft(80, 0, 260, GoHeight);
            Kit.Label(goBand.transform, "SUPPLY", 20, Color.white.WithAlpha(0.75f), TextAlignmentOptions.MidlineRight, Kit.Face.Title, Kit.Look.Plain, spacing: 24)
                .rectTransform.TopRight(56, 0, 160, GoHeight);
            var press = goBand.gameObject.AddComponent<KitPress>();
            press.Label = goLabel;
            press.Rest = Color.white;
            press.Hover = Ui.Hex("#FFE6B0");
            press.Run = () => Pull(pullCount);
            goDetail = Kit.Label(layer, "", 21, Kit.Text, TextAlignmentOptions.MidlineRight);
            goDetail.rectTransform.BottomRight(GoWidth + 16, 102, 760, GoHeight);
        }

        private void RefreshWallet()
        {
            if (wallet != null)
                UnityEngine.Object.Destroy(wallet.gameObject);
            wallet = Kit.Wallet(layer,
                (Kit.Coin.Renown, profile.Renown.ToString("N0"), false),
                (Kit.Coin.Token, profile.Tokens.ToString("N0"), true));
            int cost = pullCount * GuildSupply.TokensPerPull;
            bool enough = profile.Tokens >= cost;
            goBand.color = enough && !busy ? Kit.Wax : Ui.Hex("#4A3433");
            string line = L.F("supply.pullLine", pullCount, cost).Trim();
            goDetail.text = enough
                ? $"{line}  <color=#B8C0CD>·  {(pullCount == GuildSupply.TenPull ? L.T("supply.guarantee") : L.T("supply.single"))}</color>"
                : $"{line}  <color=#F3A79C>·  {L.T("supply.short")}</color>";
        }

        /// <summary>오른쪽 유리 판: 보급 확률과 이번에 지급받은 카드 정산.</summary>
        private void Rates(Transform layer)
        {
            var plate = Kit.Glass(layer, "SupplyLedger", PanelWidth, PanelHeight);
            plate.rectTransform.TopLeft(PanelX, 168, PanelWidth, PanelHeight);
            Kit.Label(plate.transform, L.T("supply.guide"), 28, Kit.Text).rectTransform.TopLeft(20, 10, PanelWidth - 40, 44);
            Heading(plate.transform, L.T("supply.rates"), 64);
            var rows = new[]
            {
                ("★★★★★", $"{GuildSupply.FiveStarRate:P0}", Ui.Hex("#FFE9A8")),
                ("★★★★", $"{GuildSupply.FourStarRate:P0}", Kit.Gold),
                ("★★★", $"{1 - GuildSupply.FiveStarRate - GuildSupply.FourStarRate:P0}", Kit.Dim),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                Kit.Label(plate.transform, rows[i].Item1, 22, rows[i].Item3).rectTransform.TopLeft(20, 112 + i * 38, 220, 34);
                Kit.Label(plate.transform, rows[i].Item2, 24, Kit.Text, TextAlignmentOptions.MidlineRight).rectTransform.TopRight(20, 112 + i * 38, 140, 34);
            }
            var pool = Kit.Label(plate.transform, L.F("supply.pool", GuildSupply.Pool.Count), 17, Kit.Dim, look: Kit.Look.Plain);
            pool.rectTransform.TopLeft(20, 232, PanelWidth - 40, 28);
            Heading(plate.transform, L.T("supply.receipt"), 284);
            receiptSummary = Kit.Label(plate.transform, "", 21, Kit.Gold);
            receiptSummary.rectTransform.TopLeft(20, 330, PanelWidth - 40, 32);
            receipt = Kit.Label(plate.transform, L.T("supply.receiptEmpty"), 19, Kit.Dim, TextAlignmentOptions.TopLeft, look: Kit.Look.Plain);
            receipt.textWrappingMode = TextWrappingModes.Normal;
            receipt.lineSpacing = 14;
            receipt.rectTransform.TopLeft(20, 368, PanelWidth - 40, PanelHeight - 380);
        }

        /// <summary>판 안 소제목: 하늘색 글자 + 아래 사라지는 실선.</summary>
        private static void Heading(Transform parent, string text, float y)
        {
            Kit.Label(parent, text, 20, Kit.Cyan).rectTransform.TopLeft(20, y, PanelWidth - 40, 30);
            Kit.Hairline(parent, 20, y + 34, PanelWidth - 40, 0.45f);
        }

        // ───────────────────────── 뽑기 ─────────────────────────

        /// <summary>count장 뽑기 (버튼, 그리고 확인용 자동 스크린샷이 부른다).</summary>
        public void Pull(int count)
        {
            if (busy)
                return;
            var results = GuildSupply.Pull(profile, count, random);
            if (results == null)
            {
                toast(L.F("supply.shortDetail", profile.Tokens, count * GuildSupply.TokensPerPull));
                return;
            }
            ProfileStore.Save(profile);
            host.StartCoroutine(Open(results));
        }

        private IEnumerator Open(List<SupplyResult> results)
        {
            busy = true;
            RefreshTabs();
            Ui.Clear(table);
            RefreshWallet();

            // 1) 상자가 흔들린다. 가장 높은 성이 높을수록 빛이 밝고 오래, 세게 흔들린다 (★5는 금빛).
            int best = results.Max(r => CardCatalog.Get(r.CardId).Rarity);
            var glowColor = best >= 5 ? Ui.GoldHi : best >= 4 ? Color.white : Ui.Hex("#9DB7D6");
            float shakeTime = best >= 5 ? 1.1f : best >= 4 ? 0.8f : 0.55f;
            float strength = best >= 5 ? 16 : 9;
            Sound.Play("sfx_card_flip", "sfx_card_play", 0.7f);
            var chestHome = chest.anchoredPosition;
            for (float t = 0; t < shakeTime; t += Time.deltaTime)
            {
                float k = t / shakeTime;
                chest.anchoredPosition = chestHome + new Vector2(Mathf.Sin(t * 60) * strength * k, 0);
                glow.localScale = Vector3.one * (1 + 0.25f * k);
                glowImage.color = glowColor.WithAlpha(0.5f + 0.5f * k);
                yield return null;
            }
            chest.anchoredPosition = chestHome;

            // 2) 열림: 빛이 터진다
            Sound.Play(best >= 5 ? "sfx_victory" : "sfx_critical");
            Burst(chest, "Effects/fx_critical", glowColor, 520);
            if (best >= 4)
                host.StartCoroutine(Veil(best >= 5 ? Ui.GoldHi : Color.white));
            yield return new WaitForSeconds(0.25f);

            // 3) 뒷면으로 날아가 자리 잡기
            var slots = new List<RectTransform>();
            for (int i = 0; i < results.Count; i++)
            {
                var slot = Ui.Rect(table, "Slot");
                slot.At(0.5f, 0.5f, 0, 0, CardWidth, CardHeight);
                var back = CardWidget.BuildBack(slot, CardWidth, CardHeight);
                back.At(0.5f, 0.5f, 0, 0, CardWidth, CardHeight);
                slot.position = chest.position;
                var target = SlotPosition(i, results.Count);
                var start = slot.anchoredPosition;
                slot.localScale = Vector3.one * 0.3f;
                slots.Add(slot);
                host.StartCoroutine(Anim.Tween(0.32f, t =>
                {
                    slot.anchoredPosition = Vector2.Lerp(start, target, t) + new Vector2(0, 120 * Mathf.Sin(t * Mathf.PI));
                    slot.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, t);
                    slot.localEulerAngles = new Vector3(0, 0, 360 * (1 - t));
                }));
                yield return new WaitForSeconds(0.05f);
            }
            yield return new WaitForSeconds(0.45f);

            // 4) 한 장씩 뒤집기
            for (int i = 0; i < results.Count; i++)
            {
                var result = results[i];
                var def = CardCatalog.Get(result.CardId);
                var slot = slots[i];
                Sound.Play("sfx_card_flip", "sfx_card_play", 0.6f);
                yield return Anim.Flip(slot, () => ShowFace(slot, def, result), 0.22f);
                if (def.Rarity >= 4)
                {
                    Burst(slot, "Effects/fx_critical", def.Rarity >= 5 ? Ui.GoldHi : Color.white, def.Rarity >= 5 ? 360 : 260);
                    Sound.Play("sfx_critical", volume: def.Rarity >= 5 ? 1f : 0.6f);
                    host.StartCoroutine(Anim.Punch(slot, 0.12f, 0.25f));
                    yield return new WaitForSeconds(def.Rarity >= 5 ? 0.45f : 0.2f);
                }
                yield return new WaitForSeconds(results.Count > 1 ? 0.1f : 0.3f);
            }

            // 5) 제일 좋은 카드가 한 걸음 앞으로 (★4 이상일 때). 나머지는 살짝 물러난다
            if (best >= 4 && results.Count > 1)
            {
                int bestAt = results.FindIndex(r => CardCatalog.Get(r.CardId).Rarity == best);
                var homes = slots.Select(x => x.anchoredPosition).ToList();
                Sound.Play("sfx_reward", "sfx_buff", 0.7f);
                yield return Anim.Tween(0.3f, t =>
                {
                    float e = 1 - Mathf.Pow(1 - t, 3);
                    for (int i = 0; i < slots.Count; i++)
                    {
                        bool star = i == bestAt;
                        slots[i].localScale = Vector3.one * Mathf.Lerp(1f, star ? 1.14f : 0.95f, e);
                        slots[i].anchoredPosition = homes[i] + new Vector2(0, (star ? 34 : -10) * e);
                    }
                    slots[bestAt].SetAsLastSibling();
                });
                Burst(slots[bestAt], "Effects/fx_critical", best >= 5 ? Ui.GoldHi : Color.white, 420);
            }

            int newCount = results.Count(r => r.IsNew);
            int renown = results.Sum(r => r.Renown);
            receiptSummary.text = renown > 0 ? L.F("supply.summaryBoth", newCount, renown) : L.F("supply.summaryNew", newCount);
            glow.localScale = Vector3.one;
            glowImage.color = Color.white.WithAlpha(0.55f);
            busy = false;
            RefreshTabs();
            receipt.text = string.Join("\n", results.Select(r =>
                $"{CardCatalog.Get(r.CardId).Name}  ·  {(r.IsNew ? L.T("supply.newCard") : L.F("supply.dup", r.Renown))}"));
            receipt.color = Kit.Text;
            RefreshWallet();
        }

        /// <summary>10장은 5×2, 1장은 가운데.</summary>
        private static Vector2 SlotPosition(int index, int count)
        {
            if (count == 1)
                return new Vector2(0, 30);
            int columns = 5;
            float x = (index % columns - (columns - 1) / 2f) * 196;
            float y = index / columns == 0 ? 150 : -120;
            return new Vector2(x, y);
        }

        private void ShowFace(RectTransform slot, CardDefinition def, SupplyResult result)
        {
            Ui.Clear(slot);
            if (def.Rarity >= 4)
            {
                var halo = Ui.Box(slot, "Halo", (def.Rarity >= 5 ? Ui.GoldHi : Ui.Gold).WithAlpha(0.6f), 10);
                halo.rectTransform.Fill(inset: -7);
                halo.raycastTarget = false;
            }
            var card = MiniCard.Build(slot, def, profile.Find(def.Id)?.Level ?? 1, def.Job, CardWidth, CardHeight);
            card.At(0.5f, 0.5f, 0, 0, CardWidth, CardHeight);
            if (result.IsNew)
                MiniCard.Badge(card, "NEW");
            var note = Kit.Label(slot, result.IsNew ? $"{CardText.JobName(def.Job)} · {CardText.ElementName(def.Element)}" : L.F("supply.dup", result.Renown), 18,
                result.IsNew ? Kit.Gold : Kit.Dim, TextAlignmentOptions.Center, Kit.Face.Bold);
            note.rectTransform.At(0.5f, 0, 0, -20, 220, 28);
        }

        private void Burst(RectTransform at, string path, Color tint, float size)
        {
            var image = Ui.Icon(fx, path, size);
            if (image == null)
                return;
            image.rectTransform.position = at.position;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            host.StartCoroutine(Anim.Burst(image, tint, 0.55f));
        }

        private IEnumerator Veil(Color color)
        {
            var veil = Ui.Box(fx, "Veil", color.WithAlpha(0), 1);
            veil.rectTransform.Fill();
            veil.raycastTarget = false;
            yield return Anim.Tween(0.12f, t => veil.color = color.WithAlpha(0.35f * t));
            yield return Anim.Tween(0.5f, t => veil.color = color.WithAlpha(0.35f * (1 - t)));
            UnityEngine.Object.Destroy(veil.gameObject);
        }
    }
}
