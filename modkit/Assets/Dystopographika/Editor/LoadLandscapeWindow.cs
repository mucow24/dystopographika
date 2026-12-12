using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dystopographika
{
    /// <summary>
    /// The list of landscape mods to open in the editor: every mod this tool has made
    /// in the project, with its thumbnail. ModLibrary finds them, and is where the
    /// tests are.
    /// </summary>
    public class LoadLandscapeWindow : EditorWindow
    {
        const float ThumbnailWidth = 128f, ThumbnailHeight = 64f, Margin = 6f;

        [SerializeField] Vector2 scroll;

        // Read again whenever the window is opened, and after Unity reloads its scripts.
        [NonSerialized] List<ModLibrary.Entry> mods;
        [NonSerialized] List<Texture2D> thumbnails;
        [NonSerialized] string error = "";

        [MenuItem("Dystopographika/Load existing landscape mod", priority = 1)]
        public static void Open()
        {
            var window = GetWindow<LoadLandscapeWindow>(true, "Load existing landscape mod");
            window.minSize = new Vector2(380f, 240f);
            window.Refresh();
        }

        void OnDisable() => DestroyThumbnails();

        void Refresh()
        {
            DestroyThumbnails();
            error = "";
            mods = ModLibrary.List("Assets", ModKitBridge.InstallFolder);
            thumbnails = new List<Texture2D>();
            foreach (ModLibrary.Entry mod in mods)
            {
                Texture2D picture = null;
                if (mod.ThumbnailPath != null)
                {
                    picture = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                    if (!picture.LoadImage(File.ReadAllBytes(mod.ThumbnailPath)))
                    {
                        DestroyImmediate(picture);
                        picture = null;
                    }
                }
                thumbnails.Add(picture);
            }
        }

        void DestroyThumbnails()
        {
            if (thumbnails == null) return;
            foreach (Texture2D picture in thumbnails) DestroyImmediate(picture);
            thumbnails = null;
        }

        void OnGUI()
        {
            if (mods == null) Refresh();
            if (mods.Count == 0)
            {
                EditorGUILayout.HelpBox("This project has no landscape mods yet. Make one with Dystopographika > New landscape.", MessageType.Info);
                return;
            }
            if (error != "") EditorGUILayout.HelpBox(error, MessageType.Error);

            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < mods.Count; i++)
            {
                Rect row = GUILayoutUtility.GetRect(0f, ThumbnailHeight + 2 * Margin, GUILayout.ExpandWidth(true));
                bool clicked = GUI.Button(row, GUIContent.none);

                var picture = new Rect(row.x + Margin, row.y + Margin, ThumbnailWidth, ThumbnailHeight);
                if (thumbnails[i] != null) GUI.DrawTexture(picture, thumbnails[i], ScaleMode.ScaleAndCrop);
                else EditorGUI.DrawRect(picture, new Color(0f, 0f, 0f, 0.3f));

                float left = picture.xMax + 2 * Margin, width = row.xMax - left - Margin;
                GUI.Label(new Rect(left, row.center.y - 17f, width, 18f), mods[i].Name, EditorStyles.boldLabel);
                GUI.Label(new Rect(left, row.center.y + 1f, width, 16f), mods[i].Installed ? "Installed in the game" : "Not installed", EditorStyles.miniLabel);

                if (clicked)
                {
                    Load(mods[i]);
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.EndScrollView();
        }

        void Load(ModLibrary.Entry mod)
        {
            LandscapeSettings saved = LandscapeSettings.Read(mod.PresetPath);
            if (saved == null)
            {
                error = $"{mod.PresetPath} cannot be read.";
                return;
            }
            // The folder is the mod, whatever name the preset was saved under.
            saved.modName = mod.Name;
            MakeLandscapeWindow.Show(saved);
            Close();
        }
    }
}
