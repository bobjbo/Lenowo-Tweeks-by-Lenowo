using System.Reflection;
using System.Reflection.Emit;

using Elements.Core;

using FrooxEngine;
using FrooxEngine.ProtoFlux;
using FrooxEngine.Undo;

using HarmonyLib;

using LenowoTweeks.Core;

namespace LenowoTweeks.Inspectors.Patches;

[HarmonyPatchCategory("AsyncPatches")]
[HarmonyPatch]
public class MemberActionsPatches
{
	private static Type? _targetType;

	public static MethodBase? TargetMethod()
	{
		MethodInfo? method = null;

		_targetType = AccessTools.InnerTypes(typeof(InspectorMemberActions)).FirstOrDefault(t =>
		{
			method = AccessTools.GetDeclaredMethods(t).FirstOrDefault(m => m.ReturnType == typeof(Task) && m.Name.Contains("Pressed"));
			return method != null;
		});

		return method ?? null;
	}

	public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
	{
		List<CodeInstruction> codes = [.. instructions];

		int insertPoint = -1;

		for (int i = 0; i < codes.Count; i++)
		{
			if (codes[i].opcode == OpCodes.Stloc_0)
			{
				insertPoint = i;
				break;
			}
		}

		FieldInfo targetField = AccessTools.Field(_targetType, "target");
		MethodInfo patchMethod = AccessTools.Method(typeof(MemberActionsPatches), nameof(GenerateMemberActions));

		List<CodeInstruction> injected =
		[
			new(OpCodes.Ldloc_0),
			new(OpCodes.Ldarg_0),
			new(OpCodes.Ldfld, targetField),
			new(OpCodes.Call, patchMethod)
		];

		codes.InsertRange(insertPoint + 1, injected);

		return codes;
	}

	private static void GenerateMemberActions(ContextMenu menu, ISyncMember target)
	{
		if (!LenowoTweeks_Inspectors.extraMemberActions.Value) return;
		if (LenowoTweeks_Inspectors.memberActionsSeperateSubmenu.Value)
		{
			menu.AddItem("Extra Actions", (Uri?)null, RadiantUI_Constants.Hero.PURPLE).Button.LocalPressed += (_, _) =>
			{
				menu.StartTask(async () =>
				{
					var menu2 = await menu.LocalUser.OpenContextMenu(target, menu.Pointer.Target);
					GenerateActionsMenu(menu2, target);
				});
			};
		}
		else
		{	
			GenerateActionsMenu(menu, target);
		}
	}

	public static void GenerateActionsMenu(ContextMenu menu, ISyncMember target)
	{
		try
		{
			var world = menu.World;
			if (target is SyncRef<User> userField)
			{
				menu.AddItem("Local User", (Uri?)null, typeof(User).GetTypeColor()).Button.LocalPressed += (_, _) =>
				{
					userField.UndoableSet(world.LocalUser);
					menu.Close();
				};
				menu.AddItem("Host User", (Uri?)null, typeof(User).GetTypeColor()).Button.LocalPressed += (_, _) =>
				{
					userField.UndoableSet(world.HostUser);
					menu.Close();
				};
				menu.AddItem("Set User:", (Uri?)null, typeof(User).GetTypeColor()).Button.LocalPressed += (_, evData) =>
				{
					world.RootSlot.StartTask(async () =>
					{
						menu = await world.LocalUser.OpenContextMenu(userField, evData.source.Slot);
						foreach (var user in world.AllUsers)
						{
							var thisUser = user;
							var col = typeof(User).GetTypeColor();
							if (thisUser.IsLocalUser) col = col.MulSaturation(0.75f);
							menu.AddItem(thisUser.UserName, (Uri?)null, col).Button.LocalPressed += (_, _) =>
							{
								userField.UndoableSet(thisUser);
								menu.Close();
							};
						}
					});
				};
			}
			else if (target is IField<colorX> colorField)
			{
				menu.AddItem("White", (Uri?)null, colorX.White).Button.LocalPressed += (_, _) =>
				{
					colorField.UndoableSet(colorX.White);
					menu.Close();
				};
				menu.AddItem("Black", (Uri?)null, colorX.Black).Button.LocalPressed += (_, _) =>
				{
					colorField.UndoableSet(colorX.Black);
					menu.Close();
				};
				menu.AddItem("Custom Cloud Color", (Uri?)null, colorX.Cyan).Button.LocalPressed += (_, _) =>
				{
					menu.World.RootSlot.StartTask(async () =>
					{
						var color = (await menu.Cloud.Variables.Read<colorX>(menu.LocalUser.UserID, "G-Resonite.CustomUserColor")).Entity;
						colorField.UndoableSet(color);
					});
					menu.Close();
				};
			}
			if (target is IField field && field.IsDrivable)
			{
				if (field.IsDriven)
				{
					if (LenowoTweeks_Inspectors.moreMemberActions.Value)
					{
						if (target is ISyncRef fieldRef)
						{
							menu.AddItem("Convert To Multi Driver", (Uri?)null, RadiantUI_Constants.Hero.PURPLE).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeReferenceComponent)).MakeGenericMethod(fieldRef.TargetType).Invoke(null, [fieldRef, 3, true]);
								menu.Close();
							};
						}
						else
						{
							menu.AddItem("Convert To Multi Driver", (Uri?)null, RadiantUI_Constants.Hero.PURPLE).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeValueComponent)).MakeGenericMethod(field.ValueType).Invoke(null, [field, 6, true]);
								menu.Close();
							};
						}
					}
				}
				else
				{
					if (target is ISyncRef fieldRef)
					{
						if (fieldRef is IAssetRef assetRef)
						{
							menu.AddItem("Boolean Asset Driver", (Uri?)null, RadiantUI_Constants.Hero.GREEN).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeAssetComponent)).MakeGenericMethod(assetRef.TargetType.GenericTypeArguments[0]).Invoke(null, [assetRef, 0, false]);
								menu.Close();
							};
							menu.AddItem("Asset Multiplexer", (Uri?)null, RadiantUI_Constants.Hero.GREEN).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeAssetComponent)).MakeGenericMethod(assetRef.TargetType.GenericTypeArguments[0]).Invoke(null, [assetRef, 1, false]);
								menu.Close();
							};
						}
						menu.AddItem("Boolean Reference Driver", (Uri?)null, RadiantUI_Constants.Hero.GREEN).Button.LocalPressed += (_, _) =>
						{
							typeof(MemberActionsPatches).GetMethod(nameof(MakeReferenceComponent)).MakeGenericMethod(fieldRef.TargetType).Invoke(null, [fieldRef, 1, false]);
							menu.Close();
						};
						menu.AddItem("User Override", (Uri?)null, RadiantUI_Constants.Hero.GREEN).Button.LocalPressed += (_, _) =>
						{
							typeof(MemberActionsPatches).GetMethod(nameof(MakeReferenceComponent)).MakeGenericMethod(fieldRef.TargetType).Invoke(null, [fieldRef, 0, false]);
							menu.Close();
						};

						menu.AddItem("Dynamic Driver", (Uri?)null, RadiantUI_Constants.Hero.PURPLE).Button.LocalPressed += (_, _) =>
						{
							typeof(MemberActionsPatches).GetMethod(nameof(MakeReferenceComponent)).MakeGenericMethod(fieldRef.TargetType).Invoke(null, [fieldRef, 2, false]);
							menu.Close();
						};

						menu.AddItem("Multi Driver", (Uri?)null, RadiantUI_Constants.Hero.PURPLE).Button.LocalPressed += (_, _) =>
						{
							typeof(MemberActionsPatches).GetMethod(nameof(MakeReferenceComponent)).MakeGenericMethod(fieldRef.TargetType).Invoke(null, [fieldRef, 3, false]);
							menu.Close();
						};

						menu.AddItem("Multiplexer", (Uri?)null, RadiantUI_Constants.Hero.PURPLE).Button.LocalPressed += (_, _) =>
						{
							typeof(MemberActionsPatches).GetMethod(nameof(MakeReferenceComponent)).MakeGenericMethod(fieldRef.TargetType).Invoke(null, [fieldRef, 4, false]);
							menu.Close();
						};
					}
					else
					{
						var coder = Traverse.Create(typeof(Coder<>).MakeGenericType(field.ValueType));

						if (coder.Property<bool>("SupportsLerp").Value) // gradient drivers
						{
							menu.AddItem("Gradient Driver", (Uri?)null, typeof(float).GetTypeColor()).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeValueComponent)).MakeGenericMethod(field.ValueType).Invoke(null, [field, 0, false]);
								menu.Close();
							};
						}

						if (coder.Property<bool>("IsEnginePrimitive").Value)
						{
							menu.AddItem("Boolean Value Driver", (Uri?)null, typeof(bool).GetTypeColor()).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeValueComponent)).MakeGenericMethod(field.ValueType).Invoke(null, [field, 4, false]);
								menu.Close();
							};
							menu.AddItem("User Override", (Uri?)null, RadiantUI_Constants.Hero.GREEN).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeValueComponent)).MakeGenericMethod(field.ValueType).Invoke(null, [field, 1, false]);
								menu.Close();
							};
							if (LenowoTweeks_Inspectors.moreMemberActions.Value)
							{
								if (field.ValueType == typeof(bool))
								{
									menu.AddItem("Boolean Override Gather", (Uri?)null, RadiantUI_Constants.Hero.PURPLE).Button.LocalPressed += (_, _) =>
									{
										typeof(MemberActionsPatches).GetMethod(nameof(MakeValueComponent)).Invoke(null, [field, 3, false]);
										menu.Close();
									};
								}
								else if (coder.Property<bool>("SupportsAddSub").Value && coder.Property<bool>("SupportsMinMax").Value && coder.Property<bool>("SupportsDiv").Value)
								{
									menu.AddItem("Numeric Override Gather", (Uri?)null, RadiantUI_Constants.Hero.PURPLE).Button.LocalPressed += (_, _) =>
									{
										typeof(MemberActionsPatches).GetMethod(nameof(MakeValueComponent)).MakeGenericMethod(field.ValueType).Invoke(null, [field, 2, false]);
										menu.Close();
									};
								}
							}

							menu.AddItem("Dynamic Driver", (Uri?)null, RadiantUI_Constants.Hero.PURPLE).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeValueComponent)).MakeGenericMethod(field.ValueType).Invoke(null, [field, 5, false]);
								menu.Close();
							};

							menu.AddItem("Multi Driver", (Uri?)null, RadiantUI_Constants.Hero.YELLOW).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeValueComponent)).MakeGenericMethod(field.ValueType).Invoke(null, [field, 6, false]);
								menu.Close();
							};

							menu.AddItem("Multiplexer", (Uri?)null, RadiantUI_Constants.Hero.YELLOW).Button.LocalPressed += (_, _) =>
							{
								typeof(MemberActionsPatches).GetMethod(nameof(MakeValueComponent)).MakeGenericMethod(field.ValueType).Invoke(null, [field, 7, false]);
								menu.Close();
							};
						}
					}
				}
			}
		} catch (Exception e)
		{
			UniLog.Error($"LenowoTweeks // Exception in GenerateMemberActions\n{e}");
		}
	}

	public static List<string> ValueComponentUndoNames = [
		"Create Gradient Driver",
		"Create Value Override",
		"Create Numeric Override Gather",
		"Create Boolean Override Gather",
		"Create Boolean Value Driver",
		"Create Dynamic Value Driver",
		"Create Value Multi Driver",
		"Create Value Multiplexer"
	];

	public static void MakeValueComponent<T>(IField<T> field, int type, bool convert) where T : unmanaged
	{
		if (type >= ValueComponentUndoNames.Count) return;

		try
		{
			field.World.BeginUndoBatch(ValueComponentUndoNames[type]);
			var fieldSlot = field.FindNearestParent<Slot>();

			switch (type)
			{
				case 0:
					{
						var vgd = fieldSlot.AttachComponent<ValueGradientDriver<T>>();

						vgd.CreateSpawnUndoPoint();
						vgd.Points.Add().Value.Value = field.Value;
						var p2 = vgd.Points.Add();
						p2.Value.Value = field.Value;
						p2.Position.Value = 1f;
						vgd.Target.Target = field;
						break;
					}
				case 1:
					{
						var vuo = fieldSlot.AttachComponent<ValueUserOverride<T>>();

						vuo.CreateSpawnUndoPoint();
						vuo.PersistentOverrides.Value = true;
						vuo.CreateOverrideOnWrite.Value = true;
						vuo.Default.Value = field.Value;
						vuo.Target.Target = field;
						break;
					}
				case 2:
					{
						var vuo = fieldSlot.AttachComponent<NumericUserOverrideGather<T>>();

						vuo.CreateSpawnUndoPoint();
						vuo.PersistentOverrides.Value = true;
						vuo.CreateOverrideOnWrite.Value = true;
						vuo.Default.Value = field.Value;
						vuo.Target.Target = field;
						break;
					}
				case 3:
					{
						var vuo = fieldSlot.AttachComponent<BooleanUserOverrideGather>();

						vuo.CreateSpawnUndoPoint();
						vuo.PersistentOverrides.Value = true;
						vuo.CreateOverrideOnWrite.Value = true;
						vuo.Default.Value = (bool)(object)field.Value;
						vuo.Target.Target = (IField<bool>)(object)field;
						break;
					}
				case 4:
					{
						var bvd = fieldSlot.AttachComponent<BooleanValueDriver<T>>();

						bvd.CreateSpawnUndoPoint();
						bvd.FalseValue.Value = field.Value;
						bvd.TrueValue.Value = field.Value;
						bvd.TargetField.Target = field;
						break;
					}
				case 5:
					{
						var vuo = fieldSlot.AttachComponent<DynamicValueVariableDriver<T>>();

						vuo.CreateSpawnUndoPoint();
						vuo.Target.Target = field;
						break;
					}
				case 6:
					{
						var vmd = fieldSlot.AttachComponent<ValueMultiDriver<T>>();

						if (convert)
						{
							var asLink = (LinkBase<IField<T>>)field.DirectLink;
							asLink.UndoableSet(vmd.Value);
						}

						vmd.CreateSpawnUndoPoint();

						var newDrive = vmd.Drives.Add();

						newDrive.UndoableSet(field);
						break;
					}
				case 7:
					{
						var vmp = fieldSlot.AttachComponent<ValueMultiplexer<T>>();
						vmp.CreateSpawnUndoPoint();

						vmp.Values.Add().Value = field.Value;

						vmp.Target.UndoableSet(field);

						break;
					}
			}
		} catch (Exception e)
		{
			UniLog.Error($"Lenowo Tweaks / Exception in MakeValueComponent (type {type} + {convert}):\n{e}");
		} finally
		{
			field.World.EndUndoBatch();
		}
	}

	public static List<string> ReferenceComponentUndoNames = [
		"Create Reference Override",
		"Create Boolean Reference Driver",
		"Create Dynamic Reference Driver",
		"Create Reference Multi Driver",
		"Create Reference Multiplexer"
	];

	public static void MakeReferenceComponent<T>(SyncRef<T> field, int type, bool convert) where T : class, IWorldElement
	{
		if (type >= ReferenceComponentUndoNames.Count) return;
		
		try
		{
			field.World.BeginUndoBatch(ReferenceComponentUndoNames[type]);
			var fieldSlot = field.FindNearestParent<Slot>();

			switch (type)
			{
				case 0:
					{
						var vuo = fieldSlot.AttachComponent<ReferenceUserOverride<T>>();

						vuo.CreateSpawnUndoPoint();
						vuo.PersistentOverrides.Value = true;
						vuo.CreateOverrideOnWrite.Value = true;
						vuo.Default.Target = field.Target;
						vuo.Target.Target = field;
						break;
					}
				case 1:
					{
						var bvd = fieldSlot.AttachComponent<BooleanReferenceDriver<T>>();

						bvd.CreateSpawnUndoPoint();
						bvd.FalseTarget.Target = field.Target;
						bvd.TrueTarget.Target = field.Target;
						bvd.TargetReference.Target = field;
						break;
					}
				case 2:
					{
						var vuo = fieldSlot.AttachComponent<DynamicReferenceVariableDriver<T>>();

						vuo.CreateSpawnUndoPoint();
						vuo.Target.Target = field;
						break;
					}
				case 3:
					{
						var rmd = fieldSlot.AttachComponent<ReferenceMultiDriver<T>>();

						if (convert)
						{
							var asLink = (LinkBase<SyncRef<T>>)field.DirectLink;
							asLink.UndoableSet(rmd.Reference);
						}

						rmd.CreateSpawnUndoPoint();

						var newDrive = rmd.Drives.Add();

						newDrive.UndoableSet(field);
						break;
					}
				case 4:
					{
						var rmp = fieldSlot.AttachComponent<ReferenceMultiplexer<T>>();
						rmp.CreateSpawnUndoPoint();

						rmp.References.Add().Target = field.Target;

						rmp.Target.UndoableSet(field);

						break;
					}
			}
		} catch (Exception e)
		{
			UniLog.Error($"Lenowo Tweaks / Exception in MakeReferenceComponent (type {type} + {convert}):\n{e}");
		} finally
		{
			field.World.EndUndoBatch();
		}
	}

	public static List<string> AssetComponentUndoNames = [
		"Create Boolean Asset Driver",
		"Create Asset Multiplexer"
	];
	public static void MakeAssetComponent<T>(AssetRef<T> field, int type, bool convert) where T : class, IAsset
	{
		if (type >= AssetComponentUndoNames.Count) return;
		
		try
		{
			field.World.BeginUndoBatch(AssetComponentUndoNames[type]);
			var fieldSlot = field.FindNearestParent<Slot>();

			switch (type)
			{
				case 0:
					{
						var bvd = fieldSlot.AttachComponent<BooleanAssetDriver<T>>();

						bvd.CreateSpawnUndoPoint();
						bvd.FalseTarget.Target = field.Target;
						bvd.TrueTarget.Target = field.Target;
						bvd.Target.Target = field;
						break;	
					}
				case 1:
					{
						var amp = fieldSlot.AttachComponent<AssetMultiplexer<T>>();
						amp.CreateSpawnUndoPoint();

						amp.Assets.Add().Target = field.Target;

						amp.Target.UndoableSet(field);

						break;
					}
			}
		} catch (Exception e)
		{
			UniLog.Error($"Lenowo Tweaks / Exception in MakeAssetComponent (type {type} + {convert}):\n{e}");
		} finally
		{
			field.World.EndUndoBatch();
		}
	}
}
