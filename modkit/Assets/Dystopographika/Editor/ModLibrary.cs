using System;
using System.Collections.Generic;
using System.IO;

namespace Dystopographika
{
    /// <summary>
    /// The landscape mods this tool has made in the project: every folder under Assets
    /// that holds a preset. Those are the mods the editor can open again.
    /// </summary>
    public static class ModLibrary
    {
        // The second is how the project was first spelt. See LandscapeSettings.PresetFolder.
        static readonly string[] PresetFolders = { "Dystopographika~", "Dystopographica~" };

        public sealed class Entry
        {
            public string Name;

            /// <summary>The settings the mod was last made with.</summary>
            public string PresetPath;

            /// <summary>The mod's thumbnail, or null when it has none.</summary>
            public string ThumbnailPath;

            /// <summary>Whether the mod is in the game's Mods folder.</summary>
            public bool Installed;
        }

        /// <summary>
        /// The mods under `assetsFolder`, in alphabetical order. `installFolderOf` gives
        /// the folder a mod of a given name is installed in.
        /// </summary>
        public static List<Entry> List(string assetsFolder, Func<string, string> installFolderOf)
        {
            var mods = new List<Entry>();
            if (!Directory.Exists(assetsFolder)) return mods;

            foreach (string folder in Directory.GetDirectories(assetsFolder))
            {
                foreach (string presetFolder in PresetFolders)
                {
                    string preset = Path.Combine(folder, presetFolder, "preset.json");
                    if (!File.Exists(preset)) continue;

                    string name = Path.GetFileName(folder), thumbnail = Path.Combine(folder, "Thumbnail.png");
                    mods.Add(new Entry
                    {
                        Name = name,
                        PresetPath = preset,
                        ThumbnailPath = File.Exists(thumbnail) ? thumbnail : null,
                        Installed = Directory.Exists(installFolderOf(name)),
                    });
                    break;
                }
            }
            mods.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return mods;
        }

        /// <summary>A name for a new mod that no folder under `assetsFolder` has yet: "New landscape", "New landscape 2".</summary>
        public static string NewModName(string assetsFolder)
        {
            const string name = "New landscape";
            if (!Directory.Exists(Path.Combine(assetsFolder, name))) return name;
            for (int i = 2; ; i++)
                if (!Directory.Exists(Path.Combine(assetsFolder, name + " " + i))) return name + " " + i;
        }
    }
}
