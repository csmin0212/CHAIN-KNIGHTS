using System;
using System.Collections;
using System.Collections.Generic;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
using ChainKnights.Core.Cards;
using ChainKnights.Core.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 꿈의 보스 하얀 왕 (Docs/설계_꿈.md 「보스」). 눈보라 속 얼음 왕관의 거인과 양옆에 떠 있는 결정 둘.
    /// 연출 넷: 등장 컷씬(출격 카드 뒤, 1턴 전) · 결정이 깨진 다음 턴 머리 · 3턴 머리의 「흰 숨」 예고 · 깨어나기 직전의 한마디.
    /// 연출 동안은 bossEventHold로 시계 · 일시정지 · 안내를 멈춘다. Enter · E · Space · 클릭은 다음, Esc는 넘기기.
    /// 그림: Enemies/boss_whiteking_body · _spear · _breath (Docs/에셋_목록.md A-8, 지금은 임시 그림).
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const string KingSpearArt = "Enemies/boss_whiteking_spear";
        private const string KingBreathArt = "Enemies/boss_whiteking_breath";
        // 왕 그림(800×800)에서 눈 자리 (왼쪽 위 0,0). 전용 그림도 이 자리에 눈을 둔다
        private static readonly Vector2 KingEyes = new Vector2(0.5f, 0.255f);

        private bool bossEventHold;
        /// <summary>지금 도는 보스 연출 이름 (intro · break · warn · last). 확인용 촬영이 장면 이름으로 쓴다.</summary>
        private string bossEventName;
        private bool dreamIntroDone;
        private readonly HashSet<int> brokenShown = new HashSet<int>();

        private static readonly Color KingCold = Ui.Hex("#BFE6FF");

        /// <summary>하얀 왕: 가운데 왕, 왼쪽 앞에 창의 결정, 오른쪽 위에 숨의 결정. 결정은 천천히 떠오르내린다.</summary>
        private void BuildWhiteKing(Enemy king)
        {
            AddPiece(0, -1, king.Name, Ui.Hex("#2A4A6E"), Encounters.WhiteKingArt, Color.white, new Vector2(10, -120), 560, 560, tokensAt: 0.58f);
            var spear = king.Part(0);
            if (spear != null)
            {
                AddPiece(0, 0, spear.Name, Ui.Hex("#6FA8D6"), KingSpearArt, Color.white, new Vector2(-360, -10), 170, 200, side: LabelSide.Left, tokensAt: 0.5f);
                pieces[(0, 0)].Root.gameObject.AddComponent<Hover>().Set(9, 1.5f, 0);
            }
            var breath = king.Part(1);
            if (breath != null)
            {
                AddPiece(0, 1, breath.Name, Ui.Hex("#8E9AD8"), KingBreathArt, Color.white, new Vector2(345, 70), 170, 200, side: LabelSide.Right, tokensAt: 0.5f);
                pieces[(0, 1)].Root.gameObject.AddComponent<Hover>().Set(11, 1.2f, 1.7f);
            }
        }

        private bool DreamKing => DreamActive && session != null && session.Enemies.Count == 1 && session.Enemies[0].Art == Encounters.WhiteKingArt;

        // ───────────────────────── 등장 ─────────────────────────

        /// <summary>
        /// 등장 컷씬: 화면이 어두워지고 위아래 검은 띠 → 눈보라 속에서 왕의 그림자가 떠오른다 → 눈이 켜지며 흔들림
        /// → 「RAID BOSS · 하얀 왕 · 언젠가의 겨울」 → 넷이 한마디씩 → 걷히고 1턴.
        /// </summary>
        private IEnumerator DreamBossIntro(Action done)
        {
            bossEventHold = true;
            bossEventName = "intro";
            tutorialHold = true;
            var cut = Ui.Rect(overlayLayer, "BossIntro").Fill();
            var group = cut.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = true;
            var veil = Ui.Box(cut, "Veil", Ui.Hex("#03070D"), 1);
            veil.rectTransform.Fill(inset: -40);
            veil.color = veil.color.WithAlpha(0);
            var cold = Kit.FadeUp(cut, "Cold", Ui.Hex("#9FD4FF"), (0, 0.32f), (0.45f, 0.06f), (1, 0));
            cold.rectTransform.Fill();
            var coldGroup = cold.gameObject.AddComponent<CanvasGroup>();
            coldGroup.alpha = 0;

            // 왕 (오른쪽으로 크게)
            var kingArt = Art.Get(Encounters.WhiteKingArt);
            RectTransform king = null;
            Image kingImage = null;
            if (kingArt != null)
            {
                kingImage = Ui.Rect(cut, "King").gameObject.AddComponent<Image>();
                kingImage.sprite = kingArt;
                kingImage.preserveAspect = true;
                kingImage.raycastTarget = false;
                king = kingImage.rectTransform;
                king.At(0.5f, 0.5f, 300, -100, 1000, 1000);
                kingImage.color = new Color(0.3f, 0.36f, 0.45f, 0);
            }
            var snow = Ui.Rect(cut, "Snow").Fill();
            snow.gameObject.AddComponent<SnowFall>().Begin(90, 1f);

            // 위아래 검은 띠
            const float barH = 150;
            var top = Ui.Box(cut, "BarTop", Color.black, 1);
            top.rectTransform.At(0.5f, 1, 0, barH * 0.5f, 2400, barH);
            var bottom = Ui.Box(cut, "BarBottom", Color.black, 1);
            bottom.rectTransform.At(0.5f, 0, 0, -barH * 0.5f, 2400, barH);
            var skip = Kit.Label(cut, L.T("dream.boss.skip"), 15, Kit.Dim, TextAlignmentOptions.MidlineRight, look: Kit.Look.Plain);
            skip.rectTransform.TopRight(48, 58, 500, 30);
            skip.alpha = 0;

            // 이름 묶음 (왼쪽)
            var title = Ui.Rect(cut, "Title");
            title.At(0, 0.5f, 170, 60, 900, 260);
            title.pivot = new Vector2(0, 0.5f);
            var titleGroup = title.gameObject.AddComponent<CanvasGroup>();
            titleGroup.alpha = 0;
            var kicker = Kit.Label(title, L.T("dream.boss.kicker"), 22, Kit.Gold, face: Kit.Face.Title, look: Kit.Look.Shadow, spacing: 42);
            kicker.wordSpacing = 80; // 자간을 벌리면 띄어쓰기가 묻혀 「RAIDBOSS」로 붙어 보인다
            kicker.rectTransform.TopLeft(4, 0, 600, 34);
            Kit.Hairline(title, 4, 42, 520, 0.8f);
            var name = Kit.Label(title, L.T("enemy.whiteKing"), 104, Color.white, face: Kit.Face.Bold, look: Kit.Look.Glow);
            name.rectTransform.TopLeft(0, 52, 900, 130);
            Kit.Label(title, L.T("dream.detail"), 26, KingCold, look: Kit.Look.Shadow, spacing: 12).rectTransform.TopLeft(6, 190, 600, 40);

            var flash = Ui.Box(cut, "Flash", Color.white, 1);
            flash.rectTransform.Fill(inset: -40);
            flash.raycastTarget = false;
            flash.color = new Color(1, 1, 1, 0);

            Sound.Play("sfx_wave", "sfx_cutin", 0.5f);
            // 어두워지고 띠가 들어온다
            yield return Tween(0.45f, t =>
            {
                veil.color = veil.color.WithAlpha(0.97f * t);
                coldGroup.alpha = t;
                top.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(barH * 0.5f, -barH * 0.5f, Ease(t)));
                bottom.rectTransform.anchoredPosition = new Vector2(0, Mathf.Lerp(-barH * 0.5f, barH * 0.5f, Ease(t)));
                skip.alpha = t;
            });
            // 그림자가 떠오른다
            if (king != null)
            {
                void Rise(float t)
                {
                    if (king == null) return;
                    king.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, Ease(t));
                    kingImage.color = new Color(Mathf.Lerp(0.3f, 0.86f, t), Mathf.Lerp(0.36f, 0.9f, t), Mathf.Lerp(0.45f, 0.96f, t), Mathf.Clamp01(t * 1.6f));
                }
                yield return Skippable(Tween(1.5f, Rise), () => Rise(1));
            }
            // 눈이 켜진다
            if (king != null)
            {
                var eye = Ui.Rect(cut, "Eyes").gameObject.AddComponent<Image>();
                eye.sprite = KitArt.Glow;
                eye.raycastTarget = false;
                var at = king.anchoredPosition + new Vector2((KingEyes.x - 0.5f) * king.sizeDelta.x, (0.5f - KingEyes.y) * king.sizeDelta.y);
                eye.rectTransform.At(0.5f, 0.5f, at.x, at.y, 40, 40);
                Sound.Play("sfx_critical", "sfx_cutin", 0.8f);
                StartCoroutine(Shake(11f, 0.35f));
                StartCoroutine(Tween(0.5f, t =>
                {
                    if (eye == null) return;
                    eye.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(40, 620, Ease(t));
                    eye.color = KingCold.WithAlpha(0.9f * (1 - t));
                }));
                yield return Tween(0.14f, t => flash.color = new Color(0.85f, 0.95f, 1, 0.55f * (1 - t)));
            }
            // 이름이 찍힌다
            Sound.Play("sfx_stamp", "sfx_button", 0.7f);
            yield return Tween(0.2f, t =>
            {
                titleGroup.alpha = t;
                title.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, Ease(t));
            });
            yield return WaitOrKey(1.6f);

            // 넷이 한마디씩 (아래 띠 안)
            if (!skipRequested)
            {
                foreach (var job in new[] { Job.Warrior, Job.Mage, Job.Priest, Job.Guardian })
                {
                    var line = Subtitle(bottom.rectTransform, job, L.T("dream.boss.intro." + Ui.JobKey(job)));
                    yield return Tween(0.15f, t => { if (line != null) line.alpha = t; });
                    yield return WaitOrKey(2.1f);
                    if (line != null)
                        Destroy(line.gameObject);
                    if (skipRequested)
                        break;
                }
            }

            yield return Tween(0.4f, t =>
            {
                group.alpha = 1 - t;
                if (king != null) king.localScale = Vector3.one * Mathf.Lerp(1f, 1.05f, t);
            });
            Destroy(cut.gameObject);
            skipRequested = false;
            bossEventHold = false;
            bossEventName = null;
            tutorialHold = false;
            done?.Invoke();
        }

        // ───────────────────────── 턴 머리의 연출 ─────────────────────────

        /// <summary>꿈의 턴 머리: 지난 턴에 깨진 결정 → (3턴) 흰 숨 예고 → 그 턴의 안내.</summary>
        private IEnumerator DreamTurnEvents(int turn)
        {
            bossEventHold = true;
            tutorialHold = true;
            if (DreamKing)
            {
                var king = session.Enemies[0];
                for (int p = 0; p < king.Parts.Count; p++)
                {
                    if (!king.Parts[p].IsDestroyed || brokenShown.Contains(p))
                        continue;
                    brokenShown.Add(p);
                    yield return CrystalBreak(p, king.Parts[p].Name);
                }
                if (turn == DreamTurns && king.IsAlive)
                    yield return WhiteBreathWarning();
            }
            // 넷이 주고받는 말 (BattleScreen.DreamTalk)
            yield return DreamTalk(turn);
            skipRequested = false;
            bossEventHold = false;
            bossEventName = null;
            if (tutorialQueue.Count > 0)
                ShowNextTip();
            else
                tutorialHold = false;
        }

        /// <summary>결정이 깨진 다음 턴 머리: 잠깐 어두워지고, 결정이 파편으로 흩어지고, 왕이 휘청, 동료 한마디.</summary>
        private IEnumerator CrystalBreak(int part, string partName)
        {
            bossEventName = "break";
            if (!pieces.TryGetValue((0, part), out var piece) || piece.Root == null)
                yield break;
            var cut = Ui.Rect(fxLayer, "CrystalBreak").Fill();
            var group = cut.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var veil = Ui.Box(cut, "Veil", Ui.Hex("#03070D"), 1);
            veil.rectTransform.Fill(inset: -40);
            veil.raycastTarget = false;
            veil.color = veil.color.WithAlpha(0);
            yield return Tween(0.15f, t => veil.color = veil.color.WithAlpha(0.7f * t));

            // 결정 자리에서 터진다
            var at = Ui.Rect(cut, "At");
            at.position = piece.Shape.position;
            at.sizeDelta = Vector2.one * 10;
            var hover = piece.Root.GetComponent<Hover>();
            if (hover != null)
                hover.enabled = false;
            Sound.Play("sfx_part_break", "sfx_critical", 0.9f);
            StartCoroutine(Shake(10f, 0.3f));
            Burst(at, "Effects/fx_critical", KingCold, 420);
            Particles(at, KingCold, 34, 520);
            for (int i = 0; i < 12; i++)
                StartCoroutine(Shard(at, i));
            var crystalGroup = piece.Root.gameObject.GetComponent<CanvasGroup>();
            if (crystalGroup == null)
                crystalGroup = piece.Root.gameObject.AddComponent<CanvasGroup>();
            StartCoroutine(Tween(0.35f, t => { if (crystalGroup != null) crystalGroup.alpha = Mathf.Lerp(1, 0.18f, t); }));
            // 왕이 휘청
            if (pieces.TryGetValue((0, -1), out var kingPiece) && kingPiece.Shape != null)
            {
                var shape = kingPiece.Shape;
                var home = shape.anchoredPosition;
                StartCoroutine(Tween(0.5f, t => { if (shape != null) shape.anchoredPosition = home + new Vector2(Mathf.Sin(t * 30) * 14 * (1 - t), 0); }));
            }
            var label = Kit.Label(cut, L.F("dream.boss.broken", partName), 46, Color.white, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Glow);
            label.rectTransform.position = piece.Shape.position;
            label.rectTransform.sizeDelta = new Vector2(700, 70);
            label.rectTransform.anchoredPosition += new Vector2(0, 150);
            yield return Tween(0.18f, t =>
            {
                label.alpha = t;
                label.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, Ease(t));
            });

            // 동료 한마디 (창은 가렌, 숨은 뤼미에르)
            var bar = Ui.Box(cut, "Bar", Color.black.WithAlpha(0.82f), 1);
            bar.rectTransform.At(0.5f, 0, 0, 75, 2400, 150);
            bar.raycastTarget = false;
            var speaker = part == 0 ? Job.Warrior : Job.Mage;
            var line = Subtitle(bar.rectTransform, speaker, L.T("dream.boss.break" + Mathf.Min(part, 1)));
            yield return Tween(0.15f, t => { if (line != null) line.alpha = t; });
            yield return WaitOrKey(2.2f);
            yield return Tween(0.3f, t => group.alpha = 1 - t);
            Destroy(cut.gameObject);
        }

        /// <summary>얼음 조각 하나가 터지는 자리에서 돌며 날아간다.</summary>
        private IEnumerator Shard(RectTransform at, int index)
        {
            var shard = Ui.Box(at.parent, "Shard", KingCold, 1);
            shard.raycastTarget = false;
            var rect = shard.rectTransform;
            rect.position = at.position;
            float size = UnityEngine.Random.Range(14f, 30f);
            rect.sizeDelta = new Vector2(size * 0.5f, size);
            float angle = index * 30f + UnityEngine.Random.Range(-12f, 12f);
            var dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
            float dist = UnityEngine.Random.Range(160f, 320f);
            var start = rect.anchoredPosition;
            float spin = UnityEngine.Random.Range(-540f, 540f);
            yield return Tween(0.7f, t =>
            {
                if (rect == null) return;
                rect.anchoredPosition = start + dir * dist * Ease(t) + new Vector2(0, -120 * t * t);
                rect.localRotation = Quaternion.Euler(0, 0, 45 + spin * t);
                shard.color = KingCold.WithAlpha(1 - t);
            });
            if (rect != null)
                Destroy(rect.gameObject);
        }

        /// <summary>3턴 머리: 가장자리부터 서리가 끼고, 눈보라가 거세지고, 가운데 「흰 숨 · 다음 행동 · 파티 전원」.</summary>
        private IEnumerator WhiteBreathWarning()
        {
            bossEventName = "warn";
            var cut = Ui.Rect(fxLayer, "BreathWarning").Fill();
            var group = cut.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var frost = Ui.Rect(cut, "Frost").Fill();
            var frostGroup = frost.gameObject.AddComponent<CanvasGroup>();
            frostGroup.alpha = 0;
            var white = Ui.Hex("#E4F4FF");
            Kit.Fade(frost, "L", white, (0, 0.85f), (0.16f, 0.25f), (0.3f, 0)).rectTransform.Fill();
            Kit.Fade(frost, "R", white, (0.7f, 0), (0.84f, 0.25f), (1, 0.85f)).rectTransform.Fill();
            Kit.FadeUp(frost, "B", white, (0, 0.8f), (0.18f, 0.2f), (0.32f, 0)).rectTransform.Fill();
            Kit.FadeUp(frost, "T", white, (0.72f, 0), (0.86f, 0.25f), (1, 0.8f)).rectTransform.Fill();
            var snow = Ui.Rect(cut, "Snow").Fill();
            snow.gameObject.AddComponent<SnowFall>().Begin(120, 1.8f);

            // 왕 뒤에서 차가운 빛이 부푼다
            Image aura = null;
            if (pieces.TryGetValue((0, -1), out var kingPiece) && kingPiece.Shape != null)
            {
                aura = Ui.Rect(cut, "Aura").gameObject.AddComponent<Image>();
                aura.sprite = KitArt.Glow;
                aura.raycastTarget = false;
                aura.rectTransform.position = kingPiece.Shape.position;
                aura.rectTransform.sizeDelta = Vector2.one * 300;
                aura.color = KingCold.WithAlpha(0);
            }
            var word = Kit.Label(cut, L.T("dream.boss.warn"), 132, Color.white, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Glow, 20);
            word.rectTransform.At(0.5f, 0.5f, 0, 40, 1400, 170);
            var sub = Kit.Label(cut, L.T("dream.boss.warnSub"), 30, Ui.Hex("#FFB9AE"), TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Shadow, 10);
            sub.rectTransform.At(0.5f, 0.5f, 0, -70, 1200, 50);
            word.alpha = sub.alpha = 0;

            Sound.Play("sfx_wave", "sfx_cutin", 0.7f);
            StartCoroutine(Shake(6f, 0.6f));
            yield return Tween(0.8f, t =>
            {
                frostGroup.alpha = t;
                if (aura != null)
                {
                    aura.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(300, 1100, Ease(t));
                    aura.color = KingCold.WithAlpha(0.55f * t);
                }
            });
            Sound.Play("sfx_critical", "sfx_cutin", 0.6f);
            yield return Tween(0.22f, t =>
            {
                word.alpha = t;
                word.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, Ease(t));
            });
            yield return Tween(0.15f, t => sub.alpha = t);
            yield return WaitOrKey(1.7f);
            yield return Tween(0.35f, t =>
            {
                word.alpha = sub.alpha = 1 - t;
                frostGroup.alpha = Mathf.Lerp(1, 0.35f, t);
                if (aura != null) aura.color = KingCold.WithAlpha(Mathf.Lerp(0.55f, 0.2f, t));
            });
            // 서리 가장자리와 눈보라는 3턴 내내 옅게 남는다 (화면이 바뀌면 fxLayer째 걷힌다)
            Destroy(word.gameObject);
            Destroy(sub.gameObject);
        }

        // ───────────────────────── 깨어나기 직전 ─────────────────────────

        /// <summary>하얗게 덮인 화면에 마지막 한 마디 (두 줄).</summary>
        private IEnumerator DreamBossLastWords(Transform white)
        {
            bossEventName = "last";
            var ink = Ui.Hex("#24324A");
            var line = Kit.Label(white, L.T("dream.boss.last"), 50, ink, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain, 6);
            line.lineSpacing = 18;
            line.rectTransform.At(0.5f, 0.5f, 0, 0, 1500, 180);
            Kit.Fit(line, 32);
            line.alpha = 0;
            yield return Tween(0.8f, t => line.alpha = t);
            yield return WaitOrKey(2.2f);
            yield return Tween(0.6f, t => line.alpha = 1 - t);
            skipRequested = false;
            bossEventName = null;
        }

        // ───────────────────────── 도우미 ─────────────────────────

        private bool skipRequested;

        /// <summary>아래 띠 안의 한 줄: 마름모 얼굴 + 이름 · 직업 + 대사.</summary>
        private CanvasGroup Subtitle(RectTransform bar, Job job, string text)
        {
            var line = Ui.Rect(bar, "Line");
            line.At(0.5f, 0.5f, 0, 0, 1300, 110);
            var group = line.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            var face = Kit.DiamondPortrait(line, Art.Get($"Characters/arthur_bust_{Ui.JobKey(job)}"), 74, true);
            face.TopLeft(0, 18, 74, 74);
            Kit.Label(line, $"{Ui.CharacterName(job)} · {CardText.JobName(job)}", 18, Kit.Gold).rectTransform.TopLeft(104, 12, 1100, 28);
            var said = Kit.Label(line, text, 30, Color.white);
            said.rectTransform.TopLeft(104, 44, 1180, 46);
            Kit.Fit(said, 20);
            return group;
        }

        /// <summary>정해진 시간을 기다리되, 다음(Enter · E · Space · 클릭)이면 바로, 넘기기(Esc)면 그 연출 끝까지 건너뛴다.</summary>
        private IEnumerator WaitOrKey(float seconds)
        {
            if (skipRequested)
                yield break;
            yield return null;
            for (float t = 0; t < seconds; t += Time.unscaledDeltaTime)
            {
                int key = CutsceneKey();
                if (key == 2)
                    skipRequested = true;
                if (key != 0)
                    yield break;
                yield return null;
            }
        }

        /// <summary>긴 연출 하나를 돌리되 Esc · 다음 키면 그 자리에서 끝 상태(finish)로 건너뛴다.</summary>
        private IEnumerator Skippable(IEnumerator inner, Action finish)
        {
            while (inner.MoveNext())
            {
                int key = CutsceneKey();
                if (key == 2)
                    skipRequested = true;
                if (key != 0)
                {
                    finish?.Invoke();
                    yield break;
                }
                yield return inner.Current;
            }
        }

        /// <summary>0 = 없음, 1 = 다음, 2 = 넘기기.</summary>
        private static int CutsceneKey()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                    return 2;
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame)
                    return 1;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.startButton.wasPressedThisFrame)
                    return 2;
                if (pad.buttonSouth.wasPressedThisFrame)
                    return 1;
            }
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                return 1;
            return 0;
        }

        /// <summary>제자리에서 천천히 떠올랐다 가라앉는다 (보스 결정).</summary>
        private sealed class Hover : MonoBehaviour
        {
            private RectTransform rect;
            private Vector2 home;
            private float amplitude = 8, speed = 1.5f, phase;

            public void Set(float amplitude, float speed, float phase)
            {
                this.amplitude = amplitude;
                this.speed = speed;
                this.phase = phase;
            }

            private void Start()
            {
                rect = (RectTransform)transform;
                home = rect.anchoredPosition;
            }

            private void Update()
            {
                if (rect != null)
                    rect.anchoredPosition = home + new Vector2(0, amplitude * Mathf.Sin(Time.time * speed + phase));
            }
        }

        /// <summary>비스듬히 흩날리는 눈송이 (부모를 꽉 채운 칸 안에서 돈다).</summary>
        private sealed class SnowFall : MonoBehaviour
        {
            private readonly List<(RectTransform rect, Vector2 velocity, float sway)> flakes = new List<(RectTransform, Vector2, float)>();
            private RectTransform area;

            public void Begin(int count, float speed)
            {
                area = (RectTransform)transform;
                for (int i = 0; i < count; i++)
                {
                    var image = Ui.Rect(area, "Flake").gameObject.AddComponent<Image>();
                    image.sprite = KitArt.Glow;
                    image.raycastTarget = false;
                    float size = UnityEngine.Random.Range(5f, 16f);
                    image.color = Color.white.WithAlpha(UnityEngine.Random.Range(0.35f, 0.9f));
                    var rect = image.rectTransform;
                    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                    rect.sizeDelta = Vector2.one * size;
                    rect.anchoredPosition = new Vector2(UnityEngine.Random.Range(-1100f, 1100f), UnityEngine.Random.Range(-640f, 640f));
                    var velocity = new Vector2(UnityEngine.Random.Range(-260f, -120f), UnityEngine.Random.Range(-220f, -90f)) * speed * (size / 12f);
                    flakes.Add((rect, velocity, UnityEngine.Random.Range(0f, 6f)));
                }
            }

            private void Update()
            {
                float dt = Time.unscaledDeltaTime;
                for (int i = 0; i < flakes.Count; i++)
                {
                    var (rect, velocity, sway) = flakes[i];
                    if (rect == null)
                        continue;
                    var p = rect.anchoredPosition + (velocity + new Vector2(Mathf.Sin(Time.time * 2 + sway) * 30, 0)) * dt;
                    if (p.y < -660) p.y += 1320;
                    if (p.x < -1120) p.x += 2240;
                    rect.anchoredPosition = p;
                }
            }
        }
    }
}
