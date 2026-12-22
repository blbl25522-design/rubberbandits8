using System;
using System.Linq;
using UnityEngine;

namespace RB8
{
    // The points screen keeps per-placement rewards and per-player round scores sized for 4 players.
    public static class Points8
    {
        static readonly int[] Points = { 7, 5, 4, 3, 2, 1, 0, 0 };   // 8-player scale: only the last two places earn nothing
        static readonly int[] Loot = { 50, 40, 30, 20, 20, 20, 20, 20 };
        const int N = 8;
        static int[] Vanilla;   // the game's own placement points (7/4/2/0), padded with 0

        static int Players()
        {
            try { var gc = UnityEngine.Object.FindObjectOfType<GameController_Server>(); return gc?.controlledPlayers?.Count ?? 0; }
            catch { return 0; }
        }

        public static void Tick()
        {
            var all = UnityEngine.Object.FindObjectsOfType<PointsScreenController_Server>();
            if (all == null) return;
            foreach (var p in all)
            {
                if (p == null) continue;
                if (p.placementPoints == null || p.placementPoints.Length < N)
                {
                    if (p.placementPoints != null && Vanilla == null) Vanilla = Grow(p.placementPoints, new int[N]).ToArray();
                    p.placementPoints = Grow(p.placementPoints, Points);
                }
                // with 5+ players use the 8-place scale; with 4 or fewer keep the game's own values
                var want = Players() > 4 || Vanilla == null ? Points : Vanilla;
                for (int i = 0; i < N; i++) if (p.placementPoints[i] != want[i]) p.placementPoints[i] = want[i];
                if (p.placementLoot == null || p.placementLoot.Length < N) p.placementLoot = Grow(p.placementLoot, Loot);
                Pad(p.roundScores); Pad(p.roundLoot);
            }
            foreach (var c in Resources.FindObjectsOfTypeAll<PointsScreenController_Client>())
            {
                if (c == null || c.allPointsScreenPlayers == null || c.allPointsScreenPlayers.Length == 0) continue;
                if (c.allPointsScreenPlayers.Length < N) ExtendClient(c);
                else if (c.allPointsScreenPlayers[0] != null && c.allPointsScreenPlayers[0].gameObject.activeInHierarchy) { live = c; Follow(c); }
            }
        }

        static PointsScreenController_Client live;
        // called every frame by the plugin behaviour while the points screen is up
        public static void Frame() { try { if (live != null && live.allPointsScreenPlayers[0].gameObject.activeInHierarchy) Follow(live); else live = null; } catch { live = null; } }

        // the score panel's animation drives "Player Bar" width only for rows 1-4 (clip paths): mirror it on rows 5-8,
        // the score number is anchored to that bar's right edge
        static void Follow(PointsScreenController_Client c)
        {
            var a = c.allPointsScreenPlayers;
            var src = a[0]?.playerBar;
            if (src == null) return;
            for (int i = 4; i < a.Length; i++)
            {
                var b = a[i]?.playerBar;
                if (b != null && b.sizeDelta.x != src.sizeDelta.x) b.sizeDelta = new Vector2(src.sizeDelta.x, b.sizeDelta.y);
                var t0 = a[0].pointsTMP; var t = a[i].pointsTMP;
                if (t0 != null && t != null)
                {
                    t.rectTransform.anchoredPosition = t0.rectTransform.anchoredPosition;
                    t.transform.localScale = t0.transform.localScale;
                }
            }
        }

        static void ExtendClient(PointsScreenController_Client c)
        {
            var old = c.allPointsScreenPlayers;
            var src = old[old.Length - 1];
            var arr = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<PointsScreenPlayer>(N);
            for (int i = 0; i < N; i++)
            {
                if (i < old.Length) { arr[i] = old[i]; continue; }
                var go = UnityEngine.Object.Instantiate(src.gameObject, src.transform.parent, false);
                go.name = "PlayerScoreHolder" + (i + 1);
                arr[i] = go.GetComponent<PointsScreenPlayer>();
            }
            // rows read their base bar width when first enabled; the source row may be collapsed to 0 at clone time
            float w = 0;
            for (int i = 0; i < old.Length; i++) if (old[i] != null && old[i].playerBar != null) w = Math.Max(w, old[i].playerBar.sizeDelta.x);
            if (w <= 0) w = 200;
            for (int i = old.Length; i < N; i++)
                if (arr[i] != null && arr[i].playerBar != null) arr[i].playerBar.sizeDelta = new Vector2(w, arr[i].playerBar.sizeDelta.y);
            for (int i = 0; i < N; i++) PadPlacements(arr[i]);
            c.allPointsScreenPlayers = arr;
            var par = src.transform.parent.Cast<RectTransform>();
            var sb = new System.Text.StringBuilder("points screen rows 4 -> 8; parent comps:");
            foreach (var comp in par.GetComponents<Component>()) sb.Append(" " + comp.GetIl2CppType().Name);
            sb.Append($" parentRect={par.rect} rowRect={src.transform.Cast<RectTransform>().rect} rowScale={src.transform.localScale}");
            var v = par.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            if (v != null) sb.Append($" spacing={v.spacing} pad={v.padding.top}/{v.padding.bottom} ctrlH={v.childControlHeight} forceH={v.childForceExpandHeight} align={v.childAlignment}");
            Plugin.L.LogInfo(sb.ToString());
            if (v != null)
            {
                // 8 rows: 8*100 + 7*40 = 1080 units shown at 0.72, moved up to start under the title
                v.spacing = 40;
                par.localScale = new Vector3(0.72f, 0.72f, 1f);
                par.anchoredPosition += new Vector2(0, 140);
            }
        }

        static void PadPlacements(PointsScreenPlayer p)
        {
            if (p == null) return;
            if (p.placementStrings != null && p.placementStrings.Count > 0) while (p.placementStrings.Count < N) p.placementStrings.Add(p.placementStrings[p.placementStrings.Count - 1]);
            if (p.placementObjects != null && p.placementObjects.Count > 0) while (p.placementObjects.Count < N) p.placementObjects.Add(p.placementObjects[p.placementObjects.Count - 1]);
            if (p.placementScales != null && p.placementScales.Count > 0) while (p.placementScales.Count < N) p.placementScales.Add(p.placementScales[p.placementScales.Count - 1]);
        }

        static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int> Grow(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int> old, int[] def)
        {
            var a = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int>(N);
            for (int i = 0; i < N; i++) a[i] = old != null && i < old.Length ? old[i] : def[i];
            return a;
        }

        static void Pad(Il2CppSystem.Collections.Generic.List<int> l)
        {
            if (l == null) return;
            while (l.Count < N) l.Add(0);
        }
    }
}
