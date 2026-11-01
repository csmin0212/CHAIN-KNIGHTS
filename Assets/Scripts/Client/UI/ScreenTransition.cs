using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.UI
{
    /// <summary>
    /// 화면 전환 연출. 화면을 바꾸는 쪽은 지금처럼 지우고 새로 그리기만 하고, 그 직전에 Change를 부른다.
    /// Change는 지금 화면을 통째로 "떠나는 화면"으로 옮겨 두고 (지우지 않고), 새 화면이 그 아래에 그려진 뒤에 연출로 바꿔 끼운다.
    ///   Fade  — 보통 이동: 떠나는 화면이 살짝 밀리며 어두워지고, 새 화면이 검정에서 밝아진다 (0.45초).
    ///   Slash — 큰 순간(출격·결과): 비스듬한 남색 띠가 왼쪽에서 화면을 가르고 지나간다. 출격이면 띠 위에 의뢰 카드가 머문다.
    /// 캔버스 맨 위의 따로 된 오브젝트에서 돌아서, 화면 쪽이 코루틴을 모두 멈춰도 연출은 끝까지 간다.
    /// </summary>
    public sealed class ScreenTransition : MonoBehaviour
    {
        public enum Kind { Fade, Slash }

        /// <summary>출격 카드 (QUEST START): 의뢰 일러스트 위에 큰 제목과 의뢰 이름.</summary>
        public sealed class Card
        {
            public Sprite Art;
            public string Kicker;
            public string Title;
            public string Detail;
        }

        private const float BandWidth = 2900, BandHeight = 1140, Slant = 0.14f;
        private const float BandHome = 960 + BandWidth / 2;

        private RectTransform rect;
        private Coroutine running;
        private readonly List<GameObject> spawned = new List<GameObject>();

        /// <summary>연출이 진행 중인지.</summary>
        public bool Busy => running != null;

        public static ScreenTransition Create(RectTransform canvas)
        {
            var holder = Ui.Rect(canvas, "Transition");
            holder.Fill();
            holder.SetAsLastSibling();
            var transition = holder.gameObject.AddComponent<ScreenTransition>();
            transition.rect = holder;
            return transition;
        }

        /// <summary>
        /// 지금 화면을 떠나는 화면으로 옮기고 연출을 시작한다. 이 다음에 부른 쪽이 새 화면을 그린다.
        /// background는 바탕 그림 (복사해서 함께 떠난다), root와 layers는 화면 층들. onDone은 연출이 끝나면 (중간에 다른 전환으로 끊기면 부르지 않는다).
        /// </summary>
        public void Change(Kind kind, Image background, RectTransform root, IList<RectTransform> layers, Card card = null, Action onDone = null)
        {
            Cancel();
            var leaving = Leaving(background, root, layers, out bool empty);
            running = StartCoroutine(kind == Kind.Slash
                ? SlashRoutine(leaving, card, null, onDone)
                : FadeRoutine(leaving, empty, onDone));
        }

        /// <summary>지금 화면은 그대로 두고 띠로 덮었다가, 덮인 동안 onCovered로 새 층을 얹고 걷어 낸다 (전투 → 결과).</summary>
        public void Sweep(Action onCovered, Action onDone = null)
        {
            Cancel();
            running = StartCoroutine(SlashRoutine(null, null, onCovered, onDone));
        }

        /// <summary>진행 중인 연출을 바로 끝낸다 (떠나는 화면과 띠를 치운다).</summary>
        public void Cancel()
        {
            if (running != null)
                StopCoroutine(running);
            running = null;
            foreach (var go in spawned)
            {
                if (go != null)
                    Destroy(go);
            }
            spawned.Clear();
        }

        private GameObject Spawn(GameObject go)
        {
            spawned.Add(go);
            return go;
        }

        /// <summary>바탕 그림을 복사하고, 각 층의 자식을 같은 자리 그대로 떠나는 화면으로 옮긴다. 옮긴 것들의 우리 코드(키 입력 등)는 끈다.</summary>
        private RectTransform Leaving(Image background, RectTransform root, IList<RectTransform> layers, out bool empty)
        {
            var leaving = Ui.Rect(rect, "Leaving");
            leaving.Fill();
            Spawn(leaving.gameObject);
            if (background != null && background.sprite != null)
            {
                var copy = Instantiate(background.gameObject, leaving, false);
                copy.name = "Background";
            }
            var mirror = Ui.Rect(leaving, "Root");
            mirror.anchorMin = root.anchorMin;
            mirror.anchorMax = root.anchorMax;
            mirror.offsetMin = root.offsetMin;
            mirror.offsetMax = root.offsetMax;
            int moved = 0;
            foreach (var layer in layers)
            {
                var copy = Ui.Rect(mirror, layer.name);
                copy.anchorMin = layer.anchorMin;
                copy.anchorMax = layer.anchorMax;
                copy.offsetMin = layer.offsetMin;
                copy.offsetMax = layer.offsetMax;
                copy.anchoredPosition = layer.anchoredPosition;
                var children = new List<Transform>();
                foreach (Transform child in layer)
                    children.Add(child);
                foreach (var child in children)
                    child.SetParent(copy, false);
                moved += children.Count;
            }
            foreach (var behaviour in leaving.GetComponentsInChildren<MonoBehaviour>(true))
            {
                string space = behaviour.GetType().Namespace;
                if (space != null && space.StartsWith("ChainKnights"))
                    behaviour.enabled = false;
            }
            var group = leaving.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            empty = moved == 0;
            return leaving;
        }

        // ───────────── Fade ─────────────

        private IEnumerator FadeRoutine(RectTransform leaving, bool empty, Action onDone)
        {
            // 떠나는 화면 아래에 검정을 깔아 두고 (새 화면을 가린다), 떠나는 화면을 먼저 걷는다.
            var veil = Ui.Rect(rect, "Veil").gameObject.AddComponent<Image>();
            Spawn(veil.gameObject);
            veil.color = Ui.Ink;
            veil.rectTransform.Fill();
            veil.raycastTarget = true;
            veil.transform.SetSiblingIndex(leaving.GetSiblingIndex());

            if (!empty)
            {
                var group = leaving.GetComponent<CanvasGroup>();
                yield return Tween(0.17f, t =>
                {
                    float k = t * t;
                    group.alpha = 1 - k;
                    leaving.anchoredPosition = new Vector2(-28 * k, 0);
                });
            }
            Destroy(leaving.gameObject);
            veil.raycastTarget = false;
            yield return Tween(empty ? 0.35f : 0.28f, t => veil.color = Ui.Ink.WithAlpha(1 - Anim.Ease(t)));
            Destroy(veil.gameObject);
            spawned.Clear();
            running = null;
            onDone?.Invoke();
        }

        // ───────────── Slash ─────────────

        private IEnumerator SlashRoutine(RectTransform leaving, Card card, Action onCovered, Action onDone)
        {
            var band = Band();
            Sound.Play("sfx_cutin", "sfx_card_flip", 0.55f);
            yield return Tween(0.3f, t => band.anchoredPosition = new Vector2(Mathf.Lerp(-BandHome, 0, InOut(t)), 0));

            if (leaving != null)
                Destroy(leaving.gameObject);
            onCovered?.Invoke();

            if (card != null)
                yield return ShowCard(band, card);
            else
                yield return Wait(0.06f);

            yield return Tween(0.36f, t => band.anchoredPosition = new Vector2(Mathf.Lerp(0, BandHome, InOut(t)), 0));
            Destroy(band.gameObject);
            spawned.Clear();
            running = null;
            onDone?.Invoke();
        }

        /// <summary>
        /// 남색 평행사변형 띠 (왼쪽 위에서 왼쪽 아래로 기운 두 변). 두 변에 하늘색과 금색 실선.
        /// 띠가 마스크라서, 위에 얹은 출격 카드는 띠 모양으로 잘리고 띠와 함께 빠져나간다.
        /// </summary>
        private RectTransform Band()
        {
            var band = Ui.Rect(rect, "Slash").gameObject.AddComponent<Image>();
            Spawn(band.gameObject);
            float s = Slant * 100;
            band.sprite = KitArt.Draw("slash", 256, 100, pen => pen.Fill(1f, s, 0, 100, 0, 100 - s, 100, 0, 100));
            band.color = Ui.Hex("#0B1322");
            band.raycastTarget = true;
            var bandRect = band.rectTransform;
            bandRect.anchorMin = bandRect.anchorMax = new Vector2(0.5f, 0.5f);
            bandRect.sizeDelta = new Vector2(BandWidth, BandHeight);
            bandRect.anchoredPosition = new Vector2(-BandHome, 0);
            band.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            // 두 비스듬한 변을 따라 실선 (왼쪽은 하늘색, 오른쪽은 하늘색 + 금색 두 줄)
            float angle = Mathf.Atan2(BandWidth * Slant, BandHeight) * Mathf.Rad2Deg;
            float length = BandHeight / Mathf.Cos(angle * Mathf.Deg2Rad) + 20;
            // 띠가 마스크라 선은 띠 안쪽 절반만 보인다. 변의 위쪽이 오른쪽으로 기울었으니 시계 방향으로 돌린다.
            void Edge(float x, Color color, float width)
            {
                var line = Ui.Rect(bandRect, "Edge").gameObject.AddComponent<Image>();
                line.color = color;
                line.raycastTarget = false;
                var r = line.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
                r.sizeDelta = new Vector2(width, length);
                r.anchoredPosition = new Vector2(x, 0);
                r.localEulerAngles = new Vector3(0, 0, -angle);
            }
            float mid = BandWidth / 2 - BandWidth * Slant / 2;
            Edge(-mid, Kit.Cyan.WithAlpha(0.9f), 8);
            Edge(mid, Kit.Cyan.WithAlpha(0.9f), 8);
            Edge(mid - 18, Kit.Gold.WithAlpha(0.8f), 2);
            return bandRect;
        }

        /// <summary>
        /// 출격 카드: 의뢰 일러스트를 화면 가득, 왼쪽을 어둡게 깔고 작은 영문 머리말 · 큰 금빛 QUEST START · 의뢰 이름 · 실선 · 한 줄 설명.
        /// 그림은 머무는 동안 천천히 다가오고 (1.06 → 1), 글자는 왼쪽에서 미끄러져 들어온다.
        /// </summary>
        private IEnumerator ShowCard(RectTransform band, Card card)
        {
            var root = Ui.Rect(band, "Card");
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(1920, 1080);
            root.anchoredPosition = Vector2.zero;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0;
            group.blocksRaycasts = false;

            Image art = null;
            if (card.Art != null)
            {
                art = Ui.Rect(root, "Art").gameObject.AddComponent<Image>();
                art.sprite = card.Art;
                art.raycastTarget = false;
                float scale = Mathf.Max(1920 / card.Art.rect.width, 1080 / card.Art.rect.height);
                art.rectTransform.At(0.5f, 0.5f, 0, 0, card.Art.rect.width * scale, card.Art.rect.height * scale);
            }
            Kit.Fade(root, "Shade", Ui.Hex("#080E1A"), (0, 0.9f), (0.45f, 0.55f), (0.75f, 0.1f), (1, 0)).rectTransform.Fill();
            Kit.FadeUp(root, "Floor", Ui.Hex("#080E1A"), (0, 0.85f), (0.4f, 0f), (1, 0)).rectTransform.Fill();

            var text = Ui.Rect(root, "Text");
            text.Fill();
            // Cinzel의 띄어쓰기는 좁아서 넓은 자간에서 묻힌다: 머리말의 빈칸은 일부러 넓힌다
            Kit.Emblem(text, 84).rectTransform.TopLeft(132, 520, 84, 84);
            Kit.Label(text, (card.Kicker ?? "").Replace(" ", "<space=0.7em>"), 22, Kit.Cyan, face: Kit.Face.Title, spacing: 40).rectTransform.TopLeft(236, 548, 900, 32);
            var title = Kit.Label(text, "QUEST START", 104, Color.white, face: Kit.Face.Title, spacing: 6);
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(Ui.Hex("#FFF4CF"), Ui.Hex("#FFF4CF"), Ui.Hex("#B5853E"), Ui.Hex("#B5853E"));
            title.rectTransform.TopLeft(126, 600, 1400, 130);
            Kit.Label(text, card.Title, 46, Kit.Text).rectTransform.TopLeft(132, 738, 1400, 60);
            Kit.Hairline(text, 132, 812, 980, 0.8f);
            Kit.Label(text, card.Detail, 24, Kit.Dim).rectTransform.TopLeft(134, 826, 1400, 36);

            const float hold = 1.35f;
            float total = 0.22f + hold;
            for (float t = 0; t < total; t += Step)
            {
                float k = Anim.Ease(Mathf.Clamp01(t / 0.22f));
                group.alpha = k;
                text.anchoredPosition = new Vector2(-70 * (1 - Anim.Ease(Mathf.Clamp01(t / 0.45f))), 0);
                if (art != null)
                    art.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.06f, 1f, Mathf.Clamp01(t / total));
                yield return null;
            }
        }

        // ───────────── 도구 ─────────────

        private static float InOut(float t) => t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2;

        /// <summary>
        /// 한 프레임에 흐르는 시간 (최대 1/30초). 새 화면을 그리는 첫 프레임이 무거워도 (글꼴 아틀라스, 흐린 배경)
        /// 연출이 건너뛰지 않고 끝까지 보이게 한다.
        /// </summary>
        private static float Step => Mathf.Min(Time.unscaledDeltaTime, 1f / 30);

        private static IEnumerator Tween(float duration, Action<float> step)
        {
            for (float t = 0; t < duration; t += Step)
            {
                step(Mathf.Clamp01(t / duration));
                yield return null;
            }
            step(1);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds; t += Step)
                yield return null;
        }
    }
}
