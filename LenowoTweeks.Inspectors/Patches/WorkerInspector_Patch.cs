using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;

using Elements.Core;

using FrooxEngine;
using FrooxEngine.UIX;

using HarmonyLib;

using LenowoTweeks.Core;

namespace LenowoTweeks.Inspectors.Patches;

[Flags, DefaultEnum<CommentHeaderMode>(Default)]
public enum CommentHeaderMode
{
	ShowComponent = 1,
	ComponentAbove = 2,
	TextAbove = 4,
	ComponentBelow = 8,
	TextBelow = 16,


	Default = ShowComponent,
	ComponentHeader = ShowComponent | ComponentAbove | TextAbove,
	PureHeader = ComponentAbove | TextBelow,

}

[HarmonyPatch]
public class WorkerInspector_Patch
{
	// would very much rather this be a transpiler patch, as then its a little better with updates
	// this would force a lot of this to change though, to account for it.
	// not 100% sure how to go about this, so for now i will not
	[HarmonyPrefix]
	[HarmonyPatch(typeof(WorkerInspector), "BuildUIForComponent")]
	public static bool BuildUIForComponent(WorkerInspector __instance, SyncRef<Worker> ____targetWorker, Worker worker, bool allowRemove = true, bool allowDuplicate = true, bool allowContainer = false, Predicate<ISyncMember> memberFilter = null)
	{
		// only run the filtering code on host
		// also only filter if the inspector is not owned by host
		if (__instance.LocalUser.IsHost && !Helpers.ModShouldRun(__instance.Slot.Parent.GetObjectRoot())) return true;

		try
		{
			if (__instance == null || __instance.IsRemoved || __instance.Slot == null || __instance.Slot.IsRemoved || worker == null || worker.IsRemoved) return false;
			UIBuilder ui = new(__instance.Slot);
			if (ui == null) return false;
			RadiantUI_Constants.SetupEditorStyle(ui);
			ui.Style.RequireLockInToPress = true;
			Slot componentVL = ui.VerticalLayout(6f).Slot;
			var commentMode = LenowoTweeks_Inspectors.commentHeaderMode.Value;
			var isComment = worker is Comment;
			var comment = isComment ? (Comment)worker : null;

			if (LenowoTweeks_Inspectors.sortComponentsByUpdateOrder.Value)
			{
				if (worker is Component c)
				{
					componentVL.OrderOffset = c.UpdateOrder * 10;
					if (isComment && (commentMode.HasFlag(CommentHeaderMode.ComponentAbove) || commentMode.HasFlag(CommentHeaderMode.ComponentBelow)))
					{
						if (commentMode.HasFlag(CommentHeaderMode.ComponentBelow))
							componentVL.OrderOffset += 5;
						else
							componentVL.OrderOffset -= 5;
					}
				}
				else if (worker is Slot)
				{
					componentVL.OrderOffset = long.MinValue;
				}
			}
			if (isComment && (commentMode.HasFlag(CommentHeaderMode.TextAbove) | commentMode.HasFlag(CommentHeaderMode.TextBelow)))
			{
				var headerSlot = ui.VerticalLayout().Slot;
				var headerText = ui.Text(comment.Text.Value);
				ui.NestOut();
				var headerLayout = headerSlot.GetComponent<LayoutElement>();
				headerLayout.MinHeight.Value = 48;
				headerSlot.AttachComponent<ContentSizeFitter>().VerticalFit.Value = SizeFit.PreferredSize;
				headerSlot.OrderOffset = commentMode.HasFlag(CommentHeaderMode.TextBelow) ? long.MaxValue : long.MinValue;
				headerText.HorizontalAutoSize.Value = true;
				headerSlot.Name = "Header";
				comment.Text.OnValueChange += (v) =>
				{
					headerText.Content.Value = comment.Text;
				};
			}
			if (worker is not Slot && (!isComment || commentMode.HasFlag(CommentHeaderMode.ShowComponent) || worker.LocalUser.EditMode))
			{
				ui.Style.MinHeight = 32f;
				var hl = ui.HorizontalLayout(4f);
				ui.Style.MinHeight = 24f;
				ui.Style.FlexibleWidth = 1000f;
				Component? workerComp = null;
				if (worker is Component comp)
				{
					workerComp = comp;
					if (LenowoTweeks_Inspectors.componentHeaderBaseFields.Value)
					{
						// some silly shit idk
						ui.PushStyle();
						ui.Style.MinWidth = 24f;
						ui.Style.FlexibleWidth = 16f;

						var persistentField = Traverse.Create(comp).Field<Sync<bool>>("persistent").Value;

						var enabledContainer = ui.Panel();
						var enabledEditor = ui.BooleanMemberEditor(comp.EnabledField);
						ui.NestOut();
						var persistentContainer = ui.Panel();
						var persistentEditor = ui.BooleanMemberEditor(persistentField);
						ui.NestOut();

						var enabledButton = enabledContainer.Slot.Children[0].Children[0].GetComponent<Button>();
						var persistentButton = persistentContainer.Slot.Children[0].Children[0].GetComponent<Button>();
						// its not like you can drag out the value of a bool field, so may as well allow for field ref grabbing
						// this allows for sourcing, driving and referencing, so i think this makes it a lot better (no need to turn off the setting to drive it)
						// update order is a different case, but i also have no idea why you would even want to drive update order so only these 2 get it
						enabledButton.Slot.AttachComponent<ReferenceProxySource>().Reference.Target = comp.EnabledField;
						persistentButton.Slot.AttachComponent<ReferenceProxySource>().Reference.Target = persistentField;
						enabledContainer.Slot.Name = "Enabled";
						persistentContainer.Slot.Name = "Persistent";

						// fix the component destroy button not destroying the component ui
						// this is caused by the referenceproxysource, as WorkerInspector does GetComponentInChildren which will find the enabled source, not the worker itself
						hl.Slot.AttachComponent<ReferenceProxySource>().Reference.Target = worker;

						ui.PopStyle();
					}
				}
				Button button = ui.Button(GetComponentHeaderName(worker), new colorX?(RadiantUI_Constants.BUTTON_COLOR));

				if (LenowoTweeks_Inspectors.modifiedComponentHeaders.Value && LenowoTweeks_Inspectors.driveComponentHeaders.Value)
				{
					var textSlot = button.Slot.Children.First();
					var textComp = textSlot.GetComponent<Text>();
					TryMakeHeaderNameDrive(worker, textComp);
				}

				if (workerComp != null && LenowoTweeks_Inspectors.componentHeaderBaseFields.Value)
				{
					ui.PushStyle();
					ui.Style.MinWidth = 28f;
					ui.Style.FlexibleWidth = 16f;
					var updateOrderSlot = ui.Panel().Slot;
					SyncMemberEditorBuilder.BuildField(Traverse.Create(workerComp).Field<Sync<int>>("updateOrder").Value, null, updateOrderSlot, null);
					updateOrderSlot.Name = "Update Order";
					ui.NestOut();
					ui.PopStyle();
				}

				button.Label.Color.Value = RadiantUI_Constants.LABEL_COLOR;
				if (allowRemove || allowDuplicate || allowContainer)
				{
					ui.Style.FlexibleWidth = 0f;
					ui.Style.MinWidth = 40f;
					if (allowContainer && worker.FindNearestParent<Slot>() != null)
					{
						ButtonRefRelay<Worker> buttonRefRelay = ui.Button(OfficialAssets.Graphics.Icons.Inspector.RootUp, new colorX?(RadiantUI_Constants.Sub.PURPLE)).Slot.AttachComponent<ButtonRefRelay<Worker>>();
						buttonRefRelay.Argument.Target = worker;
						buttonRefRelay.ButtonPressed.Target = __instance.GetMethodDelegate<ButtonEventHandler<Worker>>("OnOpenContainerPressed");
					}
					if (!LenowoTweeks_Inspectors.nohelp.Value)
					{
						Type type = worker.GetType();
						Hyperlink.AttachForWikiPage(ui.Button(OfficialAssets.Graphics.Icons.Inspector.Help, new colorX?(RadiantUI_Constants.Sub.CYAN)).Slot, type);
					}
					if (allowDuplicate)
					{
						ButtonRefRelay<Worker> buttonRefRelay2 = ui.Button(OfficialAssets.Graphics.Icons.Inspector.Duplicate, new colorX?(RadiantUI_Constants.Sub.GREEN)).Slot.AttachComponent<ButtonRefRelay<Worker>>();
						buttonRefRelay2.Argument.Target = worker;
						buttonRefRelay2.ButtonPressed.Target = __instance.GetMethodDelegate<ButtonEventHandler<Worker>>("OnDuplicateComponentPressed");
					}
					if (allowRemove)
					{
						ButtonRefRelay<Worker> buttonRefRelay3 = ui.Button(OfficialAssets.Graphics.Icons.Inspector.Destroy, new colorX?(RadiantUI_Constants.Sub.RED)).Slot.AttachComponent<ButtonRefRelay<Worker>>();
						buttonRefRelay3.Argument.Target = worker;
						buttonRefRelay3.ButtonPressed.Target = __instance.GetMethodDelegate<ButtonEventHandler<Worker>>("OnRemoveComponentPressed");
					}
				}
				button.Slot.AttachComponent<ReferenceProxySource>().Reference.Target = worker;
				ui.NestOut();
				if (____targetWorker.Target == null && LenowoTweeks_Inspectors.collapseComponents.Value)
				{
					Slot content = ui.VerticalLayout(8f).Slot;
					content.Name = "Me when the best collapsable component system :3";
					content.GetComponent<LayoutElement>().Destroy();
					var b = button.Slot.AttachComponent<ButtonToggle>();
					b.TargetValue.Target = content.ActiveSelf_Field;
					content.ActiveSelf = false;
					content.ActiveSelf_Field.OnValueChange += (v) =>
					{
						// also need to do the same trycatch here otherwise it may also error
						try
						{
							if (__instance == null || __instance.IsRemoved || __instance.Slot == null || __instance.Slot.IsRemoved || worker == null || worker.IsRemoved) return;
							// try a bit more to prevent random crashes from other users expanding the component
							if (ui == null || content == null || content.IsRemoved) return;
							if (hl == null || hl.IsRemoved) return;

							if (content.ChildrenCount == 0 && v)
							{
								ui.NestInto(content);
								InspectorHeaderAttribute header = worker.GetType().GetCustomAttribute<InspectorHeaderAttribute>();
								if (header != null)
								{
									AddHeaderText(ui, header);
								}
								if (worker is ICustomInspector customInspector)
								{
									try
									{
										ui.Style.MinHeight = 24f;
										customInspector.BuildInspectorUI(ui);

									} catch (Exception ex)
									{
										LocaleString text = "EXCEPTION BUILDING UI. See log";
										ui.Text(in text);
										UniLog.Error(ex.ToString(), stackTrace: false);
									}
								}
								else
								{
									WorkerInspector.BuildInspectorUI(worker, ui, memberFilter);
									if (worker is Comment c && c.Text.Value.StartsWith("attr:"))
									{
										HandleCommentAttr(c, ui);
									}
								}
								if (workerComp != null && LenowoTweeks_Inspectors.componentHeaderBaseFields.Value && LenowoTweeks_Inspectors.componentHeaderBaseFieldsRemoveOriginal.Value)
								{
									// if the base fields are collapsed into the header, they should probably be removed from the top of the component
									// some components do provide a custom before/after for generation, so cant just *not* generate those, at least not without something weird
									// while not optimal, it is possible to just remove them afterwards, which is what is done here.

									int found = 0;
									List<Slot> fieldChildren = [.. ui.Root.Children];
									foreach (var slot in fieldChildren)
									{
										var field = slot.FindChild("Field");
										if (field == null) continue;
										var fieldCompSlot = field.Children.FirstOrDefault();
										if (fieldCompSlot == null) continue;
										var boolEditor = fieldCompSlot.GetComponent<BooleanMemberEditor>();
										var pme = fieldCompSlot.GetComponent<PrimitiveMemberEditor>();
										// stupid and dumb but works
										if (boolEditor != null)
										{
											var targetField = Traverse.Create(boolEditor).Field<RelayRef<IField>>("_target").Value.Target;
											if (targetField.Name == "Enabled" || targetField.Name == "persistent")
											{
												found++;
												slot.Destroy();
											}
										}
										else if (pme != null)
										{
											var targetField = Traverse.Create(pme).Field<RelayRef<IField>>("_target").Value.Target;
											if (targetField.Name == "UpdateOrder")
											{
												found++;
												slot.Destroy();
											}
										}

										if (found == 3) break;
									}
								}
								ui.Style.MinHeight = 8f;
								ui.Panel();
								ui.NestOut();
							}

							Helpers.SetConfigVariable(__instance.LocalUser, "CollapsedColor", LenowoTweeks_Inspectors.collapsedComponentColor.Value);
							Helpers.SetConfigVariable(__instance.LocalUser, "ExpandedColor", LenowoTweeks_Inspectors.expandedComponentColor.Value);
						} catch (Exception e)
						{
							UniLog.Error($"LenowoTweeks // You broke it - Failed on ExpandComponent:\n{e}");
						}
					};
					if (__instance.TargetWorker is Slot container)
					{
						if (container.ComponentCount < LenowoTweeks_Inspectors.collapseMinComponents.Value && (workerComp != null ? workerComp.SyncMemberCount - 3 : worker.SyncMemberCount) < LenowoTweeks_Inspectors.collapseMinFields.Value)
						{
							content.ActiveSelf_Field.Value = true;
						}
					}
					if (worker is User)
					{
						content.ActiveSelf_Field.Value = true;
					}
					if (LenowoTweeks_Inspectors.copyComponentsToButtons.Value)
					{
						Slot componentHeaderRef = Helpers.GetConfigReference<Slot>(__instance.LocalUser, "UIComponents.Component");
						if (componentHeaderRef != null)
						{
							b.Slot.CopyComponents(componentHeaderRef);
						}
					}
					ui.NestOut();
					Helpers.SetConfigVariable(__instance.LocalUser, "CollapsedColor", LenowoTweeks_Inspectors.collapsedComponentColor.Value);
					Helpers.SetConfigVariable(__instance.LocalUser, "ExpandedColor", LenowoTweeks_Inspectors.expandedComponentColor.Value);
					var bvd = button.Slot.AttachComponent<BooleanValueDriver<colorX>>();
					button.ColorDrivers.RemoveAt(1);
					bvd.TargetField.Target = button.Label.Color;
					bvd.TrueValue.Value = RadiantUI_Constants.LABEL_COLOR;
					Helpers.DriveFromVariable(__instance.LocalUser, "ExpandedColor", bvd.TrueValue);
					Helpers.DriveFromVariable(__instance.LocalUser, "CollapsedColor", bvd.FalseValue);
					bvd.State.DriveFrom(content.ActiveSelf_Field);
				}

			}

			if (worker is ICustomInspector customInspector)
			{
				try
				{
					if (worker is Slot || ____targetWorker.Target != null || !LenowoTweeks_Inspectors.collapseComponents.Value)
					{
						ui.Style.MinHeight = 24f;
						customInspector.BuildInspectorUI(ui);
					}

				} catch (Exception ex)
				{
					ui.Text((LocaleString)"EXCEPTION BUILDING UI. See log");
					UniLog.Error(ex.ToString(), stackTrace: false);
				}
			}
			else
			{
				if (worker is Slot || ____targetWorker.Target != null || !LenowoTweeks_Inspectors.collapseComponents.Value)
				{
					WorkerInspector.BuildInspectorUI(worker, ui, memberFilter);
					if (worker is Comment c && c.Text.Value.StartsWith("attr:"))
					{
						HandleCommentAttr(c, ui);
					}
				}
			}

			if (worker is Slot || !LenowoTweeks_Inspectors.collapseComponents.Value)
			{
				ui.Style.MinHeight = 8f;
				ui.Panel();
			}

			ui.NestOut();
		} catch (Exception e)
		{
			UniLog.Error($"LenowoTweeks // You broke it - Failed on BuildUIForComponent:\n{e}");
		}

		return false;
	}

	public static void HandleCommentAttr(Comment comment, UIBuilder ui)
	{
		var slot = comment.Slot;
		var content = comment.Text.Value[5..];
		if (content.StartsWith("multilist="))
		{
			try
			{

				var mlArgs = content[10..].Split("/").Select<string, List<string>>(l => {
					var split = l.Split("-");
					var a = split[0];
					var b = string.Join("-", split[1..]);
					return [a, b];
				}).ToList();
				if (!int.TryParse(mlArgs[0][0], out var ooA)) return;
				if (!int.TryParse(mlArgs[1][0], out var ooB)) return;
				var tA = slot.World.Types.ParseNiceType(mlArgs[0][1], true);
				if (tA == null) return;
				var tB = slot.World.Types.ParseNiceType(mlArgs[1][1], true);
				if (tB == null) return;

				Component cA = null;
				Component cB = null;

				foreach (var c in slot.Components)
				{
					if (c.UpdateOrder != ooA && c.UpdateOrder != ooB) continue;
					var t = c.GetType();
					if (!t.IsGenericType) continue;
					var gt = t.GetGenericTypeDefinition();
					if (gt != typeof(ValueList<>) && gt != typeof(ReferenceList<>)) continue;
					var it = t.GenericTypeArguments[0];

					if (it == tA && c.UpdateOrder == ooA) cA = c;
					else if (it == tB && c.UpdateOrder == ooB) cB = c;
					
					if (cA != null && cB != null) break;
				}

				if (cA == null || cB == null) return;
				ui.PushStyle();
				ui.Style.MinHeight = -1;
				var hor = ui.HorizontalLayout(8f, 4f);
				hor.VerticalAlign.Value = LayoutVerticalAlignment.Top;
				hor.ForceExpandWidth.Value = false;
				hor.ForceExpandHeight.Value = false;

				ui.PushStyle();

				ui.Style.FlexibleWidth = 0.5f;

				var fieldInfoA = cA.GetSyncMemberFieldInfo(3);
				ISyncMember listA;
				dynamic dcA = cA;
				if (cA.GetType().GetGenericTypeDefinition() == typeof(ValueList<>))
				{
					listA = dcA.Values;
				}
				else
				{
					listA = dcA.References;
				}
				SyncMemberEditorBuilder.Build(listA, "A", fieldInfoA, ui);

				var fieldInfoB = cB.GetSyncMemberFieldInfo(3);
				ISyncMember listB;
				dynamic dcB = cB;
				if (cB.GetType().GetGenericTypeDefinition() == typeof(ValueList<>))
				{
					listB = dcB.Values;
				}
				else
				{
					listB = dcB.References;
				}
				SyncMemberEditorBuilder.Build(listB, "B", fieldInfoB, ui);
				
				ui.PopStyle();
				ui.PopStyle();
				
				ui.NestOut();
			}
			finally
			{
				
			}
		}
	}

	[HarmonyPostfix]
	[HarmonyPatch(typeof(WorkerInspector), nameof(WorkerInspector.Setup))]
	public static void WorkerInspectorFinder(WorkerInspector __instance)
	{
		if (!LenowoTweeks_Inspectors.variableSpaceForWorkers.Value) return;
		__instance.Slot.AttachComponent<DynamicVariableSpace>();
		DynamicVariableHelper.CreateVariable<bool>(__instance.Slot.GetObjectRoot(), "IsWorkerInspector", true, false);
	}

	public static void AddHeaderText(UIBuilder ui, InspectorHeaderAttribute header)
	{
		ui.PushStyle();
		ui.Style.MinHeight = header.MinHeight;
		ui.Text(in header.LocaleKey, bestFit: true, Alignment.TopLeft);
		ui.PopStyle();
	}

	private static string GetComponentHeaderName(Worker worker)
	{
		Type workerType = worker.GetType();
		string headerName = workerType.GetNiceName();
		if (!LenowoTweeks_Inspectors.modifiedComponentHeaders.Value) return $"<b>{headerName}</b>";

		// just in case (so it doesnt break all of component generation)
		try
		{
			// not even 100% sure why but it works so
			Type baseType = workerType.BaseType;
			Type baseParentType = baseType.IsGenericType ? baseType.GetGenericTypeDefinition() : baseType;

			var categoryAttribute = workerType.GetCustomAttribute<CategoryAttribute>();
			string workerCategory = categoryAttribute?.Paths.FirstOrDefault();

			if (worker is IDynamicVariable dynVar)
			{
				string dynvarCustomHeader = LenowoTweeks_Inspectors.dynvarComponentHeaderName.Value ?? "";
				string[] split = dynvarCustomHeader.Split(';');
				string varHeader = split.Length >= 1 ? split[0] : "";
				if (string.IsNullOrEmpty(varHeader)) varHeader = "Variable";
				string fieldHeader = split.Length >= 2 ? split[1] : "";
				if (string.IsNullOrEmpty(fieldHeader)) fieldHeader = "Field";
				string referenceHeader = split.Length >= 3 ? split[2] : "";
				if (string.IsNullOrEmpty(referenceHeader)) referenceHeader = "Reference";

				string varTypeName = (workerType == typeof(DynamicTypeVariable) || workerType == typeof(DynamicTypeField)) ? "Type" : workerType.GenericTypeArguments.First().GetNiceName();
				string varName = string.IsNullOrWhiteSpace(dynVar.VariableName) ? "<i>unset</i>" : dynVar.VariableName;

				var genericType = workerType.IsGenericType ? workerType.GetGenericTypeDefinition() : workerType;
				string variableType = varHeader;

				if (workerType == typeof(DynamicTypeField))
				{
					variableType = fieldHeader;
				}
				else if (genericType == typeof(DynamicField<>))
				{
					variableType = fieldHeader;
				}
				else if (genericType == typeof(DynamicReference<>))
				{
					variableType = referenceHeader;
				}

				string niceName = genericType.GetNiceName();

				// find DynamicVariableDrivers and show the rest of the type name
				if (genericType != workerType && niceName.Contains("Variable"))
				{
					int nameStart = niceName.IndexOf("Variable") + 8;
					int nameEnd = niceName.IndexOf("<");
					if (nameStart < nameEnd)
					{
						string variableComponentName = niceName[nameStart..nameEnd];
						var splitName = SplitByUppercase(variableComponentName);
						variableType += " " + string.Join(" ", splitName);
					}
				}

				headerName = $"{varTypeName} {variableType}: {varName}";
			}
			else if (worker is DynamicVariableSpace space)
			{
				headerName = $"{space.GetType().GetNiceName()}: {(string.IsNullOrWhiteSpace(space.SpaceName) ? "<i>unset</i>" : space.SpaceName)}";
			}
			else if (baseParentType == typeof(DynamicVariableResetBase<>))
			{
				dynamic dynReset = worker;
				string varName = dynReset.VariableName.Value;
				if (string.IsNullOrWhiteSpace(varName)) varName = "<i>unset</i>";
				Type dataType = workerType.GenericTypeArguments[0];
				headerName = $"{dataType.GetNiceName()} Variable Reset: {varName}";
			}

			else if (baseParentType == typeof(ParentData<>))
			{
				dynamic parentData = worker;
				string tag = parentData.Tag.Value;
				if (string.IsNullOrWhiteSpace(tag)) tag = "<i>unset</i>";
				Type dataType = workerType.GenericTypeArguments[0];
				string typeType = typeof(IWorldElement).IsAssignableFrom(dataType) ? "Reference" : "Value";
				// parent value/reference
				headerName = $"{dataType.GetNiceName()} Parent {typeType}: {tag}";
			}
			else if (baseParentType == typeof(ParentDataLink<>))
			{
				// parent value link/reference link
				dynamic parentData = worker;
				string tag = parentData.MatchTag.Value;
				if (string.IsNullOrWhiteSpace(tag)) tag = "<i>unset</i>";
				Type dataType = workerType.GenericTypeArguments[0];
				string typeType = typeof(IWorldElement).IsAssignableFrom(dataType) ? "Reference" : "Value";
				// parent value/reference
				headerName = $"{dataType.GetNiceName()} Parent {typeType} Link: {tag}";
			}

			else if (worker is ISpatialVariable spatialVar)
			{
				Type spatialType = workerType.GenericTypeArguments[0];
				string typeName = workerType.GetNiceName();
				int endOfStart = typeName.IndexOf("Value");
				if (endOfStart == -1) endOfStart = typeName.IndexOf("Reference");
				var split = SplitByUppercase(typeName[..endOfStart]);
				string ShapeType = split[0];
				string ValueType = string.Join(" ", split[1..]);
				string varName = spatialVar.VariableName;
				if (string.IsNullOrWhiteSpace(varName)) varName = "<i>unset</i>";

				headerName = $"{spatialType.GetNiceName()} {ShapeType} {ValueType} Variable: {varName}";
			}
			// this is possibly the worst way to do this (but it works!)
			else if (workerCategory == "Data/Spatial/Samplers" && workerType != typeof(SpatialVariableBlendDriver))
			{
				// this is also just stupid in general
				dynamic spatial2 = worker;
				string varName = spatial2.VariableName.Value;
				if (string.IsNullOrWhiteSpace(varName)) varName = "<i>unset</i>";
				// variable type
				Type? varType = workerType.IsGenericType ? workerType.GenericTypeArguments[0] : null;
				if (varType == null && workerType == typeof(TypeSpatialVariableDriver)) varType = typeof(Type);
				// BooleanSpatialVariableDriver has no generics and as such i must read it a stupid way
				if (varType == null && spatial2.DefaultValue != null) varType = spatial2.DefaultValue.Value.GetType();
				// extract its end type (driver, collector, partial derivative driver)
				string typeName = workerType.GetNiceName();
				int nameEnd = typeName.IndexOf("<");
				int nameStart = typeName.IndexOf("SpatialVariable") + 15;
				var split = SplitByUppercase(nameEnd < 0 ? typeName[nameStart..] : typeName[nameStart..nameEnd]);
				string compType = string.Join(" ", split);
				// extract its start type (numeric, minmax, cloning)
				var split2 = SplitByUppercase(typeName[..(nameStart - 15)]);
				string specialType = string.Join(" ", split2[..(split2.Count() - 1)]);
				if (specialType != "") specialType += " ";
				headerName = $"{varType.GetNiceName()} {specialType}Spatial {compType}: {varName}";
			}

			else if (worker is CloudVariableBase cloudVar)
			{
				// :(
				string typeName = workerType.GetNiceName();
				var split = SplitByUppercase(typeName[..typeName.IndexOf("<")]);
				string varType = split.Last();
				string activeName = split[0] == "Active" ? "Active " : "";
				string varName = cloudVar.Path.Value;
				if (string.IsNullOrWhiteSpace(varName)) varName = "<i>unset</i>";
				headerName = $"{workerType.GenericTypeArguments[0].GetNiceName()} {activeName}Cloud {varType}: {varName}";
			}
		} catch (Exception e)
		{
			UniLog.Error($"LenowoTweeks // Exception in GetComponentHeaderName. Resetting to default.\n{e}");
			// maybe add a way to know if something failed?
			headerName = $" {workerType.GetNiceName()}";
		}

		return $"<b>{headerName}</b>";
	}

	private static void TryMakeHeaderNameDrive(Worker worker, Text text)
	{
		try
		{
			Type workerType = worker.GetType();
			Type baseType = workerType.BaseType;
			Type baseParentType = baseType.IsGenericType ? baseType.GetGenericTypeDefinition() : baseType;
			Type workerGenericArg = workerType.IsGenericType ? workerType.GenericTypeArguments.First() : null;

			var categoryAttribute = workerType.GetCustomAttribute<CategoryAttribute>();
			string workerCategory = categoryAttribute?.Paths.FirstOrDefault();

			var textSlot = text.Slot;

			string baseFormat = null;
			IField<string> source = null;

			if (worker is IDynamicVariable dynVar)
			{
				string dynvarCustomHeader = LenowoTweeks_Inspectors.dynvarComponentHeaderName.Value ?? "";
				string[] split = dynvarCustomHeader.Split(';');
				string varHeader = split.Length >= 1 ? split[0] : "";
				if (string.IsNullOrEmpty(varHeader)) varHeader = "Variable";
				string fieldHeader = split.Length >= 2 ? split[1] : "";
				if (string.IsNullOrEmpty(fieldHeader)) fieldHeader = "Field";
				string referenceHeader = split.Length >= 3 ? split[2] : "";
				if (string.IsNullOrEmpty(referenceHeader)) referenceHeader = "Reference";

				string varTypeName = (workerType == typeof(DynamicTypeVariable) || workerType == typeof(DynamicTypeField)) ? "Type" : workerType.GenericTypeArguments.First().GetNiceName();
				string varName = string.IsNullOrWhiteSpace(dynVar.VariableName) ? "<i>unset</i>" : dynVar.VariableName;

				var genericType = workerType.IsGenericType ? workerType.GetGenericTypeDefinition() : workerType;
				string variableType = varHeader;

				if (workerType == typeof(DynamicTypeField))
				{
					variableType = fieldHeader;
				}
				else if (genericType == typeof(DynamicField<>))
				{
					variableType = fieldHeader;
				}
				else if (genericType == typeof(DynamicReference<>))
				{
					variableType = referenceHeader;
				}

				string niceName = genericType.GetNiceName();

				// find DynamicVariableDrivers and show the rest of the type name
				if (genericType != workerType && niceName.Contains("Variable"))
				{
					int nameStart = niceName.IndexOf("Variable") + 8;
					int nameEnd = niceName.IndexOf("<");
					if (nameStart < nameEnd)
					{
						string variableComponentName = niceName[nameStart..nameEnd];
						var splitName = SplitByUppercase(variableComponentName);
						variableType += " " + string.Join(" ", splitName);
					}
				}

				Sync<string> varNameField = Traverse.Create(worker).Field<Sync<string>>("VariableName").Value;

				source = varNameField;
				baseFormat = $"{varTypeName} {variableType}: {{0}}";
			}
			else if (worker is DynamicVariableSpace space)
			{
				source = space.SpaceName;
				baseFormat = $"{workerType.GetNiceName()}: {{0}}";
			}
			else if (baseParentType == typeof(DynamicVariableResetBase<>))
			{
				Type dataType = workerType.GenericTypeArguments[0];

				Sync<string> varNameField = Traverse.Create(worker).Field<Sync<string>>("VariableName").Value;

				source = varNameField;
				baseFormat = $"{dataType.GetNiceName()} Variable Reset: {{0}}";
			}

			else if (baseParentType == typeof(ParentData<>))
			{
				dynamic parentData = worker;
				Sync<string> tagField = parentData.Tag;

				Type dataType = workerType.GenericTypeArguments[0];
				string typeType = typeof(IWorldElement).IsAssignableFrom(dataType) ? "Reference" : "Value";

				source = tagField;
				baseFormat = $"{dataType.GetNiceName()} Parent {typeType}: {{0}}";
			}
			else if (baseParentType == typeof(ParentDataLink<>))
			{
				dynamic parentData = worker;

				Sync<string> tagField = parentData.MatchTag;

				Type dataType = workerType.GenericTypeArguments[0];
				string typeType = typeof(IWorldElement).IsAssignableFrom(dataType) ? "Reference" : "Value";

				source = tagField;
				baseFormat = $"{dataType.GetNiceName()} Parent {typeType} Link: {{0}}";
			}

			else if (worker is ISpatialVariable spatialVar)
			{
				Type spatialType = workerType.GenericTypeArguments[0];
				string typeName = workerType.GetNiceName();
				int endOfStart = typeName.IndexOf("Value");
				if (endOfStart == -1) endOfStart = typeName.IndexOf("Reference");
				var split = SplitByUppercase(typeName[..endOfStart]);
				string ShapeType = split[0];
				string ValueType = string.Join(" ", split[1..]);

				source = Traverse.Create(worker).Field<Sync<string>>("VariableName").Value;
				baseFormat = $"{spatialType.GetNiceName()} {ShapeType} {ValueType} Variable: {{0}}";
			}
			else if (workerCategory == "Data/Spatial/Samplers" && workerType != typeof(SpatialVariableBlendDriver))
			{
				// this is also just stupid in general
				dynamic spatial2 = worker;
				// variable type
				Type? varType = workerType.IsGenericType ? workerType.GenericTypeArguments[0] : null;
				if (varType == null && workerType == typeof(TypeSpatialVariableDriver)) varType = typeof(Type);
				// BooleanSpatialVariableDriver has no generics and as such i must read it a stupid way
				if (varType == null && spatial2.DefaultValue != null) varType = spatial2.DefaultValue.Value.GetType();
				// extract its end type (driver, collector, partial derivative driver)
				string typeName = workerType.GetNiceName();
				int nameEnd = typeName.IndexOf("<");
				int nameStart = typeName.IndexOf("SpatialVariable") + 15;
				var split = SplitByUppercase(nameEnd < 0 ? typeName[nameStart..] : typeName[nameStart..nameEnd]);
				string compType = string.Join(" ", split);
				// extract its start type (numeric, minmax, cloning)
				var split2 = SplitByUppercase(typeName[..(nameStart - 15)]);
				string specialType = string.Join(" ", split2[..(split2.Count() - 1)]);
				if (specialType != "") specialType += " ";

				source = Traverse.Create(worker).Field<Sync<string>>("VariableName").Value;
				baseFormat = $"{varType.GetNiceName()} {specialType}Spatial {compType}: {{0}}";
			}

			else if (worker is CloudVariableBase cloudVar)
			{
				string typeName = workerType.GetNiceName();
				var split = SplitByUppercase(typeName[..typeName.IndexOf("<")]);
				string varType = split.Last();
				string activeName = split[0] == "Active" ? "Active " : "";

				source = cloudVar.Path;
				baseFormat = $"{workerType.GenericTypeArguments[0].GetNiceName()} {activeName}Cloud {varType}: {{0}}";
			}

			if (source != null && baseFormat != null)
			{
				var formatDriver = textSlot.AttachComponent<ValueTextFormatDriver<string>>();
				formatDriver.Source.Target = source;
				formatDriver.Text.Target = text.Content;

				var formatSwitcher = textSlot.AttachComponent<BooleanValueDriver<string>>();
				var fmt = $"<b>{baseFormat}</b>";
				formatSwitcher.TrueValue.Value = fmt;
				formatSwitcher.FalseValue.Value = string.Format(fmt, "<i>unset</i>");
				formatSwitcher.TargetField.Target = formatDriver.Format;

				var eqDriver = textSlot.AttachComponent<ValueEqualityDriver<string>>();
				eqDriver.TargetValue.Target = source;
				eqDriver.Invert.Value = true;
				eqDriver.Target.Target = formatSwitcher.State;
			}
		} catch (Exception e)
		{
			UniLog.Error($"LenowoTweeks // Exception in TryMakeHeaderNameDrive:\n{e}");
		}
	}

	static string[] SplitByUppercase(string input)
	{
		return Regex.Replace(input, "((?<=[a-z])[A-Z]|[A-Z](?=[a-z]))", " $1").Trim().Split(" ");
	}


	[HarmonyTranspiler]
	[HarmonyPatch(typeof(Slot), "BuildInspectorUI")]
	public static IEnumerable<CodeInstruction> SlotUITranspiler(IEnumerable<CodeInstruction> instructions)
	{
		MethodInfo searchFunc = AccessTools.Method(typeof(UIBuilder), nameof(UIBuilder.NestOut));
		var codes = new List<CodeInstruction>(instructions);
		bool found1 = false;
		bool found2 = false;
		for (int i = 0; i < codes.Count; i++)
		{
			var code = codes[i];
			if (!found1 && code.OperandIs("Inspector.Slot.Reset.Scale")) found1 = true;
			if (found1 && !found2 && code.Calls(searchFunc))
			{
				codes[i] = new(OpCodes.Ldarg_0);
				codes.Insert(i + 1, new(OpCodes.Call, ((Delegate)ResetAllMethod).Method));
				found2 = true;
			}
		}
		return codes.AsEnumerable();
	}

	public static void ResetAllMethod(UIBuilder ui, Slot instance)
	{
		if (LenowoTweeks_Inspectors.slotInspectorResetAll.Value)
		{
			Button allButton = ui.Button("All".AsLocaleKey());

			allButton.Slot.AttachComponent<ButtonRelay>().ButtonPressed.Target = instance.GetMethodDelegate<ButtonEventHandler>("ResetPosition");
			allButton.Slot.AttachComponent<ButtonRelay>().ButtonPressed.Target = instance.GetMethodDelegate<ButtonEventHandler>("ResetRotation");
			allButton.Slot.AttachComponent<ButtonRelay>().ButtonPressed.Target = instance.GetMethodDelegate<ButtonEventHandler>("ResetScale");
		}
		ui.NestOut();
	}
}
