using System;
using System.Reflection;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine.EventSystems;

namespace CompatibilityHighlighter.Patches
{
    internal sealed class ItemViewHoverEnterPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(ItemView), nameof(ItemView.OnPointerEnter));

        [PatchPostfix]
        private static void Postfix(ItemView __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }

                Plugin.LOG?.LogDebug($"[HoverPatch] OnPointerEnter fired: {HoverHighlightDriver.Describe(__instance)}");
                HoverHighlightDriver.Instance?.OnHoverEnter(__instance);
                ViewFields.RefreshHighlightColor(__instance);
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverPatch] OnPointerEnter handling failed: {e}");
            }
        }
    }

    internal sealed class ItemViewHoverExitPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(ItemView), nameof(ItemView.OnPointerExit));

        [PatchPostfix]
        private static void Postfix(ItemView __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }

                Plugin.LOG?.LogDebug($"[HoverPatch] OnPointerExit fired: {HoverHighlightDriver.Describe(__instance)}");
                HoverHighlightDriver.Instance?.OnHoverExit(__instance);
                ViewFields.RefreshHighlightColor(__instance);
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverPatch] OnPointerExit handling failed: {e}");
            }
        }
    }

    internal sealed class ItemViewDragBeginPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(ItemView), nameof(ItemView.OnBeginDrag));

        // OnBeginDrag fires for any press-and-move, but the game only starts a drag when
        // CanDrag allows it. Mirroring that check keeps the driver from flagging a drag that
        // never happens (and whose OnEndDrag some subclasses never forward to the base).
        [PatchPrefix]
        private static void Prefix(ItemView __instance, PointerEventData eventData)
        {
            try
            {
                if (__instance != null && __instance.CanDrag(eventData))
                {
                    HoverHighlightDriver.Instance?.OnDragBegin();
                }
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverPatch] OnBeginDrag handling failed: {e}");
            }
        }
    }

    internal sealed class ItemViewDragEndPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(ItemView), nameof(ItemView.OnEndDrag));

        [PatchPostfix]
        private static void Postfix()
        {
            try
            {
                HoverHighlightDriver.Instance?.OnDragEnd();
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverPatch] OnEndDrag handling failed: {e}");
            }
        }
    }
}
