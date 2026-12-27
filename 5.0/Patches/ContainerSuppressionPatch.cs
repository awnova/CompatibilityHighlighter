using System;
using System.Reflection;
using EFT.InventoryLogic;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace CompatibilityHighlighter.Patches
{
    internal sealed class ContainerSuppressionPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(GridItemView), nameof(GridItemView.CheckAcceptHandler));

        [PatchPostfix]
        private static void Postfix(GridItemView __instance)
        {
            try
            {
                if (__instance == null)
                {
                    return;
                }

                var driver = HoverHighlightDriver.Instance;
                if (driver == null || !driver.SessionActive)
                {
                    return;
                }

                if (!__instance.HighlightedGlobally)
                {
                    return;
                }

                // The game's accept highlight ignores search state, which would reveal what an
                // unsearched or unexamined item is. Suppressed regardless of IncludeContainers.
                if (!ViewFields.IsRevealed(__instance))
                {
                    ViewFields.ClearHighlight(__instance);
                    return;
                }

                if (Plugin.IncludeContainers.Value)
                {
                    return;
                }

                var item = __instance.Item;
                if (item == null)
                {
                    return;
                }

                var isContainer = item is CompoundItem compound && compound.Grids.Length > 0;
                var isMergeTarget = item.StackMaxSize > 1;

                if (isContainer || isMergeTarget)
                {
                    ViewFields.ClearHighlight(__instance);
                }
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[ContainerSuppression] CheckAcceptHandler postfix failed: {e}");
            }
        }
    }
}
