using FrooxEngine;

using HarmonyLib;

using ResoniteModLoader;

using System.Reflection;

using Elements.Core;

using FrooxEngine.UIX;



#if !RELEASE
using ResoniteHotReloadLib;
#endif

namespace LenowoTweeks.Core;

public class LenowoTweeks_Core : LenowoTweak
{
	private static Assembly ModAssembly => typeof(LenowoTweeks_Core).Assembly;
	internal const string VERSION_CONSTANT = "2.1.2";
	const string ModName = "Lenowo Tweeks (Core)";

	public override string ModuleName => "Core";
	public override string ModuleVersion => VERSION_CONSTANT;

	public override string Name => ModName;
	public override string Author => "Rosa";
	public override string Version => VERSION_CONSTANT;
	public override string Link => "https://github.com/bobjbo/Lenowo-Tweeks-by-Lenowo";
	public const string harmonyID = "com.Lenowo.LenowoTweeks.Core";
	static Harmony harmony = new(harmonyID);

	public static ResoniteMod? instance;

	public static ModConfigKey<bool> ensureConfigSpace = new("Ensure Config Space", "If enabled, will ensure that the 'mod config' slot exists when loading into a world", false);

	public static ModConfigKey<colorX> primaryUIColor = new("Primary UI Color", "Controls the primary color used for any custom UI in this mod", RadiantUI_Constants.Hero.YELLOW);
	public static ModConfigKey<colorX> secondaryUIColor = new("Secondary UI Color", "Controls the primary color used for any custom UI in this mod", RadiantUI_Constants.Hero.ORANGE);

	public static ModConfigKey<float> configItemSpacing = new("Config Item Spacing", "How much spacing there should be between items in the config. Requires refreshing the UI", 4);

	public static ModConfigKey<bool> combineModConfigs = new("Combine Mod Configs", "If all the configs should be combined into a single UI in ResoniteModSettings. Requires refreshing the UI", true);



	public static ModConfiguration? Config;

	public static readonly Dictionary<string, Dictionary<string, List<IModConfigItem>>> SortedConfigKeys = new()
	{
		{
			"Mod Specific", new()
			{
				{ "Base", [ ensureConfigSpace, primaryUIColor, secondaryUIColor, configItemSpacing, combineModConfigs ] }
			}
		}
	};

	public override ModConfiguration? GetConfig => instance.GetConfiguration();
	public override Dictionary<string, Dictionary<string, List<IModConfigItem>>> GetKeys => SortedConfigKeys;
	public override int ConfigOrder => -10;

	public static void GenerateUI(UIBuilder ui, string modID)
	{
		new ConfigUIBuilder(LoadedTweaks).BuildConfigUI(ui, modID);
	}
	public static void ModSettings_BuildModUi(UIBuilder ui)
	{
		GenerateUIForMod(ui, ModName);
	}

	public static void GenerateUIForMod(UIBuilder ui, string modID)
	{
		// this is stupid.
		// - The last mod in the list is likely the most recent version from HotReload. if not hotreloaded, will be the main instance.
		var mostRecentMod = ModLoader.Mods().Last(m => m.Name == ModName);
		mostRecentMod.InvokeMethod("GenerateUI", ui, modID);
	}

	public override void DefineConfiguration(ModConfigurationDefinitionBuilder builder)
	{
		builder.AutoSave(true);
		foreach (var category in SortedConfigKeys.Values)
		{
			foreach (var configKeys in category.Values)
			{
				foreach (var configKey in configKeys)
				{
					if (configKey is ModConfigKey key)
					{
						builder.Key(key.ConfigKey);
					}
				}
			}
		}
	}

	public static List<ILenowoModule> RegisteredModules = [];

	public static List<LenowoTweak> LoadedTweaks
	{
		get
		{
			var allMods = ModLoader.Mods();
			var asClass = RegisteredModules.Cast<LenowoTweak>();
			return [.. asClass.Select(t => (LenowoTweak)allMods.LastOrDefault(m => m.Name == t.Name, t))];
		}
	}

	public static void RegisterModule(ILenowoModule module)
	{
		if (RegisteredModules.Any(m => m.ModuleName == module.ModuleName))
		{
			RegisteredModules[RegisteredModules.FindIndex(m => m.ModuleName == module.ModuleName)] = module;
		}
		else RegisteredModules.Add(module);
	}
	public static void RegisterModModule(ResoniteMod module)
	{
		if (module.GetType().InheritsFrom(typeof(ILenowoModule)))
		{
			RegisterModule((ILenowoModule)module);
		}
	}


	public override void Init()
	{
#if !RELEASE
		HotReloader.RegisterForHotReload(this);
#endif

		Config = GetConfiguration();

		Config.Save(true);

		instance = this;

		harmony.PatchAll(ModAssembly);
	}

#if !RELEASE
	static void BeforeHotReload()
	{
		harmony.UnpatchAll(harmonyID);
	}

	static void OnHotReload(ResoniteMod modInstance)
	{
		instance = modInstance;
		Config = modInstance.GetConfiguration();
		LenowoTweeks_Core.RegisterModModule(modInstance);
		harmony.PatchAll(ModAssembly);
	}
#endif
}
