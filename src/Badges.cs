using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Pack = MaterialCompactorHelper;

namespace BetterJunkerQoL;

// Anchor to the unrotated item layer so the number stays upright when the item turns.
[HarmonyPatch]
internal static class Badges
{
    private static readonly Dictionary<GameItemElement, Badge> active = new();

    // The game validates an item whenever its compacted count changes.
    [HarmonyPostfix, HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.ValidateSelect))]
    private static void Refresh(GameItemElement __instance)
    {
        if (__instance.isDebugMenu || __instance.modifiedState == null || Pack.KindOfCompacted(__instance) == null)
            return;
        if (!ModEntry.ShowCounts.Value)
        {
            active[__instance] = null;
            return;
        }
        if (!active.TryGetValue(__instance, out var badge) || badge == null)
            active[__instance] = badge = new Badge(__instance.middle);
        badge.Show(__instance);
    }

    // During a drag the original item is hidden until dropped or cancelled.
    [HarmonyPostfix, HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.ToggleBackground))]
    private static void Visibility(GameItemElement __instance, bool enabled)
    {
        if (active.TryGetValue(__instance, out var badge)) badge?.SetActive(enabled);
    }

    // Destroying the item also destroys its child nodes.
    [HarmonyPrefix, HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.Destroy))]
    private static void Forget(GameItemElement __instance) => active.Remove(__instance);

    // Keep track of packs while counts are off so Apply can redraw existing items immediately.
    internal static void SetVisible(bool visible)
    {
        foreach (var item in new List<GameItemElement>(active.Keys))
        {
            if (item.IsDestroyed()) active.Remove(item);
            else if (visible) Refresh(item);
            else
            {
                active[item]?.Remove();
                active[item] = null;
            }
        }
    }

    internal static void Clear()
    {
        SetVisible(false);
        active.Clear();
    }

    // Use the game's own text prefab and a one-pixel frame. No part intercepts mouse events.
    private sealed class Badge
    {
        private static readonly Color32 Ink = new(26, 11, 12, 255);
        private readonly TreeNodeRender Root;
        private readonly TreeNodeRender fill;
        private readonly TextMeshProUGUI label;

        internal void Remove()
        {
            if (Root != null) Object.Destroy(Root.gameObject);
        }

        internal Badge(TreeNodeRender parent)
        {
            Root = Square(parent, 0, Ink);
            Root.gameObject.name = "Better Junker QoL count";
            fill = Square(Root, 1, Color.white);
            var text = TreeNodeRender.InstantiateText().SetParent(fill);
            Inset(text.rectTransform, 0);
            label = text.text;
            label.raycastTarget = false;
            label.color = Ink;
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Normal;
            label.enableAutoSizing = false;
            label.enableWordWrapping = false;
            label.margin = Vector4.zero;
            label.enabled = true;
        }

        internal void SetActive(bool visible) => Root.gameObject.SetActive(visible);

        internal void Show(GameItemElement item)
        {
            int count = Pack.GetCount(item);
            float side = UISettings.current.gridSize + 2;
            var rect = Root.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(side, side);
            rect.SetAsLastSibling();
            fill.image.color = count == Pack.MAX_STACK
                ? new Color32(68, 220, 158, 255) : new Color32(166, 165, 170, 255);
            label.fontSize = Mathf.Floor(side * 0.7f);
            label.text = count.ToString();
            SetActive(item.background.image.enabled);
        }

        private static TreeNodeRender Square(TreeNodeRender parent, float inset, Color color)
        {
            var node = TreeNodeRender.Instantiate().SetParent(parent);
            Inset(node.rectTransform, inset);
            node.image.sprite = null;
            node.image.raycastTarget = false;
            node.image.color = color;
            node.image.enabled = true;
            return node;
        }

        private static void Inset(RectTransform rect, float pixels)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.one * pixels;
            rect.offsetMax = -rect.offsetMin;
        }
    }
}
