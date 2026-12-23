using FrooxEngine;

using HarmonyLib;

using ResoniteModLoader;

using System.Reflection;

using Elements.Core;

using FrooxEngine.UIX;

using LenowoTweeks.Core;
using LenowoTweeks.Inspectors.Patches;




#if !RELEASE
using ResoniteHotReloadLib;
#endif

namespace LenowoTweeks.Inspectors;

public class LenowoTweeks_Inspectors : LenowoTweak
{
	private static Assembly ModAssembly => typeof(LenowoTweeks_Inspectors).Assembly;
	internal const string VERSION_CONSTANT = "2.1.2";
	const string ModName = "Lenowo Tweeks (Inspectors)";

	public override string ModuleName => "Inspectors";
	public override string ModuleVersion => VERSION_CONSTANT;

	public override string Name => ModName;
	public override string Author => "Rosa";
	public override string Version => VERSION_CONSTANT;
	public override string Link => "https://github.com/bobjbo/Lenowo-Tweeks-by-Lenowo";
	public const string harmonyID = "com.Lenowo.LenowoTweeks.Inspectors";
	static Harmony harmony = new(harmonyID);

	public static ResoniteMod? instance;


	public static ModConfigKey<bool> nohelp = new("Disable Help Buttons", "disables the help buttons in the inspctor and context menu", false, "No Help");

	public static ModConfigKey<bool> expandedStringInputs = new("Expanded String Inputs", "This toggles if string fields on inspectors should get bigger based on the text in them.", false);
	public static ModConfigKey<bool> dontExpandStringsInLists = new("Dont Expand String Inputs In Lists", "If the string input is in a ListEditor, do not expand it.", false);


	public static ModConfigKey<bool> modifiedInspectorUIX = new("Modified Inspector UIX", "This toggles if the inspector UIX Fields should load in the custom way.", false);
	public static ModConfigKey<FieldNameMode> fieldNameMode = new("Field Name Mode", "This controls how the fields are named in the inspector.", FieldNameMode.Normal);
	public static ModConfigKey<bool> slotInspectorResetAll = new("Slot Inspector Reset All", "This toggles if a 'Reset All' button is created on inspectors", false);

	public static ModConfigKey<bool> extraMemberActions = new("Extra Member Actions", "If clicking on the left bit of fields has more actions", false);
	public static ModConfigKey<bool> moreMemberActions = new("Extra Member Actions: More Types", "If extra types like NumericUserOverrideGather<T> and BooleanUserOverrideGather can appear in member actions.", false);
	public static ModConfigKey<bool> memberActionsSeperateSubmenu = new("Extra Member Actions: Seperate SubMenu", "If generating Extra Member Actions, put all the additional actions into a submenu rather than into root.", false);



	public static ModConfigKey<bool> copyComponentsToButtons = new("Copy Components To Buttons", "If enabled, try and find the slot at 'Config/UIComponents.[Type]', and copies the components to the buttons with the same type.\nThe types can be Component, Field, and MemberAction", false);

	public static ModConfigKey<bool> collapseComponents = new("Collapse Components", "This toggles if the components in the inspector should load collapsed.", false);
	public static ModConfigKey<colorX> collapsedComponentColor = new("Collapsed Component Color", "This text color of a collapsed component.", RadiantUI_Constants.MidLight.YELLOW);
	public static ModConfigKey<colorX> expandedComponentColor = new("Expanded Component Color", "This text color of a expanded component.", RadiantUI_Constants.LABEL_COLOR);

	public static ModConfigKey<int> collapseMinComponents = new("Auto Collapse: Minimum Components", "How many components are required to be on a slot before it collapses by default. 0 or less will always collapse components.", 0);
	public static ModConfigKey<int> collapseMinFields = new("Auto Collapse: Minimum Fields", "How many fields on the component (excluding enabled, persistent and update order) before it collapses by default, useful if you want to only show smaller components. 0 or less will always collapse components.", 6);

	public static ModConfigKey<bool> componentHeaderBaseFields = new("Component Header Base Fields", "If the base fields on components (enabled, persistent, update order) should be in the component header.", false);
	public static ModConfigKey<bool> componentHeaderBaseFieldsRemoveOriginal = new("Component Header Base Fields: Remove Normal Fields", "If enabled/persistent/update order should be removed from the component content.", true);

	public static ModConfigKey<bool> modifiedComponentHeaders = new("Modified Component Headers", "This toggles if the component headers can be modified on certain types", true);
	public static ModConfigKey<bool> driveComponentHeaders = new("Drive Component Headers", "If using modified component headers, this controls if the name is driven. This is useful for Dynamic Variables to see the actual variable name without refreshing the inspector.", true);

	public static ModConfigKey<string> dynvarComponentHeaderName = new("Dynvar Component Header Name", "Replaces ['Variable','Field','Reference'] with the provided text on dynamic variables in the component header (Formatted as 'Variable;Field;Reference')", "");

	public static ModConfigKey<bool> sortComponentsByUpdateOrder = new("Sort Components By Update Order", "If components should be sorted by their update order first, rather than by refid", false);
	public static ModConfigFlags<CommentHeaderMode> commentHeaderMode = new("Comment Header Mode", "How comments should appear in inspectors", CommentHeaderMode.Default);

	public static ModConfigKey<bool> listCollapsing = new("List Collapsing", "If lists should be able to collapse", true);
	public static ModConfigKey<bool> bagCollapsing = new("Bag Collapsing", "If bags should be able to collapse", true);

	public static ModConfigKey<int> maxListElementsForAutoCollapse = new("Max List Elements For Auto Collapse", "The maximum amount of list elements before it collapses by default. -1 to never collapse, -2 to always collapse.", 25);
	public static ModConfigKey<int> maxBagElementsForAutoCollapse = new("Max Bag Elements For Auto Collapse", "The maximum amount of bag elements before it collapses by default. -1 to never collapse, -2 to always collapse.", 25);

	public static ModConfigKey<bool> displayIndexWithBlendshape = new("Display Index With Blendshape", "If the index should be displayed with the blendshape name.", false);
	public static ModConfigKey<bool> allowSearchingBlendshapes = new("Allow Seaching For Blendshapes", "Add a search bar in the BlendShapeWeights list UIX", false);

	public static ModConfigKey<bool> enableAddChildrenBuilder = new("Enable Add Children Builder", "Enables a custom UIX panel for quickly creating UIX and Context Menu's", false);
	public static ModConfigKey<bool> childrenBuilderOnlyUIX = new("Add Children Builder - Only UIX", "Allows the Add Children Builder to be active, but only if the slot is under a canvas. requires Add Children Buidler to be enabled.", false);
	public static ModConfigKey<float> buttonMinHeightDefault = new("Button Min Height Default", "The default value for the min height property on the UIX Builder", 0f);

	public static ModConfigKey<bool> variableSpaceForWorkers = new("Variable Space For WorkerInspectors", "If enabled, the variable 'IsWorkerInspector' will be created and set to true for standalone WorkerInspectors", false);


	public static ModConfigKey<colorX> defaultUIXPanelColor = new("Default UIX Panel Color", "This controls the color that is used when creating a blank UIX panel", colorX.DarkGray);

	public static ModConfigHeader componentCollapseHeader = new("Collapsing:");
	public static ModConfigHeader componentHeaderHeader = new("Headers:");
	public static ModConfigHeader componentPropertiesHeader = new("Properties:");

	public static ModConfiguration? Config;

	public static readonly Dictionary<string, Dictionary<string, List<IModConfigItem>>> SortedConfigKeys = new()
	{
		{
			"Inspectors", new()
			{
				{ "Base", [
					modifiedInspectorUIX, fieldNameMode, /*copyComponentsToButtons,*/
					nohelp, expandedStringInputs, dontExpandStringsInLists,
					slotInspectorResetAll, extraMemberActions, moreMemberActions, memberActionsSeperateSubmenu,
					defaultUIXPanelColor, variableSpaceForWorkers ] },
				{ "Components", [
					componentCollapseHeader, collapseComponents, collapsedComponentColor, expandedComponentColor, collapseMinComponents, collapseMinFields,
					componentHeaderHeader, componentHeaderBaseFields, componentHeaderBaseFieldsRemoveOriginal, modifiedComponentHeaders, driveComponentHeaders, dynvarComponentHeaderName,
					componentPropertiesHeader, sortComponentsByUpdateOrder, commentHeaderMode
				]},
				{ "Lists", [ listCollapsing, maxListElementsForAutoCollapse, bagCollapsing, maxBagElementsForAutoCollapse ]},
				{ "Blendshapes", [ displayIndexWithBlendshape, allowSearchingBlendshapes ] },
				{ "Actions", [ enableAddChildrenBuilder, childrenBuilderOnlyUIX ] }
			}
		}
	};

	public override ModConfiguration? GetConfig => instance.GetConfiguration();
	public override Dictionary<string, Dictionary<string, List<IModConfigItem>>> GetKeys => SortedConfigKeys;
	public override int ConfigOrder => -8;

	public static void ModSettings_BuildModUi(UIBuilder ui)
	{
		LenowoTweeks_Core.GenerateUIForMod(ui, ModName);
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

	public override void Init()
	{

#if !RELEASE
		HotReloader.RegisterForHotReload(this);
#endif

		Config = GetConfiguration();

		Config.Save(true);

		instance = this;

		harmony.PatchAllUncategorized(ModAssembly);

		try
		{
			harmony.PatchCategory("AsyncPatches");
		} catch { }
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
