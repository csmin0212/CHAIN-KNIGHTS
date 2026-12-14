#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChainKnights.Client.Web
{
    /// <summary>
    /// 웹 빌드의 한글 입력. 유니티 웹 입력 칸은 IME 조합을 못 받아서, 입력 칸이 선택되면 그 자리에 HTML 입력 칸을 띄운다
    /// (ChainKnightsNet.jslib CKInput_*). 브라우저가 조합한 글자를 매 프레임 입력 칸에 옮기고, Enter면 제출, Esc면 되돌린다.
    /// 화면마다 따로 붙이지 않는다: 지금 선택된 오브젝트가 입력 칸(TMP · 기본 UI 둘 다)이면 알아서 연다.
    /// </summary>
    public sealed class WebTextInput : MonoBehaviour
    {
        [DllImport("__Internal")] private static extern void CKInput_Open(string value, float x, float y, float w, float h, int maxLength, float fontPx);
        [DllImport("__Internal")] private static extern string CKInput_Value();
        [DllImport("__Internal")] private static extern int CKInput_State();
        [DllImport("__Internal")] private static extern void CKInput_Close();

        private TMP_InputField tmp;
        private InputField ui;
        private string before;
        private readonly Vector3[] corners = new Vector3[4];

        private bool Open => tmp != null || ui != null;
        private Component Field => tmp != null ? (Component)tmp : ui;

        private string Text
        {
            get => tmp != null ? tmp.text : ui != null ? ui.text : "";
            set
            {
                if (tmp != null) tmp.text = value;
                else if (ui != null) ui.text = value;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var go = new GameObject("WebTextInput");
            DontDestroyOnLoad(go);
            go.AddComponent<WebTextInput>();
        }

        private void Update()
        {
            if (Open)
            {
                Follow();
                return;
            }
            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null)
                return;
            var t = selected.GetComponent<TMP_InputField>();
            if (t != null && t.interactable && t.isActiveAndEnabled)
            {
                tmp = t;
                Show(t.text, (RectTransform)t.transform, t.characterLimit, t.textComponent != null ? t.textComponent.fontSize : 24f);
                return;
            }
            var u = selected.GetComponent<InputField>();
            if (u != null && u.interactable && u.isActiveAndEnabled)
            {
                ui = u;
                Show(u.text, (RectTransform)u.transform, u.characterLimit, u.textComponent != null ? u.textComponent.fontSize : 24f);
            }
        }

        private void Show(string value, RectTransform rect, int maxLength, float fontSize)
        {
            before = value;
            rect.GetWorldCorners(corners);
            var canvas = rect.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
            Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            float fontPx = fontSize * (canvas != null ? canvas.scaleFactor : 1f);
            // 유니티는 페이지의 키를 모두 잡아 keypress를 막는다(영문이 HTML 칸에 안 들어간다, 한글 조합만 통과).
            // 칸이 떠 있는 동안은 놓아준다
            WebGLInput.captureAllKeyboardInput = false;
            // 유니티 화면 좌표는 아래가 0, HTML은 위가 0
            CKInput_Open(value ?? "", min.x, Screen.height - max.y, max.x - min.x, max.y - min.y, maxLength, fontPx);
        }

        private void Follow()
        {
            var field = Field;
            if (field == null || !((Behaviour)field).isActiveAndEnabled)
            {
                Finish(false);
                return;
            }
            string value = CKInput_Value() ?? "";
            if (value != Text)
                Text = value; // onValueChanged가 돈다
            int state = CKInput_State();
            if (state == 2)
                Finish(true);
            else if (state == 3)
            {
                Text = before;
                Finish(false);
            }
        }

        private void Finish(bool submit)
        {
            var t = tmp;
            var u = ui;
            tmp = null;
            ui = null;
            CKInput_Close();
            WebGLInput.captureAllKeyboardInput = true;
            var go = t != null ? t.gameObject : u != null ? u.gameObject : null;
            if (go != null && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == go)
                EventSystem.current.SetSelectedGameObject(null);
            if (t != null)
            {
                t.DeactivateInputField();
                t.onEndEdit?.Invoke(t.text);
                if (submit)
                    t.onSubmit?.Invoke(t.text);
            }
            else if (u != null)
            {
                u.DeactivateInputField();
                u.onEndEdit?.Invoke(u.text);
                if (submit)
                    u.onSubmit?.Invoke(u.text);
            }
        }
    }
}
#endif
