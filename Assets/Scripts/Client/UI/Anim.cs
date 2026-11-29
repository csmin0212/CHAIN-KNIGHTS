using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.UI
{
    /// <summary>메뉴 화면들이 같이 쓰는 짧은 움직임 (코루틴). 전투 화면은 자기 연출 도구를 따로 갖고 있다.</summary>
    public static class Anim
    {
        public static float Ease(float t) => 1 - (1 - t) * (1 - t) * (1 - t);

        /// <summary>
        /// 움직이던 것이 중간에 지워지면(화면을 다시 그림) 조용히 멈춘다. 코루틴은 화면(BattleScreen)이 돌려서 지워진 뒤에도 남는다:
        /// 강화를 빠르게 누르면 지워진 버튼 · 떠오르는 숫자를 건드려 예외가 연달아 나고, 안전망이 타이틀로 돌려보냈다 (2026-11-19).
        /// </summary>
        public static IEnumerator Tween(float duration, Action<float> step)
        {
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (!Step(step, Ease(t / duration)))
                    yield break;
                yield return null;
            }
            Step(step, 1);
        }

        private static bool Step(Action<float> step, float t)
        {
            try
            {
                step(t);
                return true;
            }
            catch (MissingReferenceException) { return false; }
            catch (NullReferenceException) { return false; }
        }

        /// <summary>작게 시작해서 살짝 넘쳤다가 제 크기로.</summary>
        public static IEnumerator Pop(Transform target, float duration = 0.25f)
        {
            yield return Tween(duration, t => target.localScale = Vector3.one * (0.6f + 0.4f * t + 0.15f * Mathf.Sin(t * Mathf.PI)));
            if (target != null)
                target.localScale = Vector3.one;
        }

        public static IEnumerator Punch(Transform target, float amount, float duration)
        {
            yield return Tween(duration, t => target.localScale = Vector3.one * (1 + amount * Mathf.Sin(t * Mathf.PI)));
            if (target != null)
                target.localScale = Vector3.one;
        }

        /// <summary>가로로 접었다가 펴면서 중간에 바꾸기 (카드 뒤집기).</summary>
        public static IEnumerator Flip(Transform target, Action swap, float duration = 0.24f)
        {
            yield return Tween(duration * 0.45f, t => target.localScale = new Vector3(1 - t, 1 + 0.08f * t, 1));
            if (target == null)
                yield break;
            swap();
            yield return Tween(duration * 0.55f, t => target.localScale = new Vector3(t, 1.08f - 0.08f * t, 1));
            if (target != null)
                target.localScale = Vector3.one;
        }

        /// <summary>그림(fx_*)을 잠깐 키우며 사라지게 한다.</summary>
        public static IEnumerator Burst(Image image, Color tint, float duration = 0.5f)
        {
            var rect = image.rectTransform;
            yield return Tween(duration, t =>
            {
                rect.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.25f, t);
                image.color = tint.WithAlpha(1 - t * t);
            });
            if (image != null)
                UnityEngine.Object.Destroy(image.gameObject);
        }
    }
}
