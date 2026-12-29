using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Certainity.Construction.SiteLayout.Editor
{
    // Only these shipped GUIDs, in their unedited state, may change pipeline.
    internal sealed class PackMaterialProfiles : AssetPostprocessor, IPreprocessBuildWithReport
    {
        const string SceneProfilesGuid = "";
        const string ProfileGuid = "c6d08be48a3d58e19f6e7986244971ca";
        static bool queued;
        static bool applying;
        public int callbackOrder => -9000;

        [InitializeOnLoadMethod]
        static void Initialize()
        {
            RenderPipelineManager.activeRenderPipelineTypeChanged -= Queue;
            RenderPipelineManager.activeRenderPipelineTypeChanged += Queue;
            Queue();
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] previous, bool didDomainReload)
        {
            if (applying) return;
            var profiles = AssetDatabase.GUIDToAssetPath(ProfileGuid);
            if (string.IsNullOrEmpty(profiles)) return;
            string root = RootOf(profiles);
            if (didDomainReload || imported.Concat(moved).Any(p => p.StartsWith(root, StringComparison.Ordinal) && (p.EndsWith("Profiles.bytes", StringComparison.Ordinal) || p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))))
            {
                if (!EditorApplication.isCompiling) Apply();
                Queue();
            }
        }

        static string RootOf(string profiles)
        {
            return Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(profiles))).Replace((char)92, (char)47) + "/";
        }

        static void Queue()
        {
            if (queued) return;
            queued = true;
            EditorApplication.delayCall += ApplyWhenReady;
        }

        static void ApplyWhenReady()
        {
            queued = false;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Queue(); return; }
            Apply();
        }

        public void OnPreprocessBuild(BuildReport report) { Apply(); }

        static void Apply()
        {
            if (applying) return;
            var pipeline = GraphicsSettings.currentRenderPipeline;
            bool highDefinition = pipeline != null && pipeline.GetType().FullName == "UnityEngine.Rendering.HighDefinition.HDRenderPipelineAsset";
            bool universal = pipeline != null && pipeline.GetType().Name == "UniversalRenderPipelineAsset";
            if (pipeline != null && !highDefinition && !universal) return;
            int mode = highDefinition ? 2 : universal ? 1 : 0;
            var profiles = AssetDatabase.GUIDToAssetPath(ProfileGuid);
            if (string.IsNullOrEmpty(profiles) || !File.Exists(profiles)) return;
            string root = RootOf(profiles);
            var changed = new List<string>();
            applying = true;
            try
            {
                SelectProfiles(profiles, root, mode, changed);
                if (!string.IsNullOrEmpty(SceneProfilesGuid))
                {
                    string scenes = AssetDatabase.GUIDToAssetPath(SceneProfilesGuid);
                    if (!string.IsNullOrEmpty(scenes) && File.Exists(scenes))
                        SelectProfiles(scenes, root, mode, changed);
                }
            }
            finally
            {
                try
                {
                    if (changed.Count > 0)
                    {
                        AssetDatabase.StartAssetEditing();
                        try { foreach (var path in changed) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); }
                        finally { AssetDatabase.StopAssetEditing(); }
                    }
                }
                finally { applying = false; }
            }
        }

        static void SelectProfiles(string profiles, string root, int mode, List<string> changed)
        {
            using (var file = File.OpenRead(profiles))
            using (var compressed = new GZipStream(file, CompressionMode.Decompress))
            using (var reader = new BinaryReader(compressed))
            {
                if (reader.ReadInt32() != 3) throw new InvalidDataException(profiles);
                int count = reader.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    string guid = Encoding.ASCII.GetString(reader.ReadBytes(32));
                    byte[] standard = reader.ReadBytes(reader.ReadInt32());
                    byte[] urp = reader.ReadBytes(reader.ReadInt32());
                    byte[] hdrp = reader.ReadBytes(reader.ReadInt32());
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.StartsWith(root, StringComparison.Ordinal) || !File.Exists(path)) continue;
                    var current = File.ReadAllBytes(path);
                    var selected = mode == 0 ? standard : mode == 1 ? urp : hdrp;
                    // An edited or duplicated material belongs to the buyer.
                    if (current.SequenceEqual(selected) || !(current.SequenceEqual(standard) || current.SequenceEqual(urp) || current.SequenceEqual(hdrp))) continue;
                    string temporary = path + "." + Guid.NewGuid().ToString("N") + "~";
                    try
                    {
                        File.WriteAllBytes(temporary, selected);
                        File.Replace(temporary, path, null);
                    }
                    finally { if (File.Exists(temporary)) File.Delete(temporary); }
                    changed.Add(path);
                }
            }
        }
    }
}