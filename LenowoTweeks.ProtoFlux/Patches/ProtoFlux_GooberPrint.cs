using Elements.Core;

using FrooxEngine;
using FrooxEngine.ProtoFlux;

using HarmonyLib;

using LenowoTweeks.Core;

namespace LenowoTweeks.ProtoFlux.Patches;

[HarmonyPatch]
public class ProtoFlux_GooberPrint
{
	[HarmonyPrefix]
	[HarmonyPatch(typeof(ProtoFluxTool), "OnUnpack")]
	public static bool CheckUnpackInPrint(Slot root)
	{
		bool alwaysGPUnpack = LenowoTweeks_ProtoFlux.AlwaysGooberUnpack.Value;
		bool checkContainsFluxNode = LenowoTweeks_ProtoFlux.GooberUnpackFluxSlots.Value;
		bool checkMoreGP = LenowoTweeks_ProtoFlux.MoreGooberUnpack.Value;
		bool tryUnpackInGP = LenowoTweeks_ProtoFlux.AllowGooberUnpack.Value;
		bool checkGPTag = tryUnpackInGP || checkMoreGP;
		bool isUnpackingInGP = alwaysGPUnpack;
		if (!alwaysGPUnpack)
		{
			string tag = root.Tag;
			if (checkGPTag) isUnpackingInGP = !string.IsNullOrWhiteSpace(tag) && tag.StartsWith("[") && tag.Contains("&");
			if (checkMoreGP) isUnpackingInGP |= tag == "GPFolder" || root.FindChild(c => c.Tag == "GPFolder", 0) != null;
			if (checkContainsFluxNode) isUnpackingInGP |= root.Children.Any(s => s.GetComponent<ProtoFluxNode>() != null);
		}

		if (!isUnpackingInGP) return true;

		// new goober

		root.StartTask(async () =>
		{
			Uri spawnUri = (await root.Cloud.Variables.Read<Uri>("U-1O0jo6sFCi0", "U-1O0jo6sFCi0.Rosa.GooberPrint")).Entity;

			Slot GooberPrint = root.LocalUserSpace.AddSlot("GooberPrint Spawner", false);

			GooberPrint.PositionInFrontOfUser(distance: 0f, scale: false);
			GooberPrint.Forward = root.LocalUserRoot.ViewRotation * new float3(0, 0, 1f);
			GooberPrint.Up = root.LocalUserRoot.Slot.Up;
			GooberPrint.GlobalPosition += 0.5f * GooberPrint.Forward;

			// "GooberPrint" is not gooberprint

			await Helpers.CloudSpawn(spawnUri, GooberPrint);

			// "GooberPrint" is now gooberprint???

			// Reset position back to the user because for some reason it doesnt always do that
			GooberPrint.PositionInFrontOfUser(distance: 0f, scale: false);
			GooberPrint.Forward = root.LocalUserRoot.ViewRotation * new float3(0, 0, 1f);
			GooberPrint.Up = root.LocalUserRoot.Slot.Up;
			GooberPrint.GlobalPosition += 0.5f * GooberPrint.Forward;

			if (GooberPrint == null || GooberPrint.IsRemoved) return;

			Slot GooberProcessing = GooberPrint.Children[0];

			// writing the variable is fine, but unpacking + snapping requires a delay between the steps.

			GooberProcessing.WriteDynamicVariable<Slot>("GooberPrint/UnpackRoot", root);

			await new Updates(6);

			// unpacking a GP packed slot is normal, but GPFolder / a slot that contains a GPFolder is not intended, but supported (because i added it)
			// i could do the check here, but in the case that the check needs to change, it being on the item itself means the mod doesnt have to update.
			ProtoFluxHelper.DynamicImpulseHandler.TriggerDynamicImpulse(GooberProcessing, "GPUnpack", false, null);

			await new Updates(6);

			ProtoFluxHelper.DynamicImpulseHandler.TriggerDynamicImpulse(GooberProcessing, "GPSnapNodes", false, null);
		});

		return false;
	}
}
