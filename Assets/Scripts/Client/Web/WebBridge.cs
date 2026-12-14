using System.Runtime.InteropServices;

namespace ChainKnights.Client.Web
{
    /// <summary>
    /// 웹 빌드(브라우저)와 데스크톱을 가르는 곳. 브라우저 쪽 함수는 Assets/Plugins/WebGL/ChainKnightsNet.jslib.
    /// 데스크톱 · 에디터에서는 아무것도 하지 않는다.
    /// </summary>
    public static class WebBridge
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        public const bool IsWeb = true;

        [DllImport("__Internal")] private static extern string CKWeb_Query(string name);
        [DllImport("__Internal")] private static extern void CKWeb_SyncFs();

        /// <summary>주소창 인자 (?server=wss://...). 없으면 빈 문자열.</summary>
        public static string Query(string name) => CKWeb_Query(name) ?? "";

        /// <summary>저장 파일을 쓴 뒤: 브라우저 저장소(IndexedDB)로 내보낸다.</summary>
        public static void SyncFiles() => CKWeb_SyncFs();
#else
        public const bool IsWeb = false;

        public static string Query(string name) => "";

        public static void SyncFiles() { }
#endif
    }
}
