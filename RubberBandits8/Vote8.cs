using System;
using System.Collections.Generic;
using UnityEngine;

namespace RB8
{
    // The next-game vote screen has 4 player boxes (each with its own pawn) on both the server and the client side.
    // Add boxes 5-8 on both sides; the clones are not registered with the netcode, so the client boxes 5-8 copy
    // their state from the matching server boxes every frame (local play runs server and client in one process).
    public static class Vote8
    {
        const int N = 8;
        static SessionSelector_Server server;
        static VotingPanelPlayerHandler client;

        static bool InScene(Component c) => c != null && c.gameObject.scene.name != null;

        public static void Tick()
        {
            foreach (var ss in Resources.FindObjectsOfTypeAll<SessionSelector_Server>())
            {
                if (!InScene(ss) || !ss.gameObject.activeInHierarchy) continue;   // only once the vote is up: all players have joined
                var vp = ss.votingPlayers;
                if (vp == null || vp.Count == 0) continue;
                server = ss;
                if (vp.Count >= N) continue;
                var src = vp[vp.Count - 1];
                for (int i = vp.Count; i < N; i++)
                {
                    var go = UnityEngine.Object.Instantiate(src.gameObject, src.transform.parent, false);
                    go.name = "PFB_VotingPanelPlayer (" + i + ")";
                    var p = go.GetComponent<VotingPanelPlayer_Server>();
                    p.index = i;
                    vp.Add(p);
                }
                Plugin.L.LogInfo("vote screen (server): " + vp.Count + " player boxes");
            }
            foreach (var h in Resources.FindObjectsOfTypeAll<VotingPanelPlayerHandler>())
            {
                if (!InScene(h) || !h.gameObject.activeInHierarchy) continue;
                var old = h.players;
                if (old == null || old.Length == 0) continue;
                client = h;
                if (old.Length >= N) continue;
                var src = old[old.Length - 1];
                var arr = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<VotingPanelPlayer>(N);
                for (int i = 0; i < N; i++)
                {
                    if (i < old.Length) { arr[i] = old[i]; continue; }
                    var go = UnityEngine.Object.Instantiate(src.gameObject, src.transform.parent, false);
                    go.name = "PFB_VotingPanelPlayer (" + i + ")";
                    var p = go.GetComponent<VotingPanelPlayer_Client>().Cast<VotingPanelPlayer>();
                    p.index = i;
                    arr[i] = p;
                }
                h.players = arr;
                Plugin.L.LogInfo("vote screen (client): " + arr.Length + " player boxes");
            }
        }

        static readonly Dictionary<int, PlayerInfo_Client> clientInfos = new Dictionary<int, PlayerInfo_Client>();
        static float nextInfoScan;

        static PlayerInfo_Client ClientInfo(PlayerInfo s)
        {
            if (s == null) return null;
            if (Time.unscaledTime > nextInfoScan || !clientInfos.ContainsKey(s.playerNum))
            {
                nextInfoScan = Time.unscaledTime + 1f;
                clientInfos.Clear();
                foreach (var c in UnityEngine.Object.FindObjectsOfType<PlayerInfo_Client>()) if (c != null) clientInfos[c.playerNum] = c;
            }
            return clientInfos.TryGetValue(s.playerNum, out var r) ? r : null;
        }

        static SessionSelector_Client clientSelector;
        static Vector3? rowHome;

        // each game tile shows a row of 4 small pawns (one slot per player): give it 8
        static void ExtendTiles()
        {
            if (clientSelector == null && client != null && client.players != null && client.players.Length > 0)
                clientSelector = client.players[0]?.TryCast<VotingPanelPlayer_Client>()?.sessionSelector;
            var items = clientSelector?.categoryItems;
            if (items == null) return;
            for (int t = 0; t < items.Count; t++)
            {
                var tile = items[t];
                if (tile == null || tile.VotingPawns == null || tile.VotingPawns.Length == 0 || tile.VotingPawns.Length >= N) continue;
                var old = tile.VotingPawns;
                var src = old[old.Length - 1];
                var arr = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<GameObject>(N);
                for (int i = 0; i < N; i++)
                {
                    if (i < old.Length) { arr[i] = old[i]; continue; }
                    var go = UnityEngine.Object.Instantiate(src, src.transform.parent, false);
                    go.name = "PFB_VotingPawn 0" + (i + 1);
                    go.SetActive(false);
                    arr[i] = go;
                }
                tile.VotingPawns = arr;
                var row = src.transform.parent;
                var h = row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>();
                if (h != null) h.spacing = 2;
                row.localScale = new Vector3(0.7f, 0.7f, 1f);
            }
        }

        public static void Frame()
        {
            if (server == null || client == null) return;
            ExtendTiles();
            var vp = server.votingPlayers; var cp = client.players;
            if (vp == null || cp == null || vp.Count < N || cp.Length < N) return;
            // bottom row: 8 boxes do not fit at full size
            int shown = 0;
            for (int i = 0; i < N; i++) if (cp[i] != null && cp[i].gameObject.activeSelf) shown++;
            var row = client.transform;
            if (rowHome == null) rowHome = row.localPosition;
            float k = shown > 4 ? 0.58f : 1f;
            if (Math.Abs(row.localScale.x - k) > 0.001f) row.localScale = new Vector3(k, k, 1f);
            if (shown > 4)
            {
                // the row grows to the right: centre the visible boxes on the screen
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = 0; i < N; i++)
                    if (cp[i] != null && cp[i].gameObject.activeSelf) { var x = cp[i].transform.position.x; lo = Math.Min(lo, x); hi = Math.Max(hi, x); }
                float shift = Screen.width * 0.5f - (lo + hi) * 0.5f;
                if (Math.Abs(shift) > 1f) row.position += new Vector3(shift, 0, 0);
            }
            else if (row.localPosition != rowHome.Value) row.localPosition = rowHome.Value;
            for (int i = 4; i < N; i++)
            {
                var s = vp[i]; var c = cp[i];
                if (s == null || c == null) continue;
                bool on = s.gameObject.activeSelf;
                if (c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
                if (!on) continue;
                var info = ClientInfo(s.playerInfo);
                if (c.playerInfo?.Pointer != info?.Pointer) c.playerInfo = info;
                c.oldPlayerInfo = ClientInfo(s.oldPlayerInfo);
                c.index = s.index;
                c.vote = s.vote;
                c.selected = s.selected;
                c.Owned = s.Owned;
                c.curSelectionIndex = s.curSelectionIndex;
                c.shake = s.shake;
            }
        }
    }
}
