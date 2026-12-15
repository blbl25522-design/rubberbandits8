using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.UI;

namespace RB8
{
    // The players panel (top bar) has 4 holders in a HorizontalLayoutGroup and indexes
    // topBarPlayers[playerNum]. Add holders 5-8 as a second row right under the first.
    public static class TopBar8
    {
        public const string RowName = "RB8 PlayersRow2";

        public static void Tick()
        {
            foreach (var tb in Resources.FindObjectsOfTypeAll<TopBarController>())
            {
                if (tb == null || !tb.gameObject.scene.IsValid()) continue;
                var arr = tb.topBarPlayers;
                if (arr == null || arr.Length == 0 || arr.Length >= Plugin.Pads) continue;
                try { Extend(tb, arr); }
                catch (Exception e) { Plugin.L.LogError("top bar: " + e); }
            }
        }

        static void Extend(TopBarController tb, Il2CppReferenceArray<TopBarPlayer> arr)
        {
            var panel = tb.transform.Cast<RectTransform>();
            var first = arr[0];
            var holderRt = first.transform.Cast<RectTransform>();
            // holders stretch over the whole panel; the visible card is first.playerHolder
            var card = first.playerHolder != null ? first.playerHolder.GetComponent<RectTransform>() : null;
            float h = card != null ? card.rect.height * card.localScale.y : 0f;
            if (h <= 1f) h = 90f;
            h += 6f;

            var row = new GameObject(RowName);
            var rt = row.AddComponent<RectTransform>();
            rt.SetParent(panel, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = panel.pivot;
            rt.offsetMin = new Vector2(0, -h);
            rt.offsetMax = new Vector2(0, -h);
            var ignore = row.AddComponent<LayoutElement>();
            ignore.ignoreLayout = true;

            var src = tb.GetComponent<HorizontalLayoutGroup>();
            var hl = row.AddComponent<HorizontalLayoutGroup>();
            if (src != null)
            {
                hl.padding = new RectOffset(src.padding.left, src.padding.right, src.padding.top, src.padding.bottom);
                hl.spacing = src.spacing;
                hl.childAlignment = src.childAlignment;
                hl.childControlWidth = src.childControlWidth;
                hl.childControlHeight = src.childControlHeight;
                hl.childForceExpandWidth = src.childForceExpandWidth;
                hl.childForceExpandHeight = src.childForceExpandHeight;
                hl.childScaleWidth = src.childScaleWidth;
                hl.childScaleHeight = src.childScaleHeight;
            }

            var bigger = new Il2CppReferenceArray<TopBarPlayer>(Plugin.Pads);
            for (int i = 0; i < arr.Length; i++) bigger[i] = arr[i];
            for (int i = arr.Length; i < Plugin.Pads; i++)
            {
                var go = UnityEngine.Object.Instantiate(first.gameObject, rt, false);
                go.name = "PlayerHolder" + (i + 1);
                var p = go.GetComponent<TopBarPlayer>();
                p.playerInfo = null;
                bigger[i] = p;
            }
            tb.topBarPlayers = bigger;
            Plugin.L.LogInfo($"top bar: {arr.Length} -> {Plugin.Pads} holders (panel {panel.rect.width}x{panel.rect.height}, holder {holderRt.rect.width}x{h})");
        }
    }
}
