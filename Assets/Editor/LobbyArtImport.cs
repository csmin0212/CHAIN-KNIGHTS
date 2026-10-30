using UnityEditor;
using UnityEngine;

/// <summary>
/// 광장 도트 시트(Art/Lobby/lobby_sprite_*)는 픽셀이 또렷해야 한다: Point 필터, 압축 없음, 밉맵 없음.
/// 파일을 같은 이름으로 덮어써도 이 설정이 유지된다.
/// </summary>
public sealed class LobbyArtImport : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Art/Lobby/lobby_sprite_"))
            return;
        var importer = (TextureImporter)assetImporter;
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
