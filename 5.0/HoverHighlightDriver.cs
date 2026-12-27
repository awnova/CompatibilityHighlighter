using System;
using System.Collections.Generic;
using Comfort.Common;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.DragAndDrop;
using UnityEngine;
using InvContainer = EFT.InventoryLogic.IContainer;

namespace CompatibilityHighlighter
{
    public sealed class HoverHighlightDriver : MonoBehaviour
    {
        internal static HoverHighlightDriver Instance { get; private set; }

        private ItemView _pendingView;
        private float _pendingSince;
        private DragItemContext _forwardContext;
        private readonly List<ItemView> _reverseTinted = new List<ItemView>();
        private readonly List<RectTransform> _borderCells = new List<RectTransform>();
        private ItemView[] _sessionViews;
        private IntPtr _polledContextPtr;
        private ItemView _polledView;
        private bool _dragActive;
        private bool _sessionApplied;
        private bool _loggedCompatibilityError;
        private bool _loggedPollError;
        private bool _loggedColorEnforcement;

        internal bool SessionActive => _forwardContext != null || _reverseTinted.Count > 0;

        internal DragItemContext ForwardContext => _forwardContext;

        private static bool FrozenForDrag => !Plugin.SuppressDuringDrag.Value;

        internal static string Describe(ItemView view)
        {
            try
            {
                if (view == null)
                {
                    return "<null>";
                }

                var item = view.Item;
                return $"{view.GetType().Name}(item={(item != null ? item.Id : "<null>")})";
            }
            catch (Exception)
            {
                return "<invalid>";
            }
        }

        private static bool IsUsable(ItemView view)
        {
            try
            {
                return view != null && view.ItemContext != null && view.Item != null;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            try
            {
                ClearHighlight();
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Hover] OnDestroy failed: {e}");
            }
            finally
            {
                if (Instance == this)
                {
                    Instance = null;
                }
            }
        }

        internal void OnHoverEnter(ItemView view)
        {
            try
            {
                if (!Plugin.Enabled.Value || view == null)
                {
                    Plugin.LOG.LogDebug($"[Hover] Enter ignored: enabled={Plugin.Enabled.Value}, view={Describe(view)}");
                    return;
                }

                if (_dragActive)
                {
                    Plugin.LOG.LogDebug($"[Hover] Enter ignored: drag active, view={Describe(view)}");
                    return;
                }

                // An unsearched or unexamined item's identity is hidden, so hovering it must not reveal
                // what it fits.
                if (!ViewFields.IsRevealed(view))
                {
                    Plugin.LOG.LogDebug($"[Hover] Enter ignored: not revealed, view={Describe(view)}");
                    return;
                }

                var context = view.ItemContext;
                if (context == null || !context.IsPreviewHighlightAvailable)
                {
                    Plugin.LOG.LogDebug($"[Hover] Enter ignored: context={context != null}, preview={(context != null && context.IsPreviewHighlightAvailable)}, view={Describe(view)}");
                    return;
                }

                var traderException = Plugin.HighlightTraderInventory.Value &&
                                       context.ViewType == EItemViewType.TradingTrader;
                if (!context.DragAvailable && !traderException)
                {
                    Plugin.LOG.LogDebug($"[Hover] Enter ignored: dragAvailable=false, viewType={context.ViewType}, view={Describe(view)}");
                    return;
                }

                Plugin.LOG.LogDebug($"[Hover] Enter accepted: {Describe(view)}, viewType={context.ViewType}, dragAvailable={context.DragAvailable}, traderException={traderException}");
                ClearHighlight();
                _pendingView = view;
                _pendingSince = Time.unscaledTime;
            }
            catch (Exception e)
            {
                Plugin.LOG.LogDebug($"[Hover] Enter failed: {e}");
            }
        }

        internal void OnHoverExit(ItemView view)
        {
            try
            {
                if (_dragActive && FrozenForDrag)
                {
                    Plugin.LOG.LogDebug($"[Hover] Exit ignored during frozen drag: {Describe(view)}");
                    return;
                }

                Plugin.LOG.LogDebug($"[Hover] Exit: {Describe(view)}, wasPending={view == _pendingView}, sessionActive={SessionActive}");

                if (view == _pendingView)
                {
                    _pendingView = null;
                }

                ClearHighlight();
            }
            catch (Exception e)
            {
                Plugin.LOG.LogDebug($"[Hover] Exit failed: {e}");
            }
        }

        internal void OnDragBegin()
        {
            try
            {
                Plugin.LOG.LogDebug("[Hover] Drag begin");
                _dragActive = true;

                if (FrozenForDrag)
                {
                    return;
                }

                _pendingView = null;
                ClearHighlight();
            }
            catch (Exception e)
            {
                Plugin.LOG.LogDebug($"[Hover] Drag begin failed: {e}");
            }
        }

        internal void OnDragEnd()
        {
            try
            {
                Plugin.LOG.LogDebug("[Hover] Drag end");
                _dragActive = false;
                _pendingView = null;
                ClearHighlight();
            }
            catch (Exception e)
            {
                Plugin.LOG.LogDebug($"[Hover] Drag end failed: {e}");
            }
        }

        private void PollHoveredView()
        {
            try
            {
                PollHoveredViewInternal();
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverPoll] Polling failed: {e}");
            }
        }

        private void PollHoveredViewInternal()
        {
            var ui = ItemUiContext.Instance;
            if (ui == null)
            {
                return;
            }

            var context = ui.CurrentItemContext;
            var contextPtr = context != null ? context.Pointer : IntPtr.Zero;
            if (contextPtr == _polledContextPtr)
            {
                return;
            }

            var previousView = _polledView;
            _polledContextPtr = contextPtr;
            _polledView = null;

            ItemView view = null;
            int scanned = 0;
            if (contextPtr != IntPtr.Zero)
            {
                var views = GetAllItemViews();
                scanned = views.Length;
                for (int i = 0; i < views.Length; i++)
                {
                    try
                    {
                        var candidate = views[i];
                        if (candidate == null)
                        {
                            continue;
                        }

                        var candidateContext = candidate.ItemContext;
                        if (candidateContext != null && candidateContext.Pointer == contextPtr)
                        {
                            view = candidate;
                            break;
                        }
                    }
                    catch (Exception e)
                    {
                        Plugin.LOG.LogDebug($"[HoverPoll] Candidate scan failed: {e}");
                    }
                }
            }

            _polledView = view;
            Plugin.LOG.LogDebug($"[HoverPoll] Context changed: ptr=0x{contextPtr.ToInt64():X}, previous={Describe(previousView)}, current={Describe(view)}, scannedViews={scanned}");

            if (previousView != null && previousView != view)
            {
                OnHoverExit(previousView);
            }
            else if (contextPtr == IntPtr.Zero && (SessionActive || _pendingView != null))
            {
                OnHoverExit(null);
            }

            if (view != null && view != previousView)
            {
                OnHoverEnter(view);
            }
        }

        private void Update()
        {
            try
            {
                PollHoveredView();
            }
            catch (Exception e)
            {
                if (!_loggedPollError)
                {
                    _loggedPollError = true;
                    Plugin.LOG.LogError($"Hover polling failed: {e}");
                }
            }

            if (_pendingView == null || _sessionApplied)
            {
                return;
            }

            if (Time.unscaledTime - _pendingSince < Plugin.HoverDelay.Value)
            {
                return;
            }

            var view = _pendingView;
            if (!IsUsable(view))
            {
                Plugin.LOG.LogDebug($"[Hover] Pending view became invalid: {Describe(view)}");
                _pendingView = null;
                return;
            }

            try
            {
                Plugin.LOG.LogDebug($"[Hover] Applying highlight for {Describe(view)} after delay");
                _sessionApplied = true;
                var views = GetAllItemViews();
                _sessionViews = views;
                HighlightForward(view);
                HighlightReverse(view, views);
                RebuildBorderOverlay(views);
                Plugin.LOG.LogDebug($"[Hover] Applied: forward={_forwardContext != null}, reverseTinted={_reverseTinted.Count}, borderCells={_borderCells.Count}");
            }
            catch (Exception e)
            {
                Plugin.LOG.LogError($"Failed to apply hover highlight: {e}");
                _pendingView = null;
                ClearHighlight();
            }
        }

        // The game refreshes the highlight color from inlined code paths, so a postfix on
        // UpdateColor cannot be used. Keep the compatible color applied while the session is active.
        private void LateUpdate()
        {
            if (!_sessionApplied || _sessionViews == null)
            {
                return;
            }

            try
            {
                var color = Plugin.CompatibleColor.Value;
                color.a = ViewFields.HighlightAlpha;
                int highlighted = 0;
                int applied = 0;

                for (int i = 0; i < _sessionViews.Length; i++)
                {
                    try
                    {
                        var view = _sessionViews[i];
                        if (view == null || !view.HighlightedGlobally)
                        {
                            continue;
                        }

                        highlighted++;
                        var panel = view.ColorPanel;
                        if (panel != null)
                        {
                            panel.color = color;
                            applied++;
                        }
                    }
                    catch (Exception e)
                    {
                        Plugin.LOG.LogDebug($"[Hover] Color enforcement skipped a view: {e}");
                    }
                }

                if (!_loggedColorEnforcement && highlighted > 0)
                {
                    _loggedColorEnforcement = true;
                    Plugin.LOG.LogDebug($"[Hover] Color enforcement: highlighted={highlighted}, applied={applied}, color={color}");
                }
            }
            catch (Exception e)
            {
                Plugin.LOG.LogDebug($"[Hover] Color enforcement failed: {e}");
            }
        }

        private void RebuildBorderOverlay(ItemView[] views)
        {
            _borderCells.Clear();
            int highlighted = 0;

            if (views != null)
            {
                foreach (var candidate in views)
                {
                    try
                    {
                        if (candidate != null && candidate.HighlightedGlobally)
                        {
                            highlighted++;
                            var rect = candidate.transform.TryCast<RectTransform>();
                            if (rect != null)
                            {
                                _borderCells.Add(rect);
                            }
                        }
                    }
                    catch (Exception e)
                    {
                        Plugin.LOG.LogDebug($"[Hover] Border candidate skipped: {e}");
                    }
                }
            }

            Plugin.LOG.LogDebug($"[Hover] Border overlay: highlightedViews={highlighted}, cells={_borderCells.Count}, hasInstance={CellBorderOverlay.HasInstance}");
            CellBorderOverlay.Rebuild(_borderCells, Plugin.CompatibleColor.Value);
        }

        private void HighlightForward(ItemView view)
        {
            try
            {
                if (!IsUsable(view))
                {
                    return;
                }

                var ui = ItemUiContext.Instance;
                if (ui == null)
                {
                    Plugin.LOG.LogDebug("[Hover] Forward skipped: ItemUiContext.Instance is null");
                    return;
                }

                var context = view.ItemContext;
                if (context == null || !context.DragAvailable)
                {
                    Plugin.LOG.LogDebug($"[Hover] Forward skipped: context/drag unavailable, view={Describe(view)}");
                    return;
                }

                // DragItemContext's ctor reads Item.Parent, which throws for detached items
                // (trader offers, previews, etc.) that have no CurrentAddress.
                var item = view.Item;
                if (item == null || item.CurrentAddress == null)
                {
                    Plugin.LOG.LogDebug($"[Hover] Forward skipped: detached item, view={Describe(view)}");
                    return;
                }

                var forward = new DragItemContext(context, view.ItemRotation);
                _forwardContext = forward;
                Plugin.LOG.LogDebug($"[Hover] Forward registering view: {Describe(view)}");
                ui.RegisterView(forward);
                Plugin.LOG.LogDebug($"[Hover] Forward registered: contextSet={_forwardContext != null}");
            }
            catch (Exception e)
            {
                Plugin.LOG.LogDebug($"[Hover] Forward registration failed: {e}");
                if (_forwardContext != null)
                {
                    try
                    {
                        ItemUiContext.Instance?.UnregisterView(_forwardContext);
                    }
                    catch (Exception unregisterError)
                    {
                        Plugin.LOG.LogDebug($"[Hover] Forward cleanup failed: {unregisterError}");
                    }

                    _forwardContext = null;
                }
            }
        }

        private void HighlightReverse(ItemView view, ItemView[] views)
        {
            try
            {
                if (views == null || !IsUsable(view))
                {
                    return;
                }

                var hoveredItem = view.Item;
                if (hoveredItem == null)
                {
                    return;
                }

                var acceptors = new List<InvContainer>();
                var installed = new HashSet<Item>();
                CollectAcceptors(hoveredItem, acceptors, installed);

                var candidateAcceptors = new List<InvContainer>();
                var color = Plugin.CompatibleColor.Value;
                int candidates = 0;
                int matched = 0;

                foreach (var candidate in views)
                {
                    try
                    {
                        if (candidate == null || candidate == view || !ViewFields.IsRevealed(candidate))
                        {
                            continue;
                        }

                        var item = candidate.Item;
                        if (item == null || item == hoveredItem || installed.Contains(item))
                        {
                            continue;
                        }

                        if (candidate.HighlightedGlobally)
                        {
                            continue;
                        }

                        candidates++;
                        var fits = acceptors.Count > 0 && FitsAny(acceptors, item);

                        if (!fits)
                        {
                            candidateAcceptors.Clear();
                            CollectAcceptors(item, candidateAcceptors, null);
                            fits = candidateAcceptors.Count > 0 && FitsAny(candidateAcceptors, hoveredItem);
                        }

                        if (!fits)
                        {
                            continue;
                        }

                        matched++;
                        ViewFields.ApplyHighlight(candidate, color);
                        _reverseTinted.Add(candidate);
                    }
                    catch (Exception e)
                    {
                        Plugin.LOG.LogDebug($"[Hover] Reverse candidate skipped: {e}");
                    }
                }

                Plugin.LOG.LogDebug($"[Hover] Reverse: hovered={Describe(view)}, views={views.Length}, acceptors={acceptors.Count}, candidates={candidates}, matches={matched}, tinted={_reverseTinted.Count}");
            }
            catch (Exception e)
            {
                Plugin.LOG.LogDebug($"[Hover] Reverse highlight failed: {e}");
            }
        }

        private static void CollectAcceptors(Item item, List<InvContainer> acceptors, HashSet<Item> installed)
        {
            if (item == null || acceptors == null)
            {
                return;
            }

            try
            {
                if (item is CompoundItem compound)
                {
                    foreach (var slot in compound.AllSlots)
                    {
                        acceptors.Add(slot);
                        if (installed != null && slot.ContainedItem != null)
                        {
                            installed.Add(slot.ContainedItem);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Hover] Collecting slots failed: {e}");
            }

            try
            {
                if (item is IAmmoContainer ammo && ammo.Cartridges != null)
                {
                    acceptors.Add(ammo.Cartridges);
                }
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[Hover] Collecting ammo acceptors failed: {e}");
            }
        }

        // ItemViews are split across two separate UI roots: CommonUI (raid/stash screens)
        // and MenuUI (the trader's buy/sell screen), so both must be searched.
        private static ItemView[] GetAllItemViews()
        {
            var views = new List<ItemView>();

            Component commonUi = null;
            try
            {
                commonUi = Singleton<CommonUI>.Instance;
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverScan] CommonUI lookup failed: {e}");
            }

            int commonCount = 0;
            if (commonUi != null)
            {
                int before = views.Count;
                AddItemViews(commonUi, views);
                commonCount = views.Count - before;
            }

            Component menuUi = null;
            try
            {
                menuUi = Singleton<MenuUI>.Instance;
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverScan] MenuUI lookup failed: {e}");
            }

            int menuCount = 0;
            if (menuUi != null)
            {
                int before = views.Count;
                AddItemViews(menuUi, views);
                menuCount = views.Count - before;
            }

            int rootCount = views.Count;
            int globalCount = 0;
            try
            {
                var global = UnityEngine.Object.FindObjectsByType<ItemView>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                globalCount = global != null ? global.Length : 0;
                if (global != null && globalCount > rootCount)
                {
                    views.Clear();
                    for (int i = 0; i < global.Length; i++)
                    {
                        views.Add(global[i]);
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverScan] FindObjectsByType failed: {e}");
            }

            int registeredCount = -1;
            try
            {
                var registered = ItemUiContext.Instance?._registeredViews;
                if (registered != null)
                {
                    registeredCount = registered.Count;
                }
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverScan] Reading ItemUiContext._registeredViews failed: {e}");
            }

            Plugin.LOG?.LogDebug($"[HoverScan] CommonUI={(commonUi != null ? commonCount : -1)}, MenuUI={(menuUi != null ? menuCount : -1)}, roots={rootCount}, global={globalCount}, registeredContexts={registeredCount}, using={views.Count}");
            return views.ToArray();
        }

        private static void AddItemViews(Component root, List<ItemView> views)
        {
            if (root == null || views == null)
            {
                return;
            }

            try
            {
                var found = root.GetComponentsInChildren<ItemView>(false);
                if (found == null)
                {
                    return;
                }

                for (int i = 0; i < found.Length; i++)
                {
                    if (found[i] != null)
                    {
                        views.Add(found[i]);
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.LOG?.LogDebug($"[HoverScan] Gathering ItemViews failed: {e}");
            }
        }

        private bool FitsAny(List<InvContainer> acceptors, Item item)
        {
            if (acceptors == null || item == null)
            {
                return false;
            }

            foreach (var acceptor in acceptors)
            {
                try
                {
                    if (acceptor != null && acceptor.CheckCompatibility(item))
                    {
                        return true;
                    }
                }
                catch (Exception e)
                {
                    // A container that throws is skipped, but log it once per run so a
                    // game update that breaks CheckCompatibility is visible.
                    if (!_loggedCompatibilityError)
                    {
                        _loggedCompatibilityError = true;
                        Plugin.LOG?.LogWarning($"CheckCompatibility threw for {item}; skipping (further occurrences suppressed): {e}");
                    }
                }
            }

            return false;
        }

        private void ClearHighlight()
        {
            _sessionApplied = false;
            _sessionViews = null;
            _loggedColorEnforcement = false;

            if (_forwardContext != null)
            {
                try
                {
                    ItemUiContext.Instance?.UnregisterView(_forwardContext);
                }
                catch (Exception e)
                {
                    Plugin.LOG?.LogError($"Failed to clear hover highlight: {e}");
                }

                _forwardContext = null;
            }

            ClearReverseTints();
            CellBorderOverlay.Clear();
        }

        private void ClearReverseTints()
        {
            foreach (var view in _reverseTinted)
            {
                try
                {
                    if (view != null)
                    {
                        ViewFields.ClearHighlight(view);
                    }
                }
                catch (Exception e)
                {
                    Plugin.LOG?.LogDebug($"[Hover] Clear tint failed: {e}");
                }
            }

            _reverseTinted.Clear();
        }
    }
}
