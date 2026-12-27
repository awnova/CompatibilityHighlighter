using System;
using EFT.UI.DragAndDrop;
using UnityEngine;

namespace CompatibilityHighlighter
{
    internal static class ViewFields
    {
        internal const float HighlightAlpha = 50f / 255f;

        // Resolving the properties here surfaces interop issues at startup instead of on the first hover.
        internal static bool Validate()
        {
            try
            {
                _ = ItemView.DefaultSelectedColor;
                return true;
            }
            catch (Exception ex)
            {
                Plugin.LOG.LogError($"ItemView highlight properties could not be resolved: {ex}");
                return false;
            }
        }

        // False while the game still hides the item's identity: not yet searched in a
        // container, or searched but not yet examined.
        internal static bool IsRevealed(ItemView view)
        {
            try
            {
                return view != null && view.IsSearched && view.Examined;
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"IsRevealed failed: {e}");
                return false;
            }
        }

        internal static void ApplyHighlight(ItemView view, Color color)
        {
            try
            {
                if (view == null)
                {
                    return;
                }

                color.a = HighlightAlpha;
                view.SelectedColor = color;
                view.HighlightedGlobally = true;
                view.UpdateColor();
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"ApplyHighlight failed: {e}");
            }
        }

        internal static void ClearHighlight(ItemView view)
        {
            try
            {
                if (view == null)
                {
                    return;
                }

                view.SelectedColor = ItemView.DefaultSelectedColor;
                view.HighlightedGlobally = false;
                view.UpdateColor();
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"ClearHighlight failed: {e}");
            }
        }

        internal static void RefreshHighlightColor(ItemView view)
        {
            try
            {
                var driver = HoverHighlightDriver.Instance;
                if (view == null || driver == null || !driver.SessionActive || !view.HighlightedGlobally)
                {
                    return;
                }

                var panel = view.ColorPanel;
                if (panel == null)
                {
                    return;
                }

                var color = Plugin.CompatibleColor.Value;
                color.a = HighlightAlpha;
                panel.color = color;
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"RefreshHighlightColor failed: {e}");
            }
        }
    }
}
