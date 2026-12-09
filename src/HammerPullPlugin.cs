using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace HammerPull
{
    [BepInPlugin(ModGuid, ModName, ModVersion)]
    [BepInDependency("Azumatt.AzuCraftyBoxes", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("com.maxsch.valheim.MultiUserChest", BepInDependency.DependencyFlags.SoftDependency)]
    public class HammerPullPlugin : BaseUnityPlugin
    {
        public const string ModGuid = "HammerPull";
        public const string ModName = "HammerPull";
        public const string ModVersion = "1.0.0";

        internal static HammerPullPlugin Instance;
        internal static ConfigEntry<KeyboardShortcut> PullKey;
        internal static ConfigEntry<float> Range;
        internal static ConfigEntry<bool> ShowKeyHint;

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            PullKey = Config.Bind("General", "Pull Key", new KeyboardShortcut(KeyCode.G),
                "While the hammer menu is open, pull materials for the hovered (or selected) piece from nearby containers.");
            Range = Config.Bind("General", "Container Range", 30f,
                "Maximum distance (meters) of containers to pull materials from.");
            ShowKeyHint = Config.Bind("General", "Show Key Hint", true,
                "Show the pull key next to the hammer menu's own key hints (Add Favorite, Search, Close Menu).");

            _harmony = new Harmony(ModGuid);
            // Patch each class separately so one failing patch doesn't disable the rest.
            foreach (System.Type type in AccessTools.GetTypesFromAssembly(typeof(HammerPullPlugin).Assembly))
            {
                try { _harmony.CreateClassProcessor(type).Patch(); }
                catch (System.Exception e) { Logger.LogError($"Failed to apply patches in {type.Name}: {e}"); }
            }
            Logger.LogInfo($"{ModName} {ModVersion} loaded");
        }

        private void OnDestroy() => _harmony?.UnpatchSelf();

        internal static void Log(string msg) => Instance?.Logger.LogInfo(msg);
        internal static void LogWarn(string msg) => Instance?.Logger.LogWarning(msg);
    }
}
