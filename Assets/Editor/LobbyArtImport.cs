using UnityEditor;
using UnityEngine;

/// <summary>
/// 광장 도트 시트(Art/Lobby/lobby_sprite_*)는 픽셀이 또렷해야 한다: Point 필터, 압축 없음, 밉맵 없음.
/// 마을 도트(Art/Town/*, Tools/ArtPipeline/pixelize_town.py가 내보낸 것)도 같다. 바닥 타일은 이어 깔 수 있게 Repeat.
/// 파일을 같은 이름으로 덮어써도 이 설정이 유지된다.
/// </summary>
public sealed class LobbyArtImport : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        string path = assetPath.Replace('\\', '/');
        bool town = path.Contains("/Art/Town/");
        if (!path.Contains("/Art/Lobby/lobby_sprite_") && !town)
            return;
        var importer = (TextureImporter)assetImporter;
        if (town)
        {
            string file = System.IO.Path.GetFileName(path);
            importer.wrapMode = file.StartsWith("ground_") || file.StartsWith("in_floor_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        }
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.isReadable = false;
    }
}
