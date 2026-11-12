using UnityEditor;
using UnityEngine;

namespace Untangle.EditorTools
{
    /// Default import settings for clips dropped into Resources/Audio, applied on first import only
    /// (anything changed afterwards in the Inspector sticks).
    /// SFX: mono, decompressed on load, ADPCM (short and played often). Music (Resources/Audio/Music): streamed Vorbis.
    public class UntangleAudioImporter : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            var path = assetPath.Replace('\\', '/');
            if (!path.Contains("Assets/Untangle/Resources/Audio/") || !assetImporter.importSettingsMissing) return;
            var ai = (AudioImporter)assetImporter;
            bool music = path.Contains("Assets/Untangle/Resources/Audio/Music/");
            var s = ai.defaultSampleSettings;
            if (music)
            {
                ai.forceToMono = false;
                ai.loadInBackground = true;
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
            }
            else
            {
                ai.forceToMono = true;
                ai.loadInBackground = false;
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            ai.defaultSampleSettings = s;
        }
    }
}
