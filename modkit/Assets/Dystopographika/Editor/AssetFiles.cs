using System.IO;
using UnityEditor;

namespace Dystopographika
{
    /// <summary>Writes a mod's objects to their asset files, and removes the files a mod no longer needs.</summary>
    static class AssetFiles
    {
        /// <summary>
        /// Writes an object to its file at once: a new file for a new object, its own
        /// file for one that was loaded. A change that waits in memory can be lost if
        /// Unity reloads the file first. Fill a new object in completely before storing
        /// it, for the same reason: its file must never hold default values.
        /// </summary>
        public static void Store(UnityEngine.Object asset, string path)
        {
            if (AssetDatabase.Contains(asset))
            {
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
            }
            else
            {
                AssetDatabase.CreateAsset(asset, path);
            }
        }

        /// <summary>
        /// Deletes a file left by a run that asked for it. Everything in a mod's folder
        /// is bundled into the mod, so nothing may linger there.
        /// </summary>
        public static void Delete(string path)
        {
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        }
    }
}
