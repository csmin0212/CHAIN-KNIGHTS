using System.Collections;
using System.Collections.Generic;
using ChainKnights.Client.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 파티클 타격 이펙트 (Cartoon FX Remaster Free).
    /// 화면 UI는 Screen Space Overlay라 파티클을 그냥 두면 UI 뒤에 가려진다. 그래서 이펙트만 보는 카메라가 따로
    /// 투명 바탕의 1920×1080 그림에 찍고, 그 그림을 UI 층 하나(RawImage)로 얹는다. 적 그림 위 · 데미지 숫자 아래.
    /// UI 좌표 100px = 이펙트 공간 1칸. 이펙트가 하나도 없으면 카메라를 끈다.
    /// Cartoon FX는 에셋 스토어에서 받아 Assets/JMO Assets/에 가져와야 한다 (.gitignore). 없으면 예전 그림 터짐으로 돈다.
    /// </summary>
    public sealed class HitFx : MonoBehaviour
    {
        private const int Layer = 29;
        private const float PixelsPerUnit = 100;
        private static readonly Vector3 Origin = new Vector3(5000, 0, 0);

        private readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
        private readonly List<GameObject> live = new List<GameObject>();
        private Camera cam;
        private RenderTexture target;
        private RawImage view;
        private RectTransform space;
        private int pending;

        /// <summary>layer는 1920×1080 화면 전체를 채우는 UI 층. 그 안에 그림을 하나 깐다.</summary>
        public static HitFx Create(RectTransform layer)
        {
            var fx = new GameObject("HitFxStage").AddComponent<HitFx>();
            fx.Init(layer);
            return fx;
        }

        private void Init(RectTransform layer)
        {
            // 흔들림은 우리 쪽 Shake가, 점광원은 2D 렌더러라 쓸모가 없다: Cartoon FX 쪽 기능을 끈다.
            // 저장소가 공개라 Cartoon FX 원본은 깃에 없다 (에셋 스토어 약관). 패키지가 없는 사본에서도 컴파일되도록 이름으로 찾는다.
            var effect = System.Type.GetType("CartoonFX.CFXR_Effect, CFXRRuntime");
            effect?.GetField("GlobalDisableCameraShake")?.SetValue(null, true);
            effect?.GetField("GlobalDisableLights")?.SetValue(null, true);
            var library = Resources.Load<HitFxLibrary>("Fx/HitFxLibrary");
            if (library != null)
                foreach (var prefab in library.Prefabs)
                    if (prefab != null)
                        prefabs[prefab.name] = prefab;

            target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { name = "HitFx", antiAliasing = 1 };
            cam = new GameObject("HitFxCamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.transform.position = Origin + new Vector3(0, 0, -50);
            cam.orthographic = true;
            cam.orthographicSize = 1080 / 2f / PixelsPerUnit;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << Layer;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.targetTexture = target;
            cam.enabled = false;
            if (Camera.main != null)
                Camera.main.cullingMask &= ~(1 << Layer);

            space = layer;
            view = Ui.Rect(layer, "HitFxView").gameObject.AddComponent<RawImage>();
            view.rectTransform.Fill();
            view.texture = target;
            view.raycastTarget = false;
            var shader = Resources.Load<Shader>("Shaders/UiPremultiplied");
            if (shader != null)
                view.material = new Material(shader);
            view.enabled = false;
        }

        public bool Has(string name) => prefabs.ContainsKey(name);

        /// <summary>
        /// at 자리(UI)에서 이펙트를 튼다. offset은 UI px, scale은 프리팹 크기 배율, angle은 화면 기준 회전(도), speed는 재생 속도.
        /// tilt는 X축 회전 (바닥에 눕혀 만든 이펙트를 세울 때 -90).
        /// </summary>
        public void Play(string name, RectTransform at, float scale = 1, float angle = 0, float speed = 1, float delay = 0, Vector2 offset = default, float tilt = 0, Color? tint = null, bool smoke = true)
        {
            if (at == null || !prefabs.TryGetValue(name, out var prefab))
                return;
            Vector3 local = space.InverseTransformPoint(at.position);
            var point = new Vector2(local.x, local.y) + offset;
            if (delay > 0)
                StartCoroutine(Later(delay, () => Spawn(prefab, point, scale, angle, speed, tilt, tint, smoke)));
            else
                Spawn(prefab, point, scale, angle, speed, tilt, tint, smoke);
        }

        /// <summary>UI 좌표(화면 가운데가 0, 위가 +y)로 직접 튼다. 확인용 진열장이 쓴다.</summary>
        public void PlayAt(string name, Vector2 point, float scale = 1, float angle = 0, float speed = 1, float tilt = 0)
        {
            if (prefabs.TryGetValue(name, out var prefab))
                Spawn(prefab, point, scale, angle, speed, tilt, null, true);
        }

        public IEnumerable<string> Names => prefabs.Keys;

        private IEnumerator Later(float delay, System.Action run)
        {
            pending++;
            Show(true);
            yield return new WaitForSeconds(delay);
            pending--;
            run();
        }

        private void Spawn(GameObject prefab, Vector2 point, float scale, float angle, float speed, float tilt, Color? tint, bool smoke)
        {
            var position = Origin + new Vector3(point.x / PixelsPerUnit, point.y / PixelsPerUnit, 0);
            var rotation = Quaternion.Euler(0, 0, angle) * Quaternion.Euler(tilt, 0, 0) * prefab.transform.rotation;
            var go = Instantiate(prefab, position, rotation, transform);
            go.transform.localScale = prefab.transform.localScale * scale;
            float longest = 0.3f;
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = Layer;
            // 폭발 뒤 연기는 적 그림을 오래 가린다: 필요하면 「Smoke」 층을 끈다
            if (!smoke)
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (t != go.transform && t.name.Contains("Smoke"))
                        t.gameObject.SetActive(false);
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(false))
            {
                var main = ps.main;
                main.loop = false;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpeed *= speed;
                if (tint.HasValue)
                    Tint(ps, tint.Value);
                float end = (main.startDelay.constantMax + main.duration + main.startLifetime.constantMax) / Mathf.Max(0.05f, main.simulationSpeed);
                longest = Mathf.Max(longest, end);
            }
            // CFXR_Effect가 다 타면 스스로 지우지만, 고리 효과가 남지 않게 한 번 더 기한을 둔다
            Destroy(go, Mathf.Min(longest + 0.2f, 6f));
            live.Add(go);
            Show(true);
        }

        /// <summary>시작 색에 곱한다. 흰 검기(PLAIN)를 바람 · 빛 · 어둠 색으로 물들일 때 쓴다.</summary>
        private static void Tint(ParticleSystem ps, Color tint)
        {
            var main = ps.main;
            var c = main.startColor;
            switch (c.mode)
            {
                case ParticleSystemGradientMode.Color:
                    c.color *= tint;
                    break;
                case ParticleSystemGradientMode.TwoColors:
                    c.colorMin *= tint;
                    c.colorMax *= tint;
                    break;
                case ParticleSystemGradientMode.Gradient:
                case ParticleSystemGradientMode.RandomColor:
                    c.gradient = Tint(c.gradient, tint);
                    break;
                case ParticleSystemGradientMode.TwoGradients:
                    c.gradientMin = Tint(c.gradientMin, tint);
                    c.gradientMax = Tint(c.gradientMax, tint);
                    break;
            }
            main.startColor = c;
        }

        private static Gradient Tint(Gradient source, Color tint)
        {
            if (source == null)
                return null;
            var keys = source.colorKeys;
            for (int i = 0; i < keys.Length; i++)
                keys[i].color *= tint;
            var result = new Gradient { mode = source.mode };
            result.SetKeys(keys, source.alphaKeys);
            return result;
        }

        private void Show(bool on)
        {
            if (cam.enabled != on)
            {
                cam.enabled = on;
                view.enabled = on;
            }
        }

        private void LateUpdate()
        {
            live.RemoveAll(go => go == null);
            if (live.Count == 0 && pending == 0)
                Show(false);
        }

        /// <summary>화면을 바꿀 때: 남은 이펙트를 모두 걷는다.</summary>
        public void Clear()
        {
            StopAllCoroutines();
            pending = 0;
            foreach (var go in live)
                if (go != null)
                    Destroy(go);
            live.Clear();
            Show(false);
        }

        private void OnDestroy()
        {
            if (target != null)
                target.Release();
        }
    }
}
