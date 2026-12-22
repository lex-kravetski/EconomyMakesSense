using System.IO;
using System.Reflection;
using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Colossal.UI;
using Game;
using Game.Modding;
using Game.SceneFlow;

namespace EconomyMakesSense
{
    public sealed class Mod : IMod
    {
        public static ILog Log { get; } = LogManager.GetLogger("EconomyMakesSense").SetShowsErrorsInUI(false);
        public static EconomyMakesSenseSettings Settings { get; private set; }

        public void OnLoad(UpdateSystem updateSystem)
        {
            Log.Info("Mod loading.");
            Settings = new EconomyMakesSenseSettings(this);
            Settings.RegisterInOptionsUI();
            GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(Settings));
            AssetDatabase.global.LoadSettings(
                "EconomyMakesSense",
                Settings,
                new EconomyMakesSenseSettings(this));

            string modPath = GetAssemblyDirectory();
            if (modPath != null)
                UIManager.defaultUISystem.AddHostLocation("economymakessense", modPath);

            updateSystem.UpdateAt<EconomyMakesSenseUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<EconomyMonthlyCollectorSystem>(SystemUpdatePhase.GameSimulation);
            Log.Info("UI system registered.");
        }

        public void OnDispose()
        {
            if (Settings == null)
                return;

            Settings.ApplyAndSave();
            Settings.UnregisterInOptionsUI();
            Log.Info("Mod disposed.");
            Settings = null;
        }

        private static string GetAssemblyDirectory()
        {
            string assemblyName = Assembly.GetExecutingAssembly().FullName;
            ExecutableAsset modAsset = AssetDatabase.global.GetAsset(
                SearchFilter<ExecutableAsset>.ByCondition(x => x.definition?.FullName == assemblyName));
            return modAsset == null ? null : Path.GetDirectoryName(modAsset.GetMeta().path);
        }
    }
}
