using System.Collections.Generic;
using System.Linq;
using ChainKnights.Client.UI;
using ChainKnights.Core.Battle;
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
    /// 양피지 지형 그림 위에 장소 이름과 이동 경로·현재 위치·의뢰 표식을 얹는다.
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

            float w = 1540, h = 680;
            var panel = Kit.Glass(worldMap, "Panel", w, h);
            panel.rectTransform.At(0.5f, 0.5f, 0, 0, w, h);
            Kit.Emblem(panel.transform, 56).rectTransform.TopLeft(34, 22, 56, 56);
            Kit.Label(panel.transform, L.T("lobby.map.title"), 34, Kit.Text).rectTransform.TopLeft(104, 22, w - 140, 56);
            Kit.Hairline(panel.transform, 34, 94, w - 68, 0.6f);
            var hint = Kit.Label(panel.transform, L.T("lobby.map.hint"), 18, Kit.Dim, TextAlignmentOptions.MidlineRight);
            hint.rectTransform.TopLeft(w - 460, 34, 420, 32);

            // 그림 지도 (UI/world_map.png, 1200×580). 파일만 넣으면 선·상자 밑에 깔린다. 없으면 지금처럼 선과 상자만.
            var mapArt = Art.Get("UI/world_map");
            if (mapArt != null)
            {
                var art = Ui.Rect(panel.transform, "MapArt").gameObject.AddComponent<Image>();
                art.sprite = mapArt;
                art.color = Color.white.WithAlpha(0.92f);
                art.raycastTarget = false;
                art.rectTransform.TopLeft(0, 100, 1200, 580);
            }

            // 선 (출구). 양쪽 다 상자가 있을 때만
            var drawn = new HashSet<string>();
            foreach (var map in TownData.Maps)
                foreach (var exit in map.Exits)
                {
                    if (!WorldMapSpots.TryGetValue(map.Id, out var a) || !WorldMapSpots.TryGetValue(exit.ToMap, out var b)) continue;
                    string key = string.CompareOrdinal(map.Id, exit.ToMap) < 0 ? map.Id + "|" + exit.ToMap : exit.ToMap + "|" + map.Id;
                    if (!drawn.Add(key)) continue;
                    var line = Ui.Box(panel.transform, "Line", Kit.Cyan.WithAlpha(mapArt != null ? 0.2f : 0.35f), 2);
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
                // 그림 지도가 있으면 상자는 이름표 크기로 줄여 그림이 보이게 한다
                float bw = mapArt != null ? (interior ? 104 : 150) : interior ? 124 : 190, bh = mapArt != null ? (interior ? 32 : 40) : interior ? 46 : 64;
                var node = Ui.Plate(panel.transform, "Map_" + map.Id, mapArt != null ? 0.8f : 0.96f, 8, here ? Ui.Hex("#1F3A55") : Kit.Night, here ? Kit.Gold : Kit.Cyan.WithAlpha(0.35f));
                node.rectTransform.anchorMin = node.rectTransform.anchorMax = new Vector2(0, 1);
                node.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                node.rectTransform.anchoredPosition = new Vector2(at.x, -at.y);
                node.rectTransform.sizeDelta = new Vector2(bw, bh);
                node.raycastTarget = false;
                var name = Kit.Label(node.transform, L.T(map.NameKey), mapArt != null ? (interior ? 15 : 18) : interior ? 17 : 21, here ? Kit.Gold : Kit.Text, TextAlignmentOptions.Center, here ? Kit.Face.Bold : Kit.Face.Regular, Kit.Look.Plain);
                name.rectTransform.Fill();
                name.raycastTarget = false;
                // 의뢰가 있는 사람이 있는 맵: 「!」
                bool quest = TownData.Npcs.Any(n => n.Map == map.Id && TownProgress.Marker(profile, n, myJob) == "!");
                if (quest)
                {
                    var questIcon = Art.Get("Icons/icon_map_quest");
                    if (questIcon != null)
                    {
                        var marker = Ui.Rect(node.transform, "QuestMarker").gameObject.AddComponent<Image>();
                        marker.sprite = questIcon;
                        marker.preserveAspect = true;
                        marker.rectTransform.At(1, 1, -2, 2, 26, 26);
                        marker.raycastTarget = false;
                    }
                    else
                    {
                        var bang = Ui.Circle(node.transform, "Bang", Kit.Gold);
                        bang.rectTransform.At(1, 1, -2, 2, 26, 26);
                        bang.raycastTarget = false;
                        var mark = Kit.Label(bang.transform, "!", 18, Kit.Night, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain);
                        mark.rectTransform.Fill();
                        mark.raycastTarget = false;
                    }
                }
                if (here)
                {
                    var hereIcon = Art.Get("Icons/icon_map_here");
                    if (hereIcon != null)
                    {
                        var marker = Ui.Rect(node.transform, "HereMarker").gameObject.AddComponent<Image>();
                        marker.sprite = hereIcon;
                        marker.preserveAspect = true;
                        marker.rectTransform.At(0.5f, 0, 0, -14, 24, 24);
                        marker.raycastTarget = false;
                    }
                    else
                    {
                        var me = Kit.Label(node.transform, L.T("lobby.me"), 14, Kit.Gold, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain);
                        me.rectTransform.At(0.5f, 0, 0, -14, bw, 20);
                        me.raycastTarget = false;
                    }
                }
            }
            // 의뢰 일지 (오른쪽 기둥): 보고할 것 → 진행 중 → 받을 수 있는 것
            var divider = Ui.Box(panel.transform, "Divider", Kit.Cyan.WithAlpha(0.25f), 1);
            divider.rectTransform.TopLeft(1230, 110, 2, 540);
            divider.raycastTarget = false;
            Kit.Label(panel.transform, L.T("lobby.map.log"), 22, Kit.Gold, TextAlignmentOptions.MidlineLeft, Kit.Face.Bold).rectTransform.TopLeft(1256, 112, 260, 34);
            var rows = new List<(TownQuest q, string status, Color color)>();
            foreach (var q in TownData.Quests)
            {
                bool accepted = TownProgress.Accepted(profile, q), reported = TownProgress.Reported(profile, q);
                if (accepted && !reported && TownProgress.Cleared(profile, q)) rows.Add((q, L.T("lobby.map.log.report"), Kit.Gold));
            }
            foreach (var q in TownData.Quests)
                if (TownProgress.Accepted(profile, q) && !TownProgress.Reported(profile, q) && !TownProgress.Cleared(profile, q)) rows.Add((q, L.T("lobby.map.log.going"), Kit.Cyan));
            foreach (var npc in TownData.Npcs)
            {
                var q = TownProgress.CurrentQuest(profile, npc.Key);
                if (q != null && !TownProgress.Accepted(profile, q)) rows.Add((q, L.T("lobby.map.log.offer"), Kit.Dim));
            }
            if (rows.Count == 0)
                Kit.Label(panel.transform, L.T("lobby.map.log.none"), 17, Kit.Dim).rectTransform.TopLeft(1256, 156, 260, 30);
            float ry = 156;
            foreach (var (q, status, color) in rows.Take(8))
            {
                var npc = TownData.Npc(q.Npc);
                var row = Ui.Plate(panel.transform, "Log_" + q.Id, 0.6f, 6, Kit.Night, color.WithAlpha(0.3f));
                row.rectTransform.TopLeft(1250, ry, 262, 56);
                row.raycastTarget = false;
                var chip = Ui.Box(row.transform, "Chip", color.WithAlpha(0.18f), 4);
                chip.rectTransform.At(1, 0.5f, -8, 0, 58, 22);
                chip.raycastTarget = false;
                var chipText = Kit.Label(chip.transform, status, 13, color, TextAlignmentOptions.Center, Kit.Face.Bold, Kit.Look.Plain);
                chipText.rectTransform.Fill();
                chipText.raycastTarget = false;
                var who = Kit.Label(row.transform, (npc != null ? L.T(npc.NameKey) : q.Npc) + " · " + ShortQuestName(q.QuestId), 16, Kit.Text, TextAlignmentOptions.MidlineLeft, Kit.Face.Bold, Kit.Look.Plain);
                who.rectTransform.TopLeft(10, 6, 180, 24);
                who.raycastTarget = false;
                who.overflowMode = TextOverflowModes.Ellipsis;
                var where = Kit.Label(row.transform, npc != null ? L.T(TownData.Map(npc.Map)?.NameKey ?? "") : "", 13, Kit.Dim, TextAlignmentOptions.MidlineLeft, Kit.Face.Regular, Kit.Look.Plain);
                where.rectTransform.TopLeft(10, 30, 180, 20);
                where.raycastTarget = false;
                ry += 62;
            }
            // 모은 것: 마을 이야기(이스터에그) · 상자
            int eggsFound = TownData.Things.Count(t => t.Kind == TownThingKind.Egg && TownProgress.EggCount(profile, t) > 0), eggsAll = TownData.Things.Count(t => t.Kind == TownThingKind.Egg);
            int chestsFound = TownData.Things.Count(t => t.Kind == TownThingKind.Chest && TownProgress.ChestOpened(profile, t)), chestsAll = TownData.Things.Count(t => t.Kind == TownThingKind.Chest);
            Kit.Hairline(panel.transform, 1250, h - 84, 262, 0.4f);
            Kit.Label(panel.transform, L.F("lobby.map.eggs", eggsFound, eggsAll), 15, Kit.Dim).rectTransform.TopLeft(1256, h - 72, 260, 24);
            Kit.Label(panel.transform, L.F("lobby.map.chests", chestsFound, chestsAll), 15, Kit.Dim).rectTransform.TopLeft(1256, h - 46, 260, 24);
            StartCoroutine(Pop(panel.rectTransform));
        }

        /// <summary>의뢰 이름에서 지역 이름을 뗀다 (「시작의 대지 · 구골 정찰」 → 「구골 정찰」). 던전·레이드 이름은 그대로.</summary>
        private static string ShortQuestName(string questId)
        {
            var quest = QuestCatalog.Get(questId);
            if (quest == null) return questId;
            string name = quest.Name;
            var region = QuestCatalog.RegionOf(quest);
            if (region != null)
            {
                string prefix = L.T(region.NameKey) + " · ";
                if (name.StartsWith(prefix)) return name.Substring(prefix.Length);
            }
            return name;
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
