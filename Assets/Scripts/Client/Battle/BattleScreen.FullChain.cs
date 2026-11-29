using System.Collections;
using System.Collections.Generic;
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
    /// 넷 체인 컷인: 네 사람이 한 속성으로 이었을 때 (꿈 3턴의 절정, 보통 전투에서도 같다).
    /// 화면을 비스듬한 세로 판 넷으로 나눠 넷의 얼굴을 크게 넣고, 판 사이에 속성 빛 솔기가 선다.
    /// 아래 가운데에 금빛 로고 「FOUR CHAIN」과 배율, 로고 위로 빛이 한 번 훑고 지나간다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private const float CutTilt = -8f;       // 판이 기운 각도 (솔기가 「/」로 선다)
        private const float CutStripW = 480f;    // 판 하나 폭 (기운 좌표에서)
        private const float CutStripH = 1600f;   // 화면 위아래를 넘기는 높이
        private const float CutArtSize = 1250f;  // 반신 그림 크기 (얼굴이 화면 높이 1/4쯤)
        private const float CutOwnArtH = 1500f;  // 전용 컷인 그림(1000×1600) 높이

        // 전용 그림이 있으면 그것을 쓴다 (Docs/에셋_목록.md A-6). 얼굴 가운데가 (0.5, 0.3)에 오게 그린다
        private static readonly Vector2 CutOwnFace = new Vector2(0.5f, 0.3f);

        private static Material cutLogoMaterial;

        /// <summary>그림 속 얼굴 자리 (왼쪽 위 0,0 · 오른쪽 아래 1,1). 판 위쪽 1/3에 얼굴이 오게 맞춘다.</summary>
        private static Vector2 CutFace(Job job) => job switch
        {
            Job.Warrior => new Vector2(0.56f, 0.31f),
            Job.Guardian => new Vector2(0.45f, 0.28f),
            Job.Mage => new Vector2(0.50f, 0.28f),
            _ => new Vector2(0.47f, 0.27f),
        };

        private IEnumerator FullChainCutIn(Element element, List<int> members)
        {
            var tint = Ui.ElementColor(element);
            var bright = Color.Lerp(tint, Color.white, 0.55f);

            var cut = Ui.Rect(fxLayer, "FullChain").Fill();
            var group = cut.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var back = Ui.Box(cut, "Back", Color.Lerp(Ui.Ink, tint, 0.2f), 1);
            back.rectTransform.Fill();
            back.raycastTarget = false;

            // 기운 판 넷 (바깥 둘은 화면 모서리까지 덮게 넓힌다)
            var tilt = Ui.Rect(cut, "Tilt");
            tilt.At(0.5f, 0.5f, 0, 0, CutStripW * 4, CutStripH);
            tilt.localRotation = Quaternion.Euler(0, 0, CutTilt);
            int count = Mathf.Min(members.Count, BattleRules.MaxArthurs);
            var strips = new List<RectTransform>();
            var arts = new List<RectTransform>();
            const float extend = 360;
            for (int k = 0; k < count; k++)
            {
                var job = session.Arthurs[members[k]].Job;
                float x = (-1.5f + k) * CutStripW;
                float grow = k == 0 || k == count - 1 ? extend : 0;
                float shift = k == 0 ? -grow / 2 : grow / 2;
                var strip = Ui.Box(tilt, "Strip" + k, Color.Lerp(Ui.Ink, tint, 0.42f), 1);
                strip.raycastTarget = false;
                strip.rectTransform.At(0.5f, 0.5f, x + shift, 0, CutStripW + grow, CutStripH);
                strip.gameObject.AddComponent<Mask>().showMaskGraphic = true;

                // 얼굴 뒤 밝은 빛, 아래로 갈수록 어둡게
                var halo = Ui.Rect(strip.transform, "Halo").gameObject.AddComponent<Image>();
                halo.sprite = KitArt.Glow;
                halo.color = bright.WithAlpha(0.55f);
                halo.raycastTarget = false;
                halo.rectTransform.At(0.5f, 0.5f, -shift, 220, 900, 900);
                var own = Art.Get($"Characters/arthur_cutin_{Ui.JobKey(job)}");
                var art = own != null ? own : Art.Get($"Characters/arthur_bust_{Ui.JobKey(job)}");
                RectTransform artRect = null;
                if (art != null)
                {
                    var image = Ui.Rect(strip.transform, "Art").gameObject.AddComponent<Image>();
                    image.sprite = art;
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                    artRect = image.rectTransform;
                    var size = own != null
                        ? new Vector2(CutOwnArtH * own.rect.width / own.rect.height, CutOwnArtH)
                        : new Vector2(CutArtSize, CutArtSize);
                    artRect.sizeDelta = size;
                    artRect.anchorMin = artRect.anchorMax = new Vector2(0.5f, 0.5f);
                    // 판은 기울었지만 사람은 바로 선다: 그림을 되돌려 돌리고, 얼굴이 (판 가운데, 위 140)에 오게 놓는다
                    artRect.localRotation = Quaternion.Euler(0, 0, -CutTilt);
                    var face = own != null ? CutOwnFace : CutFace(job);
                    var fromCenter = new Vector2((face.x - 0.5f) * size.x, (0.5f - face.y) * size.y);
                    artRect.anchoredPosition = new Vector2(-shift, 140) - (Vector2)(Quaternion.Euler(0, 0, -CutTilt) * fromCenter);
                }
                var shade = Kit.FadeUp(strip.transform, "Shade", Ui.Ink, (0f, 0.95f), (0.38f, 0.55f), (0.6f, 0f));
                shade.rectTransform.Fill();
                strips.Add(strip.rectTransform);
                arts.Add(artRect);
            }

            // 판 사이의 빛 솔기 (판 경계와 정확히 같은 자리). 바깥 둘은 화면 끝까지 넓힌 판 안쪽이라 그림을 가로질러 긋게 되어 뺐다
            var bolts = new List<Bolt>();
            for (int k = 1; k < count; k++)
                bolts.Add(new Bolt(tilt, (-count / 2f + k) * CutStripW, CutStripH, tint, bright));
            foreach (var bolt in bolts)
                bolt.Show(false);

            // 아래 어둡게 깔고 금빛 로고 + 배율
            var floor = Kit.FadeUp(cut, "Floor", Color.black, (0f, 0.95f), (0.26f, 0.78f), (0.48f, 0f));
            floor.rectTransform.Fill();
            // 로고 그림(UI/cutin_logo.png)이 있으면 그것, 없으면 Cinzel 금빛 글자
            RectTransform logo;
            var logoArt = Art.Get("UI/cutin_logo");
            if (logoArt != null)
            {
                var image = Ui.Rect(cut, "Logo").gameObject.AddComponent<Image>();
                image.sprite = logoArt;
                image.preserveAspect = true;
                image.raycastTarget = false;
                logo = image.rectTransform;
                logo.At(0.5f, 0, 0, 215, 1280, 320);
            }
            else
            {
                var label = Kit.Label(cut, L.T("battle.fullChainLogo"), 150, Color.white, TextAlignmentOptions.Center, Kit.Face.Title, Kit.Look.Shadow, 4);
                label.fontSharedMaterial = CutLogoMaterial();
                label.enableVertexGradient = true;
                label.colorGradient = new VertexGradient(Ui.Hex("#FFF7D6"), Ui.Hex("#FFF7D6"), Ui.Hex("#D99A2B"), Ui.Hex("#D99A2B"));
                logo = label.rectTransform;
                logo.At(0.5f, 0, 0, 205, 1600, 190);
            }
            var logoGroup = logo.gameObject.AddComponent<CanvasGroup>();
            logoGroup.alpha = 0;

            // 빛 한 줄기가 로고 위를 훑는다
            var glint = Ui.Rect(cut, "Glint").gameObject.AddComponent<Image>();
            glint.sprite = KitArt.Glow;
            glint.color = new Color(1, 1, 1, 0);
            glint.raycastTarget = false;
            glint.rectTransform.At(0.5f, 0, -1000, 205, 180, 420);
            glint.rectTransform.localRotation = Quaternion.Euler(0, 0, CutTilt * 2);

            var flash = Ui.Box(cut, "Flash", Color.white, 1);
            flash.rectTransform.Fill();
            flash.raycastTarget = false;

            // ── 연출 ──
            foreach (var strip in strips)
                strip.gameObject.SetActive(false);
            Sound.Play("sfx_cutin", "sfx_critical", 0.7f);
            yield return Tween(0.12f, t => flash.color = new Color(1, 1, 1, 0.85f * (1 - t)));

            // 판이 하나씩 위아래 번갈아 꽂힌다
            for (int k = 0; k < strips.Count; k++)
            {
                var strip = strips[k];
                var art = arts[k];
                var home = strip.anchoredPosition;
                float from = k % 2 == 0 ? CutStripH : -CutStripH;
                strip.gameObject.SetActive(true);
                Sound.Play("sfx_chain", volume: 0.55f);
                StartCoroutine(Tween(0.17f, t => { if (strip != null) strip.anchoredPosition = home + new Vector2(0, from * (1 - t)); }));
                if (art != null)
                    StartCoroutine(Tween(1.6f, t => { if (art != null) art.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, t); }));
                yield return new WaitForSeconds(0.08f);
            }
            yield return new WaitForSeconds(0.14f);

            // 솔기가 켜지고 로고가 찍힌다
            Sound.Play("sfx_critical", volume: 0.8f);
            foreach (var bolt in bolts)
                bolt.Show(true);
            StartCoroutine(Shake(12f, 0.25f));
            StartCoroutine(Tween(0.16f, t => { if (flash != null) flash.color = new Color(bright.r, bright.g, bright.b, 0.6f * (1 - t)); }));
            bool striking = true;
            StartCoroutine(Flicker(bolts, () => striking));
            Burst(logo, "Effects/fx_critical", bright, 560);
            Particles(logo, Ui.Hex("#FFE7A0"), 30, 460);
            yield return Tween(0.15f, t =>
            {
                logoGroup.alpha = t;
                logo.localScale = Vector3.one * Mathf.Lerp(1.7f, 1f, t);
            });

            // 반짝
            Sound.Play("sfx_chain", volume: 0.35f);
            yield return Tween(0.35f, t =>
            {
                glint.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-900, 900, t), 205);
                glint.color = new Color(1, 1, 1, 0.75f * Mathf.Sin(t * Mathf.PI));
            });
            yield return new WaitForSeconds(0.75f);

            striking = false;
            yield return Tween(0.24f, t =>
            {
                group.alpha = 1 - t;
                cut.localScale = Vector3.one * Mathf.Lerp(1f, 1.04f, t);
            });
            Destroy(cut.gameObject);
        }

        /// <summary>솔기가 계속 일렁인다 (0.06초마다).</summary>
        private IEnumerator Flicker(List<Bolt> bolts, System.Func<bool> alive)
        {
            while (alive() && bolts.Count > 0 && bolts[0].Alive)
            {
                foreach (var bolt in bolts)
                    bolt.Jitter();
                yield return new WaitForSeconds(0.06f);
            }
        }

        /// <summary>금빛 로고 재질: 짙은 갈색 외곽선 + 아래 그림자.</summary>
        private static Material CutLogoMaterial()
        {
            if (cutLogoMaterial != null)
                return cutLogoMaterial;
            cutLogoMaterial = new Material(Kit.Material(Kit.Face.Title, Kit.Look.Shadow)) { name = "FullChain Logo" };
            cutLogoMaterial.SetFloat("_OutlineWidth", 0.14f);
            cutLogoMaterial.SetColor("_OutlineColor", Ui.Hex("#3B2206"));
            cutLogoMaterial.SetColor("_UnderlayColor", new Color(0, 0, 0, 0.8f));
            cutLogoMaterial.SetFloat("_UnderlayOffsetY", -0.8f);
            cutLogoMaterial.SetFloat("_UnderlayDilate", 0.3f);
            cutLogoMaterial.SetFloat("_UnderlaySoftness", 0.5f);
            return cutLogoMaterial;
        }

        /// <summary>
        /// 판 사이 빛 솔기: 판 경계를 따라 곧게 선 빛줄기 (바깥 번짐 · 속성 빛 · 흰 심 세 겹), 그 위를 밝은 불꽃 하나가 위에서 아래로 훑는다.
        /// 예전에는 꺾인 짧은 막대를 이은 번개였는데, 판 경계(곧은 선)와 어긋나 그림이 지그재그로 찢겨 보였고
        /// 돌린 막대의 계단 테두리가 그대로 드러났다 (2026-11-19 「화속성 체인 일러스트가 비뚤비뚤 깨진다」).
        /// 이제 솔기는 판 경계와 정확히 겹쳐 마스크의 계단 테두리를 덮고, 가로 단면이 부드러운 그림이라 기울여도 매끈하다.
        /// </summary>
        private sealed class Bolt
        {
            private readonly RectTransform root, spark;
            private readonly Image bloom, mid, core;
            private readonly float height;
            private readonly Color bright;
            private float sparkAt;

            public Bolt(RectTransform parent, float x, float height, Color tint, Color bright)
            {
                this.height = height;
                this.bright = bright;
                root = Ui.Rect(parent, "Seam");
                root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
                root.anchoredPosition = new Vector2(x, 0);
                root.sizeDelta = new Vector2(10, height);
                // 가로 단면: 가장자리는 투명, 가운데로 갈수록 진하게 → 기운 채로 그려도 테두리가 계단지지 않는다
                var soft = KitArt.Fade((0f, 0f), (0.3f, 0.85f), (0.5f, 1f), (0.7f, 0.85f), (1f, 0f));
                bloom = Line(KitArt.Glow, tint.WithAlpha(0.55f), 150, height * 1.08f);
                mid = Line(soft, bright.WithAlpha(0.95f), 30, height);
                core = Line(soft, Color.white, 9, height);
                // 훑고 지나가는 불꽃: 둥근 빛을 세로로 늘린 것
                var sparkImage = Ui.Rect(root, "Spark").gameObject.AddComponent<Image>();
                sparkImage.sprite = KitArt.Glow;
                sparkImage.color = Color.Lerp(bright, Color.white, 0.6f);
                sparkImage.raycastTarget = false;
                spark = sparkImage.rectTransform;
                spark.anchorMin = spark.anchorMax = new Vector2(0.5f, 0.5f);
                spark.sizeDelta = new Vector2(70, 420);
                sparkAt = Random.value;
                Jitter();
            }

            private Image Line(Sprite sprite, Color color, float width, float h)
            {
                var image = Ui.Rect(root, "Line").gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.color = color;
                image.raycastTarget = false;
                var rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(width, h);
                return image;
            }

            public bool Alive => root != null;

            public void Show(bool on) => root.gameObject.SetActive(on);

            /// <summary>0.06초마다: 빛이 살짝 일렁이고 불꽃이 아래로 내려간다 (끝에 닿으면 위에서 다시).</summary>
            public void Jitter()
            {
                if (root == null)
                    return;
                float pulse = Random.Range(0.82f, 1f);
                bloom.color = bloom.color.WithAlpha(0.45f + 0.2f * pulse);
                mid.rectTransform.sizeDelta = new Vector2(26 + 8 * pulse, height);
                mid.color = bright.WithAlpha(0.8f + 0.2f * pulse);
                core.color = Color.white.WithAlpha(0.85f + 0.15f * pulse);
                sparkAt += 0.07f;
                if (sparkAt > 1.2f)
                    sparkAt = -0.2f;
                spark.anchoredPosition = new Vector2(0, Mathf.Lerp(height / 2, -height / 2, sparkAt));
            }
        }
    }
}
