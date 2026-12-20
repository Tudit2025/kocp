using UnityEditor;
using UnityEngine;

namespace Kocp.Weapons.Editor
{
    public sealed class Slot23AudioImporter:AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if(!assetPath.StartsWith("Assets/Audio/Weapons/Slot23/",System.StringComparison.Ordinal))return;
            var importer=(AudioImporter)assetImporter;importer.forceToMono=true;importer.loadInBackground=false;
            var settings=importer.defaultSampleSettings;settings.compressionFormat=AudioCompressionFormat.PCM;settings.loadType=AudioClipLoadType.DecompressOnLoad;
            settings.sampleRateSetting=AudioSampleRateSetting.OverrideSampleRate;settings.sampleRateOverride=48000;settings.preloadAudioData=true;importer.defaultSampleSettings=settings;
            var serialized=new SerializedObject(importer);var normalize=serialized.FindProperty("m_Normalize");if(normalize!=null){normalize.boolValue=false;serialized.ApplyModifiedPropertiesWithoutUndo();}
        }
    }
}
