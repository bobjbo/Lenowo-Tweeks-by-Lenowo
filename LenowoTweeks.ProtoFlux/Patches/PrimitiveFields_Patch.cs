using FrooxEngine;
using FrooxEngine.ProtoFlux;
using FrooxEngine.UIX;

using HarmonyLib;

namespace LenowoTweeks.ProtoFlux.Patches;

[HarmonyPatch]
public class PrimitiveFields_Patch
{
	[HarmonyPostfix]
	[HarmonyPatch(typeof(PrimitiveMemberEditor), "BuildUI")]
	public static void Postfix(PrimitiveMemberEditor __instance, SyncRef<TextEditor> ____textEditor, RelayRef<IField> ____target)
	{
		Slot textEditorSlot = ____textEditor.Target.Slot;
		if (__instance.World.IsUserspace())
		{
			var parentDynSpace = __instance.Slot.GetComponentInParents<DynamicVariableSpace>();
			if (parentDynSpace != null && parentDynSpace.SpaceName.Value == "Config") return;
		}

		if (!LenowoTweeks_ProtoFlux.expandedProtofluxStringInputs.Value) return;

		if (__instance.Slot.GetComponentInParents<ProtoFluxNodeVisual>() == null) return;


		if (____target.Target.ValueType == typeof(string) || ____target.Target.ValueType == typeof(Uri))
		{
			Text text = ____textEditor.Target.Text.Target as Text;
			text.Size.Value = 16f;
			text.HorizontalAutoSize.Value = false;
			text.VerticalAutoSize.Value = false;
			____textEditor.Target.Slot.GetComponent<LayoutElement>().MinWidth.Value = 96f;
			OverlappingLayout overlap = textEditorSlot.GetComponentOrAttach<OverlappingLayout>();
			overlap.PaddingBottom.Value = 2f;
			overlap.PaddingTop.Value = 2f;
			overlap.PaddingLeft.Value = 6f;
			overlap.PaddingRight.Value = 6f;

			var csf1 = textEditorSlot.GetComponentOrAttach<ContentSizeFitter>();
			csf1.VerticalFit.Value = SizeFit.PreferredSize;
			csf1.HorizontalFit.Value = SizeFit.PreferredSize;

			textEditorSlot.Parent.GetComponentOrAttach<ContentSizeFitter>().VerticalFit.Value = SizeFit.PreferredSize;
			textEditorSlot.Parent.Parent.GetComponentOrAttach<OverlappingLayout>();
			var csf2 = textEditorSlot.Parent.Parent.GetComponentOrAttach<ContentSizeFitter>();
			csf2.VerticalFit.Value = SizeFit.PreferredSize;
			csf2.HorizontalFit.Value = SizeFit.PreferredSize;
			
			var csf3 = textEditorSlot.Parent.Parent.Parent.GetComponentOrAttach<ContentSizeFitter>();
			csf3.VerticalFit.Value = SizeFit.MinSize;
			csf3.HorizontalFit.Value = SizeFit.MinSize;

			var canv = textEditorSlot.GetComponentInParents<Canvas>();
			var csf4 = canv.Slot.GetComponentOrAttach<ContentSizeFitter>();
			csf4.VerticalFit.Value = SizeFit.MinSize;
			csf4.HorizontalFit.Value = SizeFit.MinSize;

			canv.Size.Value = new(0, 0);

			if (LenowoTweeks_ProtoFlux.ExpandInputsToLeft.Value)
			{
				var rect = canv.Slot.GetComponent<RectTransform>();
				rect.Pivot.Value = new(1f, 0.5f);
			}
		}
	}
}
