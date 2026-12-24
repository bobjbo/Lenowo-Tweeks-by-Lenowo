using System.Reflection;
using System.Reflection.Emit;

using Elements.Core;

using FrooxEngine;
using FrooxEngine.UIX;

using HarmonyLib;

using LenowoTweeks.Core;

namespace LenowoTweeks.General.Patches;

[HarmonyPatch]
public class NodeBrowserPatches
{
	const string CouldBeAPartyString = "ThisCouldBeAParty\0";
	const string IsAPartyString = "ThisIsAParty\0";

	public static bool ShouldBeAParty(IWorldElement instance)
	{
		Slot s = instance.FindNearestParent<Slot>();
		if (IsAlreadyAParty(s)) return true;
		if (instance.GetAllocatingUser()?.IsLocalUser ?? false)
		{
			if (LenowoTweeks_General.partyMode.Value) return true;
			return false;
		}
		if (LenowoTweeks_General.partyMode.Value && LenowoTweeks_General.shareTheParty.Value && CanBeAParty(s)) return true;
		return false;
	}

	// todo: possibly find a way to have these tags stored internally in the component rather than as a comment on the slot?
	// if the comment is injected, it wouldnt be great. has to be synced though, thats the problem
	public static bool CanBeAParty(Slot slot) =>
		slot.GetObjectRoot().GetComponent<Comment>(c => c.Text.Value == CouldBeAPartyString) != null;

	public static bool IsAlreadyAParty(Slot slot) =>
		slot.GetObjectRoot().GetComponent<Comment>(c => c.Text.Value == IsAPartyString) != null;

	[HarmonyTranspiler]
	[HarmonyPatch(typeof(ComponentSelector), "BuildUI")]
	public static IEnumerable<CodeInstruction> BeforeBuildGenericTypes(IEnumerable<CodeInstruction> instructions)
	{
		bool inject1 = false;
		bool inject2 = false;
		bool inject3 = false;
		bool found1 = false;
		bool found2 = false;
		var codes = new List<CodeInstruction>(instructions);

		var getLabelMethod = typeof(Button).GetMethod("get_Label");
		object find1 = null;

		for (int i = 0; i < codes.Count; i++)
		{
			if (codes[i].opcode == OpCodes.Ldfld && codes[i - 1].opcode == OpCodes.Ldloc_0)
			{
				find1 = codes[i].operand;
			}
			if (codes[i].opcode == OpCodes.Stloc_S && codes[i].operand.ToString().Contains("(12)") && !inject1)
			{
				codes.Insert(i + 1, new(OpCodes.Call, ((Delegate)AddDefaults).Method));
				codes.Insert(i + 1, new(OpCodes.Ldloc_2));
				codes.Insert(i + 1, new(OpCodes.Ldfld, find1));
				codes.Insert(i + 1, new(OpCodes.Ldloc_0));
				codes.Insert(i + 1, new(OpCodes.Ldarg_0));
				inject1 = true;
			}
			else if (codes[i].opcode == OpCodes.Ldstr && codes[i].operand.ToString().Contains(" >") && inject1 && !found1)
			{
				found1 = true;
			}
			else if (codes[i].opcode == OpCodes.Ldstr && codes[i].operand.ToString().Contains("/") && inject1 && found1)
			{
				found2 = true;
			}
			else if (!inject2 && codes[i].Calls(getLabelMethod) && inject1 && found1 && found2)
			{
				codes[i] = new(OpCodes.Ldarg_0);
				codes[i + 1] = new(OpCodes.Ldloc_0);
				codes[i + 2] = new(OpCodes.Ldfld, find1);
				codes[i + 3] = new(OpCodes.Ldloc, 20);
				codes.Insert(i + 4, new(OpCodes.Call, ((Delegate)Catagory).Method));
				inject2 = true;
			}
			else if (!inject3 && inject1 && inject2 && found1 && found2 && codes[i - 1].opcode == OpCodes.Ldloc_S && codes[i - 1].operand.ToString().Contains("(25)") && codes[i].Calls(getLabelMethod))
			{
				codes.Insert(i + 4, new(OpCodes.Call, ((Delegate)Otherbutton).Method));
				codes.Insert(i + 4, new(OpCodes.Ldarg_3)); //group
				codes.Insert(i + 4, new(OpCodes.Ldfld, find1)); //ui pt1
				codes.Insert(i + 4, new(OpCodes.Ldloc_0)); //ui pt2
				codes.Insert(i + 4, new(OpCodes.Ldarg_0)); //component selector
				codes.Insert(i + 4, new(OpCodes.Ldloc_S, 25)); // button
				inject3 = true;
			}
		}
		return codes.AsEnumerable();
	}

	[HarmonyPostfix]
	[HarmonyPatch(typeof(ComponentSelector), "GetCustomGenericType")]
	public static void AfterGetGenericTypes(ComponentSelector __instance, SyncRefList<TextField> ____customGenericArguments, SyncType ____genericType)
	{
		if (!LenowoTweeks_General.addDefaultTypes.Value) return;
		if (____genericType.Value == null || !____genericType.Value.IsGenericType) return;
		try
		{
			var editors = ____customGenericArguments;


			// same type parsing logic as ComponentSelector
			List<Type?> types = [];
			for (int i = 0; i < editors.Count; i++)
			{
				string text = editors[i]?.TargetString;
				if (string.IsNullOrWhiteSpace(text))
				{
					types.Add(null);
					continue;
				}

				Type? type = __instance.World.Types.ParseNiceType(text, allowAmbigious: true);
				types.Add(type);
			}

			var defTypes = LenowoTweeks_General.defaultTypes;

			for (int i = 0; i < editors.Count; i++)
			{
				TextField? texteditor = editors[i];
				var panel = texteditor.Slot.Parent.Parent;
				var thisContent = texteditor.Text.Content.Value;
				if (panel.ChildrenCount <= 3) continue;
				var fav = panel[3];
				var favButton = fav.GetComponent<Button>();
				var curTypeField = fav.GetComponentOrAttach<TypeField>().Type;
				if (curTypeField.Value != types[i])
				{
					var cType = types[i];
					curTypeField.Value = cType;
					var bad = fav[0].GetComponent<BooleanAssetDriver<ITexture2D>>();
					bad.State.Value = defTypes.Value.Contains(cType);
					var vm = fav[0].GetComponent<ValueMultiplexer<colorX>>();
					if (types[i] == null)
					{
						vm.Index.Value = 0;
						favButton.Enabled = false;
					}
					else
					{
						vm.Index.Value = bad.State.Value ? 1 : 2;
						favButton.Enabled = true;
					}
					fav.GetComponent<ButtonAudioClipPlayer>()?.Enabled = false;
				}

				if (thisContent.Equals("fish", StringComparison.InvariantCultureIgnoreCase))
				{
					// slot persistent is used to not try and call this every frame
					// not that this saves much, but would like to save where i can here
					if (favButton.Persistent)
					{
						favButton.Persistent = false;
						favButton.Enabled = true;
						var clip = fav.GetComponentOrAttach<StaticAudioClip>(out bool clipAttached);
						if (clipAttached) clip.URL.Value = new("resdb:///1ed74a85e7d9a8e2456fadbd276cb9dd223ad96377ad230409693d408524606e.wav");
						var player = fav.GetComponentOrAttach<ButtonAudioClipPlayer>(out bool playerAttached);
						player.Enabled = true;
						if (playerAttached)
						{
							var clipData = player.PressedClips.Add();
							clipData.Clip.Target = clip;
							clipData.MinVolume.Value = 0.1f;
							clipData.MaxVolume.Value = 0.1f;
							clipData.MaxSpeed.Value = 2f;
						}
					}
				}
				else
				{
					favButton.Persistent = true;
					if (favButton.Enabled && types[i] == null) favButton.Enabled = false;
				}
			}
		} catch { }
	}

	public static colorX GetContrastingColor(colorX input)
	{
		var HSV = new ColorHSV(input);
		return HSV.V > .5f ? new colorX(0, 0, 0, 1) : new colorX(1, 1, 1, 1);
	}

	public static void Otherbutton(Button button, ComponentSelector instance, UIBuilder ui, string catagory)
	{
		if (ShouldBeAParty(instance))
		{
			if (button.Label.Content.Value.Contains("Fire"))
			{
				button.Label.Content.Value = button.Label.Content.Value.Replace("True", "Deez").Replace("False", "Dose").Replace("Change", "NutsChange");
				//var index = button.Label.Content.Value.IndexOf("O");
				//var containsLocal = button.Label.Content.Value.Substring(index).Contains("Local");
				//var containsTrue = button.Label.Content.Value.Substring(index).Contains("True");
				//button.Label.Content.Value = button.Label.Content.Value.Substring(0,index) + " On" + (containsTrue ? " Dose": " Deez") + (containsLocal ? "" : " Local") + " Nuts";
			}
			if (button.Label.Content.Value.Contains("Async"))
			{
				button.Label.Content.Value = button.Label.Content.Value.Replace("Async", "ASink");
			}
		}


		ModifyButton(button, true);


	}

	public static void Catagory(Button button, ComponentSelector instance, UIBuilder ui, CategoryNode<Type> catagory)
	{
		button.Label.ParseRichText.Value = ShouldBeAParty(instance);
		if (LenowoTweeks_General.showCategoryCounts.Value)
		{
			button.Label.Content.Value = catagory.Name + " (" + catagory.ElementCount + ") >";
		}

		if (ShouldBeAParty(instance))
		{
			button.Label.ParseRichText.Value = true;
			button.LabelText = button.LabelText.Replace(" >", " <color=hero.purple>:3");
		}


		ModifyButton(button, false);
	}

	[HarmonyPrefix]
	[HarmonyPatch(typeof(ComponentSelector), "BuildUI")]
	public static void BeforeBuildUI(ComponentSelector __instance)
	{
		var slot = __instance.Slot;
		if (LenowoTweeks_General.canBeAParty.Value)
		{
			if (__instance.GetAllocatingUser()?.IsLocalUser ?? false)
			{
				if (slot.GetComponent<Comment>(c => c.Text.Value == CouldBeAPartyString) == null)
				{
					slot.AttachComponent<Comment>().Text.Value = CouldBeAPartyString;
				}
			}
		}
	}

	[HarmonyPostfix]
	[HarmonyPatch(typeof(ComponentSelector), "BuildUI")]
	public static void AfterBuildGenericTypes(ComponentSelector __instance)
	{
		var slot = __instance.Slot;
		// in case of setting for customizable randomized messages, this is out here for that
		var headertext = slot.FindChild("Image").FindChild("Header").FindChildInHierarchy("Text").GetComponent<Text>();

		if (ShouldBeAParty(__instance))
		{
			if (slot.GetComponent<Comment>(c => c.Text.Value == IsAPartyString) == null)
			{
				slot.AttachComponent<Comment>().Text.Value = IsAPartyString;
			}
			// its a party!!
			var num = RandomX.Hue;
			slot.FindChild("Image").GetComponent<Image>().Tint.Value = num;
			headertext.Color.Value = RandomX.Hue;

			//Horifying Wobbler
			var wobble = slot.GetComponentOrAttach<Wobbler2D>(out bool wobblerAttached);
			if (wobblerAttached)
			{
				wobble.Target.Target = slot.GetComponent<Canvas>().Size;
				wobble.Offset.Value = new float2(800f, 1200f);
				Traverse.Create(wobble).Field<Sync<float2>>("Speed").Value.Value = new(0.05f, 0.05f);
				Traverse.Create(wobble).Field<Sync<float2>>("Magnitude").Value.Value = new(200f, 200f);
			}

			var AudioClip = slot.GetComponentOrAttach<StaticAudioClip>(out bool audioClipAttached);
			if (audioClipAttached)
			{
				List<string> clips = ["resdb:///bdc6be11fdeede104a4b0cb3ea2f583bbe48c6aed97731313a818af08d3609c1", "resdb:///9de8c4e33701c7d74f047c5f4075296ee34e475fdf196fabb2b5a9491a92704c", "resdb:///bacee42662807e1bec7bf33f20b211bcbd05b7584be81787817c2f3af44a3130.ogg", "resdb:///bff1f05cd334eee789951cdbcf05c937486db23cb9279f04a27cae8d583e1b9e.ogg", "resdb:///994288f0f8348673bf427ff5234a61f7db93e8392f16a3b0871217506e7fa2ad", "resdb:///fe5cc5988d68caeb4c67d112115cdda4ffaeece9ba0a0d9033134a8523279f9e.wav"];
				bool doRandom = RandomX.Chance(0.5f);

				AudioClip.URL.Value = new(doRandom ? clips[RandomX.Range(clips.Count)] : clips[0]);

				var ClipPlayer = slot.GetComponentOrAttach<AudioClipPlayer>();
				ClipPlayer.Clip.Target = AudioClip;
				ClipPlayer.Loop = true;
				var Output = slot.GetComponentOrAttach<AudioOutput>();
				Output.Source.Target = ClipPlayer;
				Output.DistanceSpace.Value = AudioDistanceSpace.Global;
				Output.DopplerLevel.Value = 0f;
				Output.Volume.Value = 0.1f;
				ClipPlayer.Play();
			}

			List<string> messages = ["OH GREAT HEAVENS", "ruh roh raggy", "oh so colorful", ";3"];

			var msg = RandomX.Range(messages.Count);

			headertext.Content.Value = messages[msg];
		}
		else
		{
			var bg = slot.FindChild("Image").GetComponent<Image>();
			if (LenowoTweeks_General.backgroundColorOverride.Value != new colorX(0f, 0f))
			{
				bg.Tint.Value = LenowoTweeks_General.backgroundColorOverride.Value;
			}
			else if (LenowoTweeks_General.changeBGColor.Value)
			{
				bg.Tint.Value = LenowoTweeks_Core.secondaryUIColor.Value;
			}
		}
	}

	public static void AddDefaults(ComponentSelector instance, UIBuilder ui, Type baseType)
	{

		// this should always run no matter what
		AddItemPatches.CurrentTypes.Clear();

		if (LenowoTweeks_General.attacherMessages.Value)
		{
			var world = ui.World;

			List<string> messages = [
				"Hello, $USER.", "HAIIIIIIIIIIIIIIIIIIII", "Whatcha here for?", "Lookin' for an illegal type?", "What if it could be SH64?",
				// if alone, twice the chance of calling the user stinky :D
				"$USER is stinky.", "$RANDOMUSER is stinky.",
				"Surely this is the type...", "500 types."
			];
			List<string> aloneMessages = ["Where did everyone go?", "It's quiet here.", "<i>So empty...</i>", "I see you."];
			List<string> otherUserMessages = ["$HOST is watching.", "Where did $RANDOMUSER go?", "$RANDOMUSER is behind you!!"];
			List<string> partyMessages = ["<size=700%><color=red>F</color>IH", "ITS A PARTY!!!!!!"];

			var partyMsg = ShouldBeAParty(instance) ? partyMessages : [];
			var userCountBasedMsgs = world.ActiveUserCount == 1 ? aloneMessages : otherUserMessages;
			List<string> fishMsg = LenowoTweeks_General.fish.Value ? [partyMessages[0]] : [];
			var msgs = messages.Concat(userCountBasedMsgs).Concat(partyMsg).Concat(fishMsg).ToList();

			var msg = RandomX.Range(msgs.Count);

			StaticAudioClip? fishClip = null;

			bool fish = msgs[msg] == partyMessages[0];
			if (fish)
			{
				fishClip = ui.Current.AttachComponent<StaticAudioClip>();
				fishClip.URL.Value = new("resdb:///1ed74a85e7d9a8e2456fadbd276cb9dd223ad96377ad230409693d408524606e.wav");
				for (int i = 0; i < 2; i++)
				{
					var text2 = ui.Text("").Slot;
					text2.AttachComponent<Button>();
					var player = text2.AttachComponent<ButtonAudioClipPlayer>();
					var clipData = player.PressedClips.Add();
					clipData.Clip.Target = fishClip;
					clipData.MinVolume.Value = 0.1f;
					clipData.MaxVolume.Value = 0.1f;
					clipData.MaxSpeed.Value = 2f;
				}
			}

			var randomUser = ui.World.AllUsers.ToList().GetRandom();

			var realMsg = msgs[msg]
				.Replace("$USER", ui.World.LocalUser.UserName)
				.Replace("$HOST", ui.World.HostUser.UserName)
				.Replace("$RANDOMUSER", randomUser.UserName);

			var textElement = ui.Text($"<size=400%><color=hero.purple>{realMsg}</size>");

			if (fish)
			{
				// fish!
				for (int i = 0; i < 3; i++)
				{
					Slot text2;
					if (i == 0)
					{
						text2 = textElement.Slot;
					}
					else
					{
						text2 = ui.Text("").Slot;
						text2.AttachComponent<Button>();
					}
					var player = text2.AttachComponent<ButtonAudioClipPlayer>();
					var clipData = player.PressedClips.Add();
					clipData.Clip.Target = fishClip;
					clipData.MinVolume.Value = 0.1f;
					clipData.MaxVolume.Value = 0.1f;
					clipData.MaxSpeed.Value = 2f;
				}
				var speed = RandomX.Range(.5f, 2f);
				textElement.Slot.PlayOneShot(fishClip, distanceSpace: AudioDistanceSpace.Global, speed: speed, volume: 0.75f);

			}

			// todo:
			// resdb:///68c34cbf6375b257ca4175412b6f8a9033af0e39c74cf78485488513b689fbdf
			// resdb:///7d57871b41c93e4e83d597af1dd723d81adef3f7579ccc025ed563d4383bf28e
			// resdb:///e4195228e77008e6c4dfe887d973080bd8c5c7f480373917789acdf3a64f64a4.wav

		}

		if (LenowoTweeks_General.addDefaultTypes.Value)
		{
			{

				var genericArgumentEditors = Traverse.Create(instance).Field<SyncRefList<TextField>>("_customGenericArguments").Value;

				foreach (var texteditor in genericArgumentEditors)
				{
					var panel = texteditor.Slot.Parent.Parent;

					panel.Children[panel.ChildrenCount - 1].GetComponent<RectTransform>().AnchorMax.Value = new(0.94f, 1f);

					ui.NestInto(panel);
					var fav = ui.Button(new Uri("resdb:///44e8c56596b266e0099b0f6f9f014dc8929b0ea4eef16fcaa2faba8a079a4e71.png"));
					fav.Slot.Name = "Favorite";
					var iconSlot = fav.Icon.Slot;
					var tex1 = iconSlot.GetComponent<StaticTexture2D>();
					var tex2 = iconSlot.AttachComponent<StaticTexture2D>();
					tex2.URL.Value = new("resdb:///76b194bd2a8bd4c57ea5fbf1b35bf179a23945f13ed723162d2268a43c63a605.png");
					var bad = iconSlot.AttachComponent<BooleanAssetDriver<ITexture2D>>();
					bad.FalseTarget.Target = tex1;
					bad.TrueTarget.Target = tex2;
					bad.Target.Target = iconSlot.GetComponent<SpriteProvider>().Texture;
					var favl = fav.Slot.GetComponentOrAttach<LayoutElement>();
					favl.MinWidth.Value = 32;

					fav.ColorDrivers.RemoveAt(1);
					var vm = iconSlot.AttachComponent<ValueMultiplexer<colorX>>();
					vm.Target.Target = fav.Icon.Tint;
					vm.Values.Add().Value = RadiantUI_Constants.Neutrals.DISABLED;
					vm.Values.Add().Value = LenowoTweeks_Core.primaryUIColor.Value;
					vm.Values.Add().Value = LenowoTweeks_Core.secondaryUIColor.Value;

					var favSlot = fav.Slot;
					favSlot.GetComponent<RectTransform>().AnchorMin.Value = new(0.945f, 0f);
					fav.Enabled = false;

					fav.LocalPressed += (_, _) =>
					{
						Type? curType = favSlot.GetComponent<TypeField>()?.Type.Value ?? null;
						if (curType == null) return;
						var curArr = LenowoTweeks_General.defaultTypes.Value;
						if (curArr.Contains(curType))
						{
							curArr.Remove(curType);
							bad.State.Value = false;
							vm.Index.Value = 2;
						}
						else
						{
							curArr.Add(curType);
							bad.State.Value = true;
							vm.Index.Value = 1;
						}
						LenowoTweeks_General.defaultTypes.Value = curArr;
					};

					ui.NestOut();
				}
			}


			foreach (var type in LenowoTweeks_General.defaultTypes.Value)
			{
				try
				{
					var gt = baseType.MakeGenericType(type);
					if (!gt.IsValidGenericType(true) || !instance.World.Types.IsSupported(gt)) continue;
					AddTypeCustom(instance, ui, gt);
				} catch
				{

				}
			}
		}

	}

	public static void AddTypeCustom(ComponentSelector instance, UIBuilder ui, Type type)
	{
		var button = ui.Button((LocaleString)type.GetNiceName(), new colorX?(RadiantUI_Constants.Sub.CYAN), instance.GetMethodDelegate<ButtonEventHandler<string>>("OnAddComponentPressed"), instance.World.Types.EncodeType(type), 0.35f);
		AddItemPatches.OnAddNewButton(button, instance, ui, type);
	}

	public static void ApplySpacesInName(Sync<string> content)
	{
		content.Value = content.Value.Replace("_", " ");

		bool lastUpper = false;
		for (int i = 0; i < content.Value.Length && i < 100; i++)
		{
			var cur = content.Value[i];
			if (cur == '<')
			{
				content.Value = content.Value.Insert(i, " ");
				break;
			}

			if (char.IsUpper(cur) && !char.IsDigit(cur))
			{
				bool temp = lastUpper;
				lastUpper = true;
				if (i == 0) continue;
				if (i > 3 && content.Value.Substring(i - 2, 3) == "NaN") continue;
				if (i == content.Value.Length - 1 && cur == 'D' && char.IsDigit(content.Value[i - 1]))
				{
					content.Value = content.Value.Insert(i - 1, " ");
					i++;
					continue;
				}
				if (!temp)
				{
					content.Value = content.Value.Insert(i, " ");
					i++;
				}
				continue;
			}

			lastUpper = false;
		}

		// prevent double/triple spaces with this one simple trick!
		content.Value = content.Value.Replace("  ", " ").Replace("  ", " ").Replace("  ", " ");
	}

	public static void ModifyButton(Button button, bool dospaces)
	{
		dospaces &= LenowoTweeks_General.addSpacesInNames.Value;

		var label = button.Label;
		var tint = button.Slot.GetComponent<Image>().Tint;

		if (dospaces)
		{
			ApplySpacesInName(label.Content);
		}

		if (ShouldBeAParty(button.Slot.Parent.Parent))
		{
			label.Color.Value = RandomX.Hue;
			button.Slot.GetComponent<Image>().Tint.Value = RandomX.Hue.MulValue(0.2f);
		}

		else
		{
			colorX newTint = tint.Value;
			if (newTint == RadiantUI_Constants.Sub.PURPLE)
			{
				newTint = LenowoTweeks_General.groupingColor.Value;
			}
			else if (newTint == RadiantUI_Constants.Sub.CYAN)
			{
				newTint = LenowoTweeks_General.normalColor.Value;
			}
			else if (newTint == RadiantUI_Constants.Sub.GREEN)
			{
				newTint = LenowoTweeks_General.genericFolderColor.Value;
			}
			else if (newTint == RadiantUI_Constants.Sub.YELLOW)
			{
				newTint = LenowoTweeks_General.categoryColor.Value;
			}
			tint.Value = newTint;
			var contrasting = GetContrastingColor(newTint);
			button.ColorDrivers.RemoveAt(1);
			label.Color.Value = contrasting;
		}

	}



	[HarmonyPatch]
	public static class AddItemPatches
	{
		public static HashSet<Type> CurrentTypes = [];

		public static MethodInfo? TargetMethod()
		{
			// this some evil shit
			var t1 = typeof(ComponentSelector).InnerTypes().First(t => t.Name == "<>c__DisplayClass16_0");
			return t1.GetMethod("<BuildUI>g__AddGenericTypeButton|0", BindingFlags.NonPublic | BindingFlags.Instance);
		}

		public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
		{
			var codes = instructions.ToList();

			var getLabelMethod = typeof(Button).GetMethod("get_Label");
			object find1 = null;
			bool found = false;
			for (int i = 0; i < codes.Count; i++)
			{
				var code = codes[i];
				if (!found && code.opcode == OpCodes.Ldfld && codes[i - 1].opcode == OpCodes.Ldarg_0)
				{
					find1 = code.operand;
					found = true;
				}
				if (code.Calls(getLabelMethod))
				{
					yield return new(OpCodes.Ldarg_0);
					yield return new(OpCodes.Ldarg_0);
					yield return new(OpCodes.Ldfld, find1);
					yield return new(OpCodes.Ldarg_1);
					yield return new(OpCodes.Call, ((Delegate)OnAddNewButton).Method);
					yield return new(OpCodes.Ret);
					yield break;
				}

				yield return code;
			}
		}

		public static void OnAddNewButton(Button button, ComponentSelector instance, UIBuilder ui, Type innerType)
		{
			// already added? dont do it again!
			// - optimally this is done before the button is even created but its not like it matters *that* much
			if (CurrentTypes.Contains(innerType))
			{
				button.Slot.Destroy();
				return;
			}
			CurrentTypes.Add(innerType);

			// this is default but i remove the rest of the normal code so like, gotta do it here
			button.Label.ParseRichText.Value = false;

			try
			{
				if (LenowoTweeks_General.addDefaultTypes.Value)
				{
					if (innerType.GenericTypeArguments.Length == 1)
					{
						var genericArg = innerType.GenericTypeArguments[0];
						var buttonHolder = button.Slot.Parent.AddSlot($"{button.LabelText}");
						var bhrt = buttonHolder.AttachComponent<RectTransform>();
						var layout = buttonHolder.AttachComponent<LayoutElement>();
						var hl = buttonHolder.AttachComponent<HorizontalLayout>();
						hl.ForceExpandWidth.Value = false;
						layout.MinHeight.Value = 32;
						hl.Spacing.Value = 4;
						button.Slot.Parent = buttonHolder;
						button.Slot.GetComponent<LayoutElement>().FlexibleWidth.Value = 1;

						ui.NestInto(bhrt);
						var fav = ui.Button(new Uri("resdb:///44e8c56596b266e0099b0f6f9f014dc8929b0ea4eef16fcaa2faba8a079a4e71.png"));
						fav.Slot.Name = "Favorite";
						var iconSlot = fav.Icon.Slot;
						var tex1 = iconSlot.GetComponent<StaticTexture2D>();
						var tex2 = iconSlot.AttachComponent<StaticTexture2D>();
						tex2.URL.Value = new("resdb:///76b194bd2a8bd4c57ea5fbf1b35bf179a23945f13ed723162d2268a43c63a605.png");
						var bad = iconSlot.AttachComponent<BooleanAssetDriver<ITexture2D>>();
						bad.FalseTarget.Target = tex1;
						bad.TrueTarget.Target = tex2;
						bad.Target.Target = iconSlot.GetComponent<SpriteProvider>().Texture;
						var favl = fav.Slot.GetComponentOrAttach<LayoutElement>();
						favl.MinWidth.Value = 32;
						ui.NestOut();

						fav.ColorDrivers.RemoveAt(1);
						var vm = iconSlot.AttachComponent<ValueMultiplexer<colorX>>();
						vm.Values.Add().Value = RadiantUI_Constants.Neutrals.DISABLED;
						vm.Values.Add().Value = LenowoTweeks_Core.primaryUIColor.Value;
						vm.Values.Add().Value = LenowoTweeks_Core.secondaryUIColor.Value;
						vm.Target.Target = fav.Icon.Tint;
						vm.Index.Value = 2;

						Slot buttonHolderHolder = buttonHolder.Parent.FindChildOrAdd("TypeHolder");
						buttonHolderHolder.GetComponentOrAttach<RectTransform>();
						var vl = buttonHolderHolder.GetComponentOrAttach<VerticalLayout>();
						vl.ForceExpandHeight.Value = false;
						vl.Spacing.Value = 8;
						buttonHolder.Parent = buttonHolderHolder;

						buttonHolder.OrderOffset = buttonHolderHolder.ChildrenCount - 1;

						if (LenowoTweeks_General.defaultTypes.Value.Contains(genericArg))
						{
							bad.State.Value = true;
							vm.Index.Value = 1;
							buttonHolder.OrderOffset = -1000000;
						}


						fav.LocalPressed += (_, _) =>
						{
							var curArr = LenowoTweeks_General.defaultTypes.Value;
							if (curArr.Contains(genericArg))
							{
								curArr.Remove(genericArg);
								bad.State.Value = false;
								vm.Index.Value = 2;
								buttonHolder.OrderOffset += 1000000;
							}
							else
							{
								curArr.Add(genericArg);
								bad.State.Value = true;
								vm.Index.Value = 1;
								buttonHolder.OrderOffset -= 1000000;
							}
							LenowoTweeks_General.defaultTypes.Value = curArr;
						};
					}
				}
			} catch
			{

			}


			ModifyButton(button, true);
		}
	}

}
