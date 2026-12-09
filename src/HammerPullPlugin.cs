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
        internal static ConfigEntry<bool> ShowButton;

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            PullKey = Config.Bind("General", "Pull Key", new KeyboardShortcut(KeyCode.G),
                "While the hammer menu is open, pull materials for the hovered (or selected) piece from nearby containers.");
            Range = Config.Bind("General", "Container Range", 30f,
                "Maximum distance (meters) of containers to pull materials from.");
            ShowButton = Config.Bind("General", "Show Pull Button", true,
                "Show a 'Pull' button next to the build requirements in the hammer menu.");

            _harmony = new Harmony(ModGuid);
            _harmony.PatchAll(typeof(HammerPullPlugin).Assembly);
            Logger.LogInfo($"{ModName} {ModVersion} loaded");
        }

        private void OnDestroy() => _harmony?.UnpatchSelf();

        internal static void Log(string msg) => Instance?.Logger.LogInfo(msg);
        internal static void LogWarn(string msg) => Instance?.Logger.LogWarning(msg);
    }
}
