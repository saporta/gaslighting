using UnityEditor;
using UnityEngine;

namespace Gaslighting.EditorTools
{
    /// <summary>
    /// Import settings for the game's sounds in Assets/Gaslighting/Audio:
    ///  Amb_*  long ambiences: streamed from disk (the courtyard recording is long), Vorbis.
    ///  Sfx_LightBuzz: looping hum, compressed in memory, mono.
    ///  other Sfx_*: short one-shots, decompressed on load for instant playback, mono.
    /// </summary>
    class GaslightingAudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Gaslighting/Audio/")) return;
            var imp = (AudioImporter)assetImporter;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);

            var s = imp.defaultSampleSettings;
            if (file.StartsWith("Amb_") || file.StartsWith("Mus_"))
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                imp.forceToMono = false;
                imp.loadInBackground = true;
            }
            else if (file == "Sfx_LightBuzz")
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.5f;
                imp.forceToMono = true;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
                imp.forceToMono = true;
            }
            imp.defaultSampleSettings = s;
        }
    }
}
