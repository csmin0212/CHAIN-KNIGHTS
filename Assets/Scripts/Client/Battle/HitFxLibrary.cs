using UnityEngine;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 타격 이펙트 프리팹 목록 (Cartoon FX Remaster Free). Resources/Fx/HitFxLibrary에 있어야 빌드에 프리팹 · 셰이더가 같이 들어간다.
    /// 목록은 빌드 직전에 Editor/HitFxLibraryBuilder가 「CFXR Prefabs」 폴더를 훑어 새로 채운다.
    /// </summary>
    public sealed class HitFxLibrary : ScriptableObject
    {
        public GameObject[] Prefabs = new GameObject[0];
    }
}
