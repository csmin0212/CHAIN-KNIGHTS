using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Text;
using ChainKnights.Core.Town;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ChainKnights.Client.Battle
{
    /// <summary>
    /// 세계 지도 (M · Esc 메뉴 「지도」). 맵 열두 곳을 상자로, 출구를 선으로, 지금 있는 곳은 금테, 의뢰가 있는 곳은 「!」.
    /// 그림 지도가 아니라 쯔꾸르식 안내판: 어디로 가야 하는지만 보여 준다.
    /// </summary>
    public sealed partial class BattleScreen
    {
        private RectTransform worldMap;

        // 상자 자리 (1200×680 판 안, 왼쪽 위 기준)
        private static readonly Dictionary<string, Vector2> WorldMapSpots = new Dictionary<string, Vector2>
        {
            ["hill"] = new Vector2(150, 130), ["spring"] = new Vector2(1110, 130),
            ["farm"] = new Vector2(150, 250), ["field"] = new Vector2(400, 250), ["forest"] = new Vector2(650, 250), ["fairy"] = new Vector2(900, 250), ["deep"] = new Vector2(1110, 250),
            ["alley"] = new Vector2(150, 370), ["plaza"] = new Vector2(400, 370), ["gate"] = new Vector2(650, 370), ["pass"] = new Vector2(900, 370), ["ruins"] = new Vector2(1110, 370),
            ["olgahouse"] = new Vector2(90, 490), ["storehouse"] = new Vector2(230, 490), ["summit"] = new Vector2(1110, 490),
            ["hall"] = new Vector2(330, 600), ["inn"] = new Vector2(470, 600), ["supply"] = new Vector2(610, 600), ["smithy"] = new Vector2(750, 600), ["house"] = new Vector2(890, 600),
        };

        private void ToggleWorldMap()
        {
            if (worldMap != null)
            {
                Destroy(worldMap.gameObject);
                worldMap = null;
                return;
            }
            if (lobbyHud == null || dialogue != null || townList != null)
                return;
            Sound.Play("sfx_button");
            worldMap = Ui.Rect(overlayLayer, "WorldMap").Fill();
            var dim = Ui.Rect(worldMap, "Dim").gameObject.AddComponent<Image>();
            dim.color = Kit.Night.WithAlpha(0.82f);
            dim.rectTransform.Fill(inset: -200);
            Ui.MakeButton(dim, ToggleWorldMap, hoverScale: 1f, sound: false);

            float w = 1200, h = 680;
            var panel = Kit.Glass(worldMap, "Panel", w, h);
            panel.rectTransform.At(0.5f, 0.5f, 0, 0, w, h);
            Kit.Emblem(panel.transform, 56).rectTransform.TopLeft(34, 22, 56, 56);
            Kit.Label(panel.transform, L.T("lobby.map.title"), 34, Kit.Text).rectTransform.TopLeft(104, 22, w - 140, 56);
            Kit.Hairline(panel.transform, 34, 94, w - 68, 0.6f);
            var hint = Kit.Label(panel.transform, L.T("lobby.map.hint"), 18, Kit.Dim, TextAlignmentOptions.MidlineRight);
            hint.rectTransform.TopLeft(w - 460, 34, 420, 32);

            // 선 (출구). 양쪽 다 상자가 있을 때만
            var drawn = new HashSet<string>();
            foreach (var map in TownData.Maps)
                foreach (var exit in map.Exits)
                {
                    if (!WorldMapSpots.TryGetValue(map.Id, out var a) || !WorldMapSpots.TryGetValue(exit.ToMap, out var b)) continue;
                    string key = string.CompareOrdinal(map.Id, exit.ToMap) < 0 ? map.Id + "|" + exit.ToMap : exit.ToMap + "|" + map.Id;
                    if (!drawn.Add(key)) continue;
                    var line = Ui.Box(panel.transform, "Line", Kit.Cyan.WithAlpha(0.35f), 2);
                    var delta = b - a;
                    line.rectTransform.anchorMin = line.rectTransform.anchorMax = new Vector2(0, 1);
                    line.rectTransform.pivot = new Vector2(0, 0.5f);
                    line.rectTransform.anchoredPosition = new Vector2(a.x, -a.y);
                    line.rectTransform.sizeDelta = new Vector2(delta.magnitude, 3);
                    line.rectTransform.localEulerAngles = new Vector3(0, 0, Mathf.Atan2(-delta.y, delta.x) * Mathf.Rad2Deg);
                    line.raycastTarget = false;
                }

            // 상자
            foreach (var map in TownData.Maps)
            {
                if (!WorldMapSpots.TryGetValue(map.Id, out var at)) continue;
                bool here = map.Id == townMapId;
                bool interior = map.Width < 3000;
                float bw = interior ? 124 : 190, bh = interior ? 46 : 64;
                var node = Ui.Plate(panel.transform, "Map_" + map.Id, 0.96f, 8, here ? Ui.Hex("#1F3A55") : Kit.Night, here ? Kit.Gold : Kit.Cyan.WithAlpha(0.35f));
                node.rectTransform.anchorMin = node.rectTransform.anchorMax = new Vector2(0, 1);
                node.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                node.rectTransform.anchoredPosition = new Vector2(at.x, -at.y);
                node.rectTransform.sizeDelta = new Vector2(bw, bh);
                node.raycastTarget = false;
                var name = Kit.Label(node.transform, L.T(map.NameKey), interior ? 17 : 21, here ? Kit.Gold : Kit.Text, TextAlignmentOptions.Center, here ? Kit.Face.Bold : Kit.Face.Regular, Kit.Look.Plain);
                name.rectTransform.Fill();
                name.raycastTarget = false;
                // 의뢰가 있는 사람이 있는 맵: 「!」
                bool quest = TownData.Npcs.Any(n => n.Map == map.Id && TownProgress.Marker(profile, n, myJob) == "!");
                if (quest)
                {
                    var bang = Ui.Circle(node.transform, "Bang", Kit.Gold);
                    bang.rectTransform.At(1, 1, -2, 2, 26, 26);
                    bang.raycastTarget = false;
                    var mark = Kit.Label(bang.transform, "!", 18, Kit.Night, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain);
                    mark.rectTransform.Fill();
                    mark.raycastTarget = false;
                }
                if (here)
                {
                    var me = Kit.Label(node.transform, L.T("lobby.me"), 14, Kit.Gold, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain);
                    me.rectTransform.At(0.5f, 0, 0, -14, bw, 20);
                    me.raycastTarget = false;
                }
            }
            StartCoroutine(Pop(panel.rectTransform));
        }

        /// <summary>M · Esc로 닫는다. 지도가 열려 있으면 true (다른 입력은 막는다).</summary>
        private bool UpdateWorldMap(Keyboard keyboard, Gamepad pad)
        {
            if (worldMap == null)
                return false;
            if ((keyboard != null && (keyboard.mKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame)) || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame)))
                ToggleWorldMap();
            return true;
        }
    }
}
