using UnityEditor;
using UnityEngine;

/// <summary>
/// 소리 폴더에 처음 넣은 파일의 가져오기 설정을 모바일에 맞춘다. 이미 가져온 파일의 설정(인스펙터에서 고친 것)은 건드리지 않는다.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>배경음(<see cref="SoundLibrarySetup.MusicFolders"/>): 길고 하나씩만 흐르므로 메모리에 다 풀지 않고 읽으며 튼다(Streaming, Vorbis).</item>
/// <item>효과음(<see cref="SoundLibrarySetup.EffectsFolders"/>): 짧고 자주 겹쳐 나므로 미리 풀어 바로 낸다(Decompress On Load, ADPCM, 모노).</item>
/// <item>폴더는 둘씩이다: 직접 만든 소리(Jamkkaebi/Audio)와 비공개 submodule의 라이선스 소리(_Licensed/Audio). 아래 폴더도 같다.</item>
/// </list>
/// </remarks>
public sealed class SoundImportRules : AssetPostprocessor
{
    private void OnPreprocessAudio()
    {
        var importer = (AudioImporter)assetImporter;
        if (!importer.importSettingsMissing) return;   // 처음 가져올 때만

        bool music = SoundLibrarySetup.IsUnder(assetPath, SoundLibrarySetup.MusicFolders);
        bool effect = SoundLibrarySetup.IsUnder(assetPath, SoundLibrarySetup.EffectsFolders);
        if (!music && !effect) return;

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        if (music)
        {
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = .7f;
            importer.loadInBackground = true;
        }
        else
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.ADPCM;
            importer.forceToMono = true;
        }
        importer.defaultSampleSettings = settings;
    }
}
