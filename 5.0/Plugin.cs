using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using CompatibilityHighlighter.Patches;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace CompatibilityHighlighter
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    [BepInProcess("EscapeFromTarkov.exe")]
    public sealed class Plugin : BasePlugin
    {
        internal const string PluginGuid = "com.awnova.compatibilityhighlighter";
        internal const string PluginName = "CompatibilityHighlighter";
        internal const string PluginVersion = "1.3.2";

        internal static ManualLogSource LOG;

        private static int _failedPatches;

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> HoverDelay;
        internal static ConfigEntry<bool> SuppressDuringDrag;
        internal static ConfigEntry<bool> IncludeContainers;
        internal static ConfigEntry<Color> CompatibleColor;
        internal static ConfigEntry<bool> RecolorSlotOutline;
        internal static ConfigEntry<bool> HighlightTraderInventory;

        public override void Load()
        {
            LOG = Log;

            Il2CppInjection.RegisterAll(typeof(Plugin).Assembly, Log);
            BindConfig();

            if (!ViewFields.Validate())
            {
                _failedPatches++;
            }

            AddComponent<HoverHighlightDriver>();
            AddComponent<CellBorderOverlay>();

            EnablePatchSafely(() => new ItemViewHoverEnterPatch(), "hover enter");
            EnablePatchSafely(() => new ItemViewHoverExitPatch(), "hover exit");
            EnablePatchSafely(() => new ItemViewDragBeginPatch(), "drag begin");
            EnablePatchSafely(() => new ItemViewDragEndPatch(), "drag end");
            EnablePatchSafely(() => new ContainerSuppressionPatch(), "container suppression");
            EnablePatchSafely(() => new HighlightColorPatch(), "highlight color accept");
            EnablePatchSafely(() => new HighlightColorUpdateInfoPatch(), "highlight color update info");
            EnablePatchSafely(() => new HighlightColorUpdateStaticInfoPatch(), "highlight color update static info");
            EnablePatchSafely(() => new SlotOutlineColorPatch(), "slot outline");
            EnablePatchSafely(() => new ItemUiContextRegisterViewPatch(), "ItemUiContext register");
            EnablePatchSafely(() => new ItemUiContextUnregisterViewPatch(), "ItemUiContext unregister");

            if (_failedPatches == 0)
            {
                LOG.LogInfo("CompatibilityHighlighter loaded.");
            }
            else
            {
                LOG.LogError($"CompatibilityHighlighter loaded, but {_failedPatches} patch(es) failed to apply. " +
                             "The game version is most likely newer than this build - see the errors above.");
            }
        }

        // The factory runs inside the try so a failing static initializer in a patch class
        // (e.g. a renamed private field) is reported like any other patch failure.
        private static void EnablePatchSafely(Func<ModulePatch> createPatch, string name)
        {
            try
            {
                createPatch().Enable();
                LOG.LogInfo($"Enabled {name} patch.");
            }
            catch (Exception ex)
            {
                _failedPatches++;
                LOG.LogError($"Failed to enable {name} patch: {ex}");
            }
        }

        private void BindConfig()
        {
            Enabled = Config.Bind(
                "General", "Enabled", true,
                "Highlight compatible items while hovering them in the inventory.");

            HoverDelay = Config.Bind(
                "General", "Hover Delay", 0.1f,
                new ConfigDescription(
                    "Seconds the cursor must rest on an item before the highlight appears. Keeps a quick sweep across the stash from strobing.",
                    new AcceptableValueRange<float>(0f, 1f)));

            SuppressDuringDrag = Config.Bind(
                "General", "Suppress During Drag", true,
                "While an item is actually picked up (click and hold), stand down and let the base game's own drag highlight do its thing. Turn off to keep the mod's own highlight, in your chosen color, for the whole drag: it freezes on the item you picked up rather than re-targeting cells you drag across.");

            IncludeContainers = Config.Bind(
                "General", "Include Containers", false,
                "Also highlight storage containers (backpacks, rigs, cases) and stacks the hovered item could merge into. Off by default: this mod is about what attaches to what, not about where an item physically fits.");

            CompatibleColor = Config.Bind(
                "General", "Compatible Color", new Color(0.06f, 0.38f, 0.06f),
                "Color used to highlight compatible items. Defaults to the same green EFT itself uses for a valid drag-and-drop placement (GridView.ValidMoveColor).");

            RecolorSlotOutline = Config.Bind(
                "General", "Recolor Equipment Slots", false,
                "Recolor the game's native compatible-slot outline (shown on equipment/mod slots while the mod's hover preview is active) to match Compatible Color. Off keeps the game's default green outline.");

            HighlightTraderInventory = Config.Bind(
                "General", "Highlight Trader Inventory", false,
                "Also trigger the hover highlight for items in a trader's sell screen. Trader stock can't be dragged, so only reverse highlighting (marking which of your own items/slots the hovered item fits) is shown - the game itself won't glow the trader's own slots for an item you don't own.");
        }
    }
}
