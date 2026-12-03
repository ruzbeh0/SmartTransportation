using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Colossal.PSI.Environment;
using Game;
using Game.Modding;
using Game.Prefabs;
using Game.SceneFlow;
using HarmonyLib;
using SmartTransportation.Bridge;
using SmartTransportation.Systems;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Entities;

namespace SmartTransportation
{
    public class Mod : IMod
    {
        public static ILog log = LogManager.GetLogger($"{nameof(SmartTransportation)}.{nameof(Mod)}").SetShowsErrorsInUI(false);

        public static Setting m_Setting;
        public static readonly string harmonyID = "SmartTransportation";
        public static readonly string Id = harmonyID;

        // Mods Settings Folder
        public static string SettingsFolder = Path.Combine(EnvPath.kUserDataPath, "ModsSettings", nameof(SmartTransportation));
        public static string Name => Assembly.GetExecutingAssembly().GetName().Name;
        public static string modName => nameof(SmartTransportation);
        readonly public static int kComponentVersion = 1;
        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info(nameof(OnLoad));

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                log.Info($"Current mod asset at {asset.path}");

            if (!Directory.Exists(SettingsFolder))
            {
                Directory.CreateDirectory(SettingsFolder);
            }

            m_Setting = new Setting(this);
            m_Setting.RegisterInOptionsUI();
            GameManager.instance.localizationManager.AddSource("en-US", new LocaleEN(m_Setting));
            AssetDatabase.global.LoadSettings(nameof(SmartTransportation), m_Setting, new Setting(this));

            foreach (var modInfo in GameManager.instance.modManager)
            {
                if (modInfo.asset.name.Equals("TransportPolicyAdjuster"))
                {
                    Mod.log.Info($"This mod is not compatible with {modInfo.asset.name}");
                }
            }

            // Vanilla retains policy validation, park rules and city effects.
            updateSystem.UpdateAfter<SmartTransportation.Systems.ModifiedSystem,
                Game.Policies.ModifiedSystem>(SystemUpdatePhase.Modification4);
            updateSystem.UpdateAt<SmartTransitSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAt<ManageRouteSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAt<AllRoutesUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<CustomRulesUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<AddCustomRuleUISystem>(SystemUpdatePhase.UIUpdate);

            SetSystemsEnabled(true);
            World.DefaultGameObjectInjectionWorld.GetExistingSystemManaged<Systems.ModifiedSystem>()?.RequestRefresh();

            //Harmony
            var harmony = new Harmony(harmonyID);
            //Harmony.DEBUG = true;
            harmony.PatchAll(typeof(Mod).Assembly);
            var patchedMethods = harmony.GetPatchedMethods().ToArray();
            log.Info($"Plugin {harmonyID} made patches! Patched methods: " + patchedMethods);
            foreach (var patchedMethod in patchedMethods)
            {
                log.Info($"Patched method: {patchedMethod.Module.Name}:{patchedMethod.Name}");
            }

        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            SetSystemsEnabled(false);
            var world = World.DefaultGameObjectInjectionWorld;
            try
            {
                if (world != null && world.IsCreated)
                    world.GetExistingSystemManaged<Systems.ModifiedSystem>()?.RestoreVanillaModifiers();
            }
            catch (System.Exception ex)
            {
                log.Error(ex, "Unable to restore route modifiers during shutdown.");
            }
            new Harmony(harmonyID).UnpatchAll(harmonyID);
            if (m_Setting != null)
            {
                m_Setting.UnregisterInOptionsUI();
                m_Setting = null;
            }
        }

        private static void SetSystemsEnabled(bool enabled)
        {
            var world = World.DefaultGameObjectInjectionWorld;
            if (world == null || !world.IsCreated) return;
            SetSystemEnabled<Systems.ModifiedSystem>(world, enabled);
            SetSystemEnabled<SmartTransitSystem>(world, enabled);
            SetSystemEnabled<ManageRouteSystem>(world, enabled);
            SetSystemEnabled<AllRoutesUISystem>(world, enabled);
            SetSystemEnabled<CustomRulesUISystem>(world, enabled);
            SetSystemEnabled<AddCustomRuleUISystem>(world, enabled);
        }

        private static void SetSystemEnabled<T>(World world, bool enabled) where T : ComponentSystemBase
        {
            var system = world.GetExistingSystemManaged<T>();
            if (system != null) system.Enabled = enabled;
        }
    }
}
