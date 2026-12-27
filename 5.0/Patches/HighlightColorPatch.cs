using System.Reflection;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace CompatibilityHighlighter.Patches
{
    internal sealed class HighlightColorPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(GridItemView), "ShowAcceptHighlight");

        [PatchPostfix]
        private static void Postfix(GridItemView __instance) =>
            ViewFields.RefreshHighlightColor(__instance);
    }

    internal sealed class HighlightColorUpdateInfoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(GridItemView), "UpdateInfo");

        [PatchPostfix]
        private static void Postfix(GridItemView __instance) =>
            ViewFields.RefreshHighlightColor(__instance);
    }

    internal sealed class HighlightColorUpdateStaticInfoPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() =>
            AccessTools.Method(typeof(GridItemView), "UpdateStaticInfo");

        [PatchPostfix]
        private static void Postfix(GridItemView __instance) =>
            ViewFields.RefreshHighlightColor(__instance);
    }
}
