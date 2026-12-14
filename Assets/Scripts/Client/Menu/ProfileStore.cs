using System;
using System.IO;
using ChainKnights.Core.Profile;
using UnityEngine;

namespace ChainKnights.Client.Menu
{
    /// <summary>
    /// 플레이어 데이터를 기기에 저장한다 (persistentDataPath/profile.json).
    /// 파일이 없거나 깨졌으면 새로 시작한다. 서버가 생기면 이 클래스만 서버 요청으로 바꾼다.
    /// </summary>
    public static class ProfileStore
    {
        /// <summary>true면 디스크에 쓰지 않는다 (-autoshot 같은 확인용 실행이 내 저장을 건드리지 않게).</summary>
        public static bool ReadOnly;

        private static string FilePath => Path.Combine(Application.persistentDataPath, "profile.json");

        public static PlayerProfile Load()
        {
            if (!ReadOnly && File.Exists(FilePath))
            {
                try
                {
                    var profile = JsonUtility.FromJson<PlayerProfile>(File.ReadAllText(FilePath));
                    if (profile != null)
                    {
                        profile.Repair();
                        return profile;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"저장 파일을 읽지 못해 새로 시작합니다: {e.Message}");
                }
            }
            var fresh = PlayerProfile.CreateNew();
            Save(fresh);
            return fresh;
        }

        public static void Save(PlayerProfile profile)
        {
            if (ReadOnly)
                return;
            // 임시 파일에 다 쓴 다음 바꿔치기: 쓰는 도중에 꺼져도 이전 저장이 남는다.
            string temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonUtility.ToJson(profile, true));
            if (File.Exists(FilePath))
                File.Delete(FilePath);
            File.Move(temp, FilePath);
            Web.WebBridge.SyncFiles(); // 웹 빌드: 브라우저 저장소로 내보내기
        }
    }
}
