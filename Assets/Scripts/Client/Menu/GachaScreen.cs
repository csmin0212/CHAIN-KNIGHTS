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
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 카드 뽑기 (길드 보급). 상자가 흔들리고(★5가 있으면 금빛으로 더 세게) 열리면, 카드가 뒷면으로 날아가 자리 잡고
    /// 한 장씩 뒤집힌다. ★4 이상은 빛이 터진다. 화면 규칙은 Docs/UI_스타일.md.
    /// </summary>
    public sealed class GachaScreen
    {
        private const float CardWidth = 160, CardHeight = 224;

        private readonly PlayerProfile profile;
        private readonly MonoBehaviour host;
        private readonly Action<string> toast;
        private readonly Action onBack;
        private readonly IBattleRandom random = new SeededBattleRandom(Environment.TickCount);

        private RectTransform chest, glow, table, fx;
        private Image glowImage;
        private CanvasGroup buttons;
        private Button pullButton;
        private RectTransform tabs;
        private int pullCount = GuildSupply.TenPull;
        private Text tokensLabel, renownLabel;
        private Text pullHint, receipt, receiptSummary;
        private Text hint;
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
            Ui.Backdrop(layer, 0.7f);
            Ui.Header(layer, L.T("supply.title"), L.T("supply.subtitle"),
                L.T("ui.back"), () => { if (!busy) onBack(); });

            // 오른쪽 위 재화 한 줄
            var wallet = Ui.Plate(layer, "Wallet", 0.92f, 4);
            wallet.rectTransform.TopRight(24, 30, 380, 44);
            wallet.raycastTarget = false;
            tokensLabel = WalletItem(wallet.transform, L.T("supply.tokens"), "UI/ui_wax_seal", Ui.Wax, 0, 190);
            var divider = Ui.Box(wallet.transform, "Divider", Ui.Line, 1);
            divider.rectTransform.At(0, 0.5f, 190, 0, 1, 26);
            divider.raycastTarget = false;
            renownLabel = WalletItem(wallet.transform, L.T("supply.renown"), "UI/ui_stamp_ring", Ui.Gold, 190, 190);

            // 무대: 아래쪽이 어두워지는 스크림. 상자와 카드가 그 위에 놓인다.
            var stage = Ui.Scrim(layer, "Stage", Ui.Ink.WithAlpha(0.85f), Ui.Side.Bottom);
            stage.rectTransform.Fill(0, 0, 1, 0);
            stage.rectTransform.offsetMax = new Vector2(0, 680);

            Ui.Section(layer, L.T("supply.request"), 24, 124, 240);
            tabs = Ui.Rect(layer, "SupplyTabs");
            tabs.TopLeft(24, 160, 240, 112);
            RefreshTabs();
            var instructions = Ui.Label(layer, L.T("supply.instructions"), Ui.Small, Ui.Dim, TextAnchor.UpperLeft);
            instructions.rectTransform.TopLeft(24, 296, 240, 160);
            instructions.lineSpacing = 1.3f;
            var clerk = Ui.Figure(layer, Job.None, 240, 240, out _, bust: true, clerk: true);
            clerk.TopLeft(24, 500, 240, 240);
            var advice = Ui.Bubble(layer, "ClerkAdvice");
            advice.rectTransform.TopLeft(24, 748, 240, 112);
            Ui.Label(advice.transform, L.T("tut.clerk").Split('·')[0].Trim(), Ui.Caption, Ui.PaperInk, bold: true).rectTransform.TopLeft(28, 24, 200, 18);
            Ui.Label(advice.transform, L.T("supply.tenNote"), Ui.Small, Ui.PaperInk, TextAnchor.UpperLeft).rectTransform.Inset(28, 18, 16, 44);
            Ui.Section(layer, L.T("supply.chest"), 288, 124, 1184);

            // 가운데: 보급 상자와 뒤의 빛
            glow = Ui.Rect(layer, "Glow");
            glow.At(0.5f, 0.5f, -80, 90, 520, 520);
            glowImage = glow.gameObject.AddComponent<Image>();
            glowImage.raycastTarget = false;
            if (!Art.TryApply(glowImage, "Gacha/gacha_glow", Color.white.WithAlpha(0.55f)))
            {
                glowImage.sprite = UiSprites.Circle;
                glowImage.color = Ui.GoldHi.WithAlpha(0.25f);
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
            table.TopLeft(288, 200, 1184, 640);
            hint = Ui.Heading(table, L.T("supply.hint"), Ui.H3, Ui.Dim, TextAnchor.MiddleCenter);
            hint.rectTransform.Fill(0, 0, 1, 0);
            hint.rectTransform.offsetMin = new Vector2(0, -72);
            hint.rectTransform.offsetMax = new Vector2(0, -32);
            hint.AddShadow(0.6f, 2);

            // 오른쪽 아래: 선택한 수량을 봉랍으로 확정한다.
            var row = Ui.Rect(layer, "Buttons");
            row.BottomRight(24, 24, 132, 132);
            buttons = row.gameObject.AddComponent<CanvasGroup>();
            pullButton = Ui.SealButton(row, L.T("supply.confirm"), Ui.H3, () => Pull(pullCount), out _);
            ((RectTransform)pullButton.transform).Fill();
            pullHint = Ui.Label(layer, "", Ui.Body, Ui.Text, TextAnchor.MiddleRight, bold: true);
            pullHint.rectTransform.BottomRight(172, 64, 600, 64);

            fx = Ui.Rect(layer, "Fx").Fill();
            RefreshWallet();
        }

        private void RefreshTabs()
        {
            Ui.Clear(tabs);
            foreach (int count in new[] { 1, GuildSupply.TenPull })
            {
                int value = count;
                var tab = Ui.Chip(tabs, L.F("supply.count", count), pullCount == count, () =>
                {
                    if (busy) return;
                    pullCount = value;
                    RefreshTabs();
                    RefreshWallet();
                }, 240, 48);
                ((RectTransform)tab.transform).TopLeft(0, count == 1 ? 0 : 56, 240, 48);
                tab.interactable = !busy;
            }
        }

        /// <summary>재화 한 칸: 아이콘, 이름(작게), 수치(오른쪽). 수치 글자를 돌려준다.</summary>
        private static Text WalletItem(Transform plate, string name, string icon, Color color, float x, float width)
        {
            var item = Ui.Rect(plate, name);
            item.anchorMin = new Vector2(0, 0);
            item.anchorMax = new Vector2(0, 1);
            item.pivot = new Vector2(0, 0.5f);
            item.anchoredPosition = new Vector2(x, 0);
            item.sizeDelta = new Vector2(width, 0);
            var mark = Ui.Icon(item, icon, 26);
            if (mark == null)
            {
                mark = Ui.Circle(item, "Mark", color);
                mark.raycastTarget = false;
            }
            mark.rectTransform.At(0, 0.5f, 24, 0, 26, 26);
            var label = Ui.Label(item, name, Ui.Caption, Ui.Dim, TextAnchor.MiddleLeft);
            label.rectTransform.Inset(44, 0, 0, 0);
            var amount = Ui.Number(item, "", Ui.Body, Ui.Paper, TextAnchor.MiddleRight);
            amount.rectTransform.Inset(44, 0, 16, 0);
            return amount;
        }

        private void RefreshWallet()
        {
            tokensLabel.text = profile.Tokens.ToString("N0");
            renownLabel.text = profile.Renown.ToString("N0");
            int cost = pullCount * GuildSupply.TokensPerPull;
            pullButton.interactable = !busy && profile.Tokens >= cost;
            pullHint.text = L.F("supply.pullLine", pullCount, cost) +
                (profile.Tokens < cost ? L.T("supply.short") : pullCount == GuildSupply.TenPull ? L.T("supply.guarantee") : L.T("supply.single"));
            pullHint.color = profile.Tokens < cost ? Ui.Danger : Ui.Text;
        }

        /// <summary>오른쪽 목록 패널: 보급 확률과 이번에 지급받은 카드 정산.</summary>
        private void Rates(Transform layer)
        {
            var plate = Ui.Frame(layer, "SupplyLedger");
            ((RectTransform)plate.transform.parent).TopRight(24, 124, 400, 776);
            plate.raycastTarget = false;
            var title = Ui.Heading(plate.transform, L.T("supply.guide"), Ui.H2, Ui.GoldHi);
            title.rectTransform.TopLeft(16, 16, 352, 40);
            Ui.Section(plate.transform, L.T("supply.rates"), 16, 72, 352);
            var rows = new[]
            {
                ("★★★★★", $"{GuildSupply.FiveStarRate:P0}", Ui.GoldHi),
                ("★★★★", $"{GuildSupply.FourStarRate:P0}", Ui.Gold),
                ("★★★", $"{1 - GuildSupply.FiveStarRate - GuildSupply.FourStarRate:P0}", Ui.Text),
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var stars = Ui.Label(plate.transform, rows[i].Item1, Ui.Small, rows[i].Item3);
                stars.rectTransform.TopLeft(16, 104 + i * 32, 220, 24);
                var rate = Ui.Number(plate.transform, rows[i].Item2, Ui.Body, Ui.Text, TextAnchor.MiddleRight);
                rate.rectTransform.TopRight(16, 104 + i * 32, 100, 24);
            }
            int pool = GuildSupply.Pool.Count;
            var rule = Ui.Label(plate.transform, L.F("supply.pool", pool), Ui.Caption, Ui.Dim);
            rule.rectTransform.TopLeft(16, 208, 352, 24);
            Ui.Section(plate.transform, L.T("supply.receipt"), 16, 256, 352);
            receiptSummary = Ui.Label(plate.transform, "", Ui.Small, Ui.GoldHi, TextAnchor.MiddleLeft, bold: true);
            receiptSummary.rectTransform.TopLeft(16, 290, 352, 24);
            receipt = Ui.Label(plate.transform, L.T("supply.receiptEmpty"), Ui.Small, Ui.Dim, TextAnchor.UpperLeft);
            receipt.rectTransform.TopLeft(16, 318, 352, 410);
            receipt.lineSpacing = 1.4f;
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
            buttons.interactable = false;
            buttons.alpha = 0.4f;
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
            if (best >= 5)
                host.StartCoroutine(Veil(Ui.GoldHi));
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

            int newCount = results.Count(r => r.IsNew);
            int renown = results.Sum(r => r.Renown);
            receiptSummary.text = renown > 0 ? L.F("supply.summaryBoth", newCount, renown) : L.F("supply.summaryNew", newCount);
            glow.localScale = Vector3.one;
            glowImage.color = Color.white.WithAlpha(0.55f);
            buttons.interactable = true;
            buttons.alpha = 1;
            busy = false;
            RefreshTabs();
            receipt.text = string.Join("\n", results.Select(r =>
                $"{CardCatalog.Get(r.CardId).NameKo}  ·  {(r.IsNew ? L.T("supply.newCard") : L.F("supply.dup", r.Renown))}"));
            receipt.color = Ui.Text;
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
            var note = Ui.Label(slot, result.IsNew ? $"{CardText.JobName(def.Job)} · {CardText.ElementName(def.Element)}" : L.F("supply.dup", result.Renown), Ui.Small,
                result.IsNew ? Ui.GoldHi : Ui.Dim, TextAnchor.MiddleCenter, bold: true);
            note.rectTransform.At(0.5f, 0, 0, -18, 200, 24);
            note.AddOutline(0.8f, 1);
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
