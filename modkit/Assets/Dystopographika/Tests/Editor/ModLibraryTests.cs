using System.IO;
using System.Linq;
using NUnit.Framework;

namespace Dystopographika.Tests
{
    public class ModLibraryTests
    {
        string root, assets, mods;

        [SetUp]
        public void MakeFolders()
        {
            root = Path.Combine(Path.GetTempPath(), "dystopographika-library-" + System.Guid.NewGuid().ToString("N"));
            assets = Path.Combine(root, "Assets");
            mods = Path.Combine(root, "Mods");
            Directory.CreateDirectory(assets);
            Directory.CreateDirectory(mods);
        }

        [TearDown]
        public void DeleteFolders() => Directory.Delete(root, true);

        void MakeMod(string name, string presetFolder = "Dystopographika~", bool thumbnail = false, bool installed = false)
        {
            Directory.CreateDirectory(Path.Combine(assets, name, presetFolder));
            File.WriteAllText(Path.Combine(assets, name, presetFolder, "preset.json"), "{}");
            if (thumbnail) File.WriteAllText(Path.Combine(assets, name, "Thumbnail.png"), "");
            if (installed) Directory.CreateDirectory(Path.Combine(mods, name));
        }

        System.Collections.Generic.List<ModLibrary.Entry> List() => ModLibrary.List(assets, name => Path.Combine(mods, name));

        [Test]
        public void List_IsEveryModThisToolMade_InAlphabeticalOrder()
        {
            MakeMod("Zurich");
            MakeMod("miami");
            MakeMod("Athens");
            // Not ours: the ModKit's own content, or a mod made by hand.
            Directory.CreateDirectory(Path.Combine(assets, "BaseContent"));

            Assert.AreEqual(new[] { "Athens", "miami", "Zurich" }, List().Select(mod => mod.Name).ToArray());
        }

        [Test]
        public void List_SaysWhereTheSettingsAndTheThumbnailAre_AndWhetherTheModIsInstalled()
        {
            MakeMod("Athens", thumbnail: true, installed: true);
            MakeMod("Miami");

            var list = List();

            Assert.AreEqual(Path.Combine(assets, "Athens", "Dystopographika~", "preset.json"), list[0].PresetPath);
            Assert.AreEqual(Path.Combine(assets, "Athens", "Thumbnail.png"), list[0].ThumbnailPath);
            Assert.IsTrue(list[0].Installed);
            Assert.IsNull(list[1].ThumbnailPath, "a mod whose thumbnail is gone");
            Assert.IsFalse(list[1].Installed);
        }

        // The project was first spelt "Dystopographica", and mods made then keep their preset under that name.
        [Test]
        public void List_FindsAPresetUnderTheOldSpelling()
        {
            MakeMod("NYC", presetFolder: "Dystopographica~");

            Assert.AreEqual(Path.Combine(assets, "NYC", "Dystopographica~", "preset.json"), List().Single().PresetPath);
        }

        [Test]
        public void List_OfAFolderThatIsNotThere_IsEmpty()
        {
            Assert.IsEmpty(ModLibrary.List(Path.Combine(root, "nowhere"), name => name));
        }

        [Test]
        public void NewModName_IsTheFirstThatNoFolderHas()
        {
            Assert.AreEqual("New landscape", ModLibrary.NewModName(assets));

            Directory.CreateDirectory(Path.Combine(assets, "New landscape"));
            Assert.AreEqual("New landscape 2", ModLibrary.NewModName(assets));

            Directory.CreateDirectory(Path.Combine(assets, "New landscape 2"));
            Assert.AreEqual("New landscape 3", ModLibrary.NewModName(assets));
        }
    }
}
