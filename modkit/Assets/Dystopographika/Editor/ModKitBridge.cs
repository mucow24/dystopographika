using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Neo3.ModKit;
using Neo3.ModKit.Public;
using Neo3.ModKit.Public.Collections;
using Neo3.ModKit.Public.Components;
using Neo3.ModKit.Public.Editor;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;

namespace Dystopographika
{
    /// <summary>
    /// The only part of the tool that talks to the Dystopika ModKit. A ModKit update
    /// that changes its public API stops this file compiling. One that renames a
    /// private field does not: those are set by name, the way the Inspector sets
    /// them, and Field says which name is gone.
    /// </summary>
    public static class ModKitBridge
    {
        const string ManifestFile = "/Manifest.asset";
        const string CustomWaterSuffix = "-custom-water";

        // Unity unloads assets that only a local variable refers to, and the Addressables
        // build triggers that. Without this the ModKit finds the manifest's landscape
        // collection gone when it writes manifest.json, and lists no landscapes.
        static ModContentManifest keptLoaded;

        /// <summary>The folder Dystopika loads locally installed mods from.</summary>
        public static string ModsFolder => ModKitPathHelper.GetLocalInstallationPath();

        public static string InstallFolder(string modName) => ModKitPathHelper.GetModInstallLocation(modName);

        public static void OpenModsFolder() => ModKitEditorHelper.ShowLocalModInstallLocation();

        /// <summary>
        /// Creates or updates the ModKit assets that describe the mod: its manifest, its
        /// landscape collection, and a landscape definition for each kind of water that
        /// has a prefab. The game lists them in the collection's order: ours first.
        /// </summary>
        public static void WriteMod(LandscapeSettings settings, IReadOnlyDictionary<WaterKind, GameObject> prefabs, Texture2D thumbnail)
        {
            string manifestPath = settings.Folder + ManifestFile, collectionPath = settings.Folder + "/Landscape Collection.asset";
            ModContentManifest manifest = LoadOrNew<ModContentManifest>(manifestPath);
            // Ids are made once and never change, because saved cities refer to them.
            if (string.IsNullOrEmpty(manifest.Id)) manifest.Id = Guid.NewGuid().ToString();
            string id = LandscapeId(settings, manifest);

            var definitions = new List<ModLandscapeDefinition>();
            foreach (WaterKind kind in LandscapeSettings.WaterKinds)
            {
                string path = settings.DefinitionPath(kind);
                if (!prefabs.TryGetValue(kind, out GameObject prefab))
                {
                    AssetFiles.Delete(path);
                    continue;
                }

                ModLandscapeDefinition landscape = LoadOrNew<ModLandscapeDefinition>(path);
                // These are private fields, so they are set the way the Inspector sets them.
                var fields = new SerializedObject(landscape);
                // A new definition starts with the ModKit's placeholder id, the same in every mod.
                if (!AssetDatabase.Contains(landscape))
                    Field(fields, "id").stringValue = kind == WaterKind.Custom ? id + CustomWaterSuffix : id;
                Field(fields, "name").stringValue = settings.DisplayNameFor(kind);
                Field(fields, "thumbnail").objectReferenceValue = thumbnail;
                Field(fields, "landscapeResource.m_AssetGUID").stringValue = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab));
                // The landscape takes the place of the game's own grid and mountains.
                Field(fields, "disableDefaultGridMesh").boolValue = true;
                Field(fields, "disableDefaultLandscape").boolValue = true;
                Field(fields, "allowLargerMapSizes").boolValue = settings.AllowsLargerMapSizes;
                fields.ApplyModifiedPropertiesWithoutUndo();
                AssetFiles.Store(landscape, path);
                definitions.Add(landscape);
            }

            ModLandscapeCollection collection = LoadOrNew<ModLandscapeCollection>(collectionPath);
            var collectionFields = new SerializedObject(collection);
            SerializedProperty landscapes = Field(collectionFields, "landscapes");
            landscapes.arraySize = definitions.Count;
            for (int i = 0; i < definitions.Count; i++) landscapes.GetArrayElementAtIndex(i).objectReferenceValue = definitions[i];
            collectionFields.ApplyModifiedPropertiesWithoutUndo();
            AssetFiles.Store(collection, collectionPath);

            manifest.ModKitVersion = ModKitVersion.Version;
            manifest.Name = settings.modName;
            manifest.Author = settings.author;
            manifest.Version = settings.version;
            manifest.MinorVersion = settings.minorVersion;
            manifest.PreviewImage = thumbnail;
            manifest.LandscapeCollection = collection;
            var manifestFields = new SerializedObject(manifest);
            SerializedProperty includes = Field(manifestFields, "includes");
            includes.arraySize = 1;
            includes.GetArrayElementAtIndex(0).objectReferenceValue = AuthorConfig().baseContentInclude;
            manifestFields.ApplyModifiedPropertiesWithoutUndo();
            AssetFiles.Store(manifest, manifestPath);
        }

        /// <summary>
        /// The id of the mod's landscape. The version with our own water carries it with
        /// a suffix. It is made once, from the name the landscape has at the time, and
        /// from then on read back from whichever definition the mod still holds: a
        /// landscape that goes and comes back must get its old id, whatever the map is
        /// called by then.
        /// </summary>
        static string LandscapeId(LandscapeSettings settings, ModContentManifest manifest)
        {
            var normal = AssetDatabase.LoadAssetAtPath<ModLandscapeDefinition>(settings.DefinitionPath(WaterKind.Normal));
            if (normal != null) return normal.Id;

            var custom = AssetDatabase.LoadAssetAtPath<ModLandscapeDefinition>(settings.DefinitionPath(WaterKind.Custom));
            if (custom != null && custom.Id.EndsWith(CustomWaterSuffix))
                return custom.Id.Substring(0, custom.Id.Length - CustomWaterSuffix.Length);

            return Slug(settings.DisplayName) + "-" + manifest.Id.Substring(0, 8);
        }

        /// <summary>Lower-case letters, digits and single dashes: safe as a landscape id and as a file name.</summary>
        public static string Slug(string name)
        {
            var slug = new StringBuilder();
            foreach (char c in name.ToLowerInvariant())
            {
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) slug.Append(c);
                else if (slug.Length > 0 && slug[slug.Length - 1] != '-') slug.Append('-');
            }
            string result = slug.ToString().TrimEnd('-');
            return result.Length > 0 ? result : "landscape";
        }

        /// <summary>
        /// Compiles the mod in `folder` the way the ModKit's own wizard does, and returns
        /// the folder the compiled mod was written to.
        /// </summary>
        public static string Compile(string folder)
        {
            var manifest = AssetDatabase.LoadAssetAtPath<ModContentManifest>(folder + ManifestFile);
            if (manifest == null) throw new InvalidOperationException($"There is no mod in {folder}. Make the landscape first.");
            if (string.IsNullOrWhiteSpace(manifest.Name)) throw new InvalidOperationException($"The mod in {folder} has no name.");

            ConfigureAddressables(manifest);
            AssetDatabase.SaveAssets();

            // Checked here first so the ModKit's own "compile anyway?" dialog never opens.
            if (manifest.PreCompileValidate(manifest) == PreCompileResults.Error)
                throw new InvalidOperationException("The ModKit found errors in the mod. They are listed in the Console.");

            // What an earlier compile left goes first. The ModKit asks before it overwrites
            // that, unless its author config says not to, and a compile that stopped there
            // would leave the old mod looking like this one's result.
            string compiled = ModKitPathHelper.GetModCompileLocation(manifest.Name);
            if (Directory.Exists(compiled)) Directory.Delete(compiled, true);

            keptLoaded = manifest;
            try
            {
                ModKitCompiler.Compile(AuthorConfig(), manifest);
            }
            finally
            {
                keptLoaded = null;
            }

            bool hasManifest = File.Exists(Path.Combine(compiled, ModKitConsts.ModManifestFileName));
            if (!hasManifest || Directory.GetFiles(compiled, "*.bundle", SearchOption.AllDirectories).Length == 0)
                throw new InvalidOperationException("The ModKit did not produce a compiled mod. The Console says why.");
            return compiled;
        }

        /// <summary>Replaces installFolder with a copy of the compiled mod.</summary>
        public static void Install(string compiledFolder, string installFolder)
        {
            if (!Directory.Exists(compiledFolder)) throw new DirectoryNotFoundException($"There is no compiled mod at {compiledFolder}.");

            if (Directory.Exists(installFolder)) Directory.Delete(installFolder, true);
            foreach (string file in Directory.GetFiles(compiledFolder, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(installFolder, file.Substring(compiledFolder.Length).TrimStart('\\', '/'));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(file, target);
            }
        }

        /// <summary>
        /// What the ModKit wizard does before every compile: the mod's folder and the
        /// folders of its includes become the only Addressables content, labelled as mod
        /// content, and the shader bundle is named after the mod.
        /// </summary>
        static void ConfigureAddressables(ModContentManifest manifest)
        {
            AddressableAssetSettings addressables = AddressableAssetSettingsDefaultObject.Settings;
            addressables.ShaderBundleNaming = ShaderBundleNaming.Custom;
            addressables.ShaderBundleCustomNaming = "shaders_" + manifest.Id;

            foreach (AddressableAssetGroup group in addressables.groups)
                foreach (AddressableAssetEntry entry in group.entries.ToList())
                    group.RemoveAssetEntry(entry);

            foreach (UnityEngine.Object asset in new UnityEngine.Object[] { manifest }.Concat(manifest.Includes))
            {
                string assetFolder = Path.GetDirectoryName(AssetDatabase.GetAssetPath(asset)).Replace('\\', '/');
                AddressableAssetEntry entry = addressables.CreateOrMoveEntry(AssetDatabase.AssetPathToGUID(assetFolder), addressables.DefaultGroup);
                entry.SetLabel(ModKitConsts.ModContentLabel, true);
            }
        }

        static ModKitAuthorConfig AuthorConfig()
        {
            string guid = AssetDatabase.FindAssets("t:" + nameof(ModKitAuthorConfig)).FirstOrDefault();
            var config = guid == null ? null : AssetDatabase.LoadAssetAtPath<ModKitAuthorConfig>(AssetDatabase.GUIDToAssetPath(guid));
            if (config == null) throw new InvalidOperationException("This project has no ModKit Author Config asset. Is it a Dystopika ModKit project?");
            return config;
        }

        /// <summary>The asset at a path, or a new object that is not a file yet.</summary>
        static T LoadOrNew<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : ScriptableObject.CreateInstance<T>();
        }

        /// <summary>One of a ModKit object's private fields, by the name it has in the asset file.</summary>
        static SerializedProperty Field(SerializedObject fields, string name) =>
            fields.FindProperty(name) ?? throw new InvalidOperationException(
                $"The ModKit's {fields.targetObject.GetType().Name} has no field named \"{name}\". This tool was written for ModKit 1.2.2; a newer one may have renamed it.");
    }
}
