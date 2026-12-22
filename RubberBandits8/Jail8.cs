using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RB8
{
    // The win screen has a podium for places 1-4. Players 5-8 (the ones left without a podium spot) are put in a
    // cell behind the podium, and count as having walked off already so they do not hold up "walk left to continue".
    public static class Jail8
    {
        static readonly HashSet<int> jailed = new HashSet<int>();
        static readonly Dictionary<int, float> seen = new Dictionary<int, float>();
        static IntPtr levelKey;
        static GameObject cell;
        static Vector3 floor;          // centre of the cell floor's top surface
        static Vector3 right;          // along the cell's width
        static float nextScan, nextLevelCheck;
        static bool onWin;

        public const float Width = 4.6f, Depth = 1.7f, Height = 2.5f;

        public static bool OnWinScreen
        {
            get
            {
                if (Time.time >= nextLevelCheck)
                {
                    nextLevelCheck = Time.time + 0.5f;
                    try { var gc = UnityEngine.Object.FindObjectOfType<GameController_Server>(); onWin = gc != null && gc.levelInfo != null && gc.levelInfo.isWinScreen; }
                    catch { onWin = false; }
                }
                return onWin;
            }
        }

        // called by the spawn hook when a player gets no spawn point of their own
        public static void Overflow(GameController gc, PlayerInfo p)
        {
            try
            {
                var li = gc?.levelInfo;
                if (li == null || p == null || !li.isWinScreen) return;
                if (li.Pointer != levelKey) Reset(li.Pointer);
                onWin = true; nextLevelCheck = Time.time + 0.5f;
                if (jailed.Add(p.playerNum)) Plugin.L.LogInfo("win screen: player " + (p.playerNum + 1) + " goes to the cell");
            }
            catch (Exception e) { Plugin.L.LogError("jail8: " + e.Message); }
        }

        static void Reset(IntPtr key)
        {
            levelKey = key; jailed.Clear(); seen.Clear();
            if (cell != null) UnityEngine.Object.Destroy(cell);
            cell = null;
        }

        public static void Frame()
        {
            if (Time.time < nextScan) return;
            nextScan = Time.time + 0.1f;
            if (!OnWinScreen)
            {
                if (cell != null || jailed.Count > 0)
                {
                    IntPtr now = IntPtr.Zero;
                    try { var gc = UnityEngine.Object.FindObjectOfType<GameController_Server>(); if (gc?.levelInfo != null) now = gc.levelInfo.Pointer; } catch { }
                    if (now != levelKey) Reset(IntPtr.Zero);   // left the win screen (not just a stale check)
                }
                return;
            }
            if (jailed.Count == 0) return;
            if (cell == null) Build(DefaultFloor());
            if (cell == null) return;

            StartVotingTrigger trig = null;
            foreach (var t in UnityEngine.Object.FindObjectsOfType<StartVotingTrigger>()) { trig = t; break; }
            int slot = 0;
            foreach (int n in jailed)
            {
                int my = slot++;
                var root = GameObject.Find("Server/Spawned Objects/Player_" + n + "/RagdollController [Server]");
                var torso = root != null ? root.transform.Find("Torso") : null;
                if (torso == null) { seen.Remove(n); continue; }
                if (!seen.ContainsKey(n)) seen[n] = Time.time;
                if (Time.time - seen[n] < 0.5f) continue;
                if (!Inside(torso.position))
                {
                    float x = (my + 0.5f) / Math.Max(4, jailed.Count) - 0.5f;
                    var to = floor + right * (x * (Width - 0.6f)) + Vector3.up * 1.3f;
                    var delta = to - torso.position;
                    foreach (var rb in root.GetComponentsInChildren<Rigidbody>()) { rb.position += delta; rb.velocity = Vector3.zero; }
                }
            }
            // the game starts voting once every player stood in the exit area; jailed players cannot get there,
            // so start it once everyone outside the cell is in. (Adding them to the list would also speed up the timer.)
            if (trig != null && trig.startedTimer && !trig.startedVoting && trig.playersInTrigger != null && trig.gameController != null)
            {
                var all = trig.gameController.controlledPlayers;
                int free = 0, inside = 0;
                for (int i = 0; i < all.Count; i++)
                {
                    var p = all[i];
                    if (p == null || jailed.Contains(p.playerNum)) continue;
                    free++;
                    if (trig.playersInTrigger.Contains(p)) inside++;
                }
                if (free > 0 && inside >= free) { Plugin.L.LogInfo("win screen: everyone outside the cell walked off"); trig.StartVoting(); }
            }
        }

        static bool Inside(Vector3 p)
        {
            var d = p - floor;
            return Math.Abs(Vector3.Dot(d, right)) < Width * 0.5f && d.y > -0.3f && d.y < Height + 0.3f &&
                   Math.Abs(Vector3.Dot(d, Vector3.Cross(right, Vector3.up))) < Depth * 0.5f;
        }

        // behind the podium, to the side of the winner, raised so places 2-4 do not hide it
        static Vector3 DefaultFloor()
        {
            var gc = UnityEngine.Object.FindObjectOfType<GameController_Server>();
            var pts = gc?.levelInfo?.PlayerSpawnPoints;
            Vector3 first = Vector3.zero; float low = float.MaxValue; bool found = false;
            if (pts != null)
                for (int i = 0; i < pts.Count; i++)
                {
                    var sp = pts[i];
                    if (sp == null || sp.AfterLifeSpawnPoint || !sp.gameObject.activeInHierarchy) continue;
                    var q = sp.transform.position;
                    if (!found || q.y > first.y) first = q;
                    low = Math.Min(low, q.y); found = true;
                }
            if (!found) return Vector3.zero;
            return new Vector3(first.x + Offset.x, low + Offset.y, first.z + Offset.z);
        }

        public static Vector3 Offset = new Vector3(5.6f, 1.6f, 7.5f);

        // dev/tuning: rebuild the cell with its floor at (x, y, z)
        public static void Place(float x, float y, float z) { if (cell != null) UnityEngine.Object.Destroy(cell); cell = null; Build(new Vector3(x, y, z)); }
        public static void Tune(float dx, float dy, float dz) { Offset = new Vector3(dx, dy, dz); if (cell != null) UnityEngine.Object.Destroy(cell); cell = null; Build(DefaultFloor()); }

        static void Build(Vector3 at)
        {
            try
            {
                if (at == Vector3.zero) at = DefaultFloor();
                if (at == Vector3.zero) return;
                floor = at;
                var cam = Camera.main;
                var fwd = cam != null ? cam.transform.forward : Vector3.forward; fwd.y = 0; fwd.Normalize();
                right = Vector3.Cross(Vector3.up, fwd).normalized;
                var back = fwd;

                cell = new GameObject("RB8 Cell");
                cell.transform.position = floor;
                cell.transform.rotation = Quaternion.LookRotation(back, Vector3.up);
                var gc = UnityEngine.Object.FindObjectOfType<GameController_Server>();
                if (gc?.levelInfo != null) SceneManager.MoveGameObjectToScene(cell, gc.levelInfo.gameObject.scene);

                var bars = Mat(new Color(0.16f, 0.16f, 0.18f));
                var stone = Mat(new Color(0.45f, 0.42f, 0.40f));
                var trim = Mat(new Color(0.75f, 0.12f, 0.12f));

                // floor and roof slabs (solid), invisible walls between them
                Box("Floor", new Vector3(0, -0.2f, 0), new Vector3(Width + 0.4f, 0.4f, Depth + 0.4f), stone, true);
                Box("Roof", new Vector3(0, Height + 0.15f, 0), new Vector3(Width + 0.4f, 0.3f, Depth + 0.4f), stone, true);
                Box("Roof Trim", new Vector3(0, Height + 0.36f, -(Depth + 0.4f) * 0.5f), new Vector3(Width + 0.5f, 0.14f, 0.1f), trim, false);
                Wall(new Vector3(0, Height * 0.5f, -Depth * 0.5f), new Vector3(Width, Height, 0.2f));
                Wall(new Vector3(0, Height * 0.5f, Depth * 0.5f), new Vector3(Width, Height, 0.2f));
                Wall(new Vector3(-Width * 0.5f, Height * 0.5f, 0), new Vector3(0.2f, Height, Depth));
                Wall(new Vector3(Width * 0.5f, Height * 0.5f, 0), new Vector3(0.2f, Height, Depth));

                // bars: front and sides, a solid back wall
                for (float x = -Width * 0.5f; x <= Width * 0.5f + 0.01f; x += 0.38f) Bar(new Vector3(x, Height * 0.5f, -Depth * 0.5f), bars);
                for (float z = -Depth * 0.5f + 0.38f; z < Depth * 0.5f; z += 0.38f) { Bar(new Vector3(-Width * 0.5f, Height * 0.5f, z), bars); Bar(new Vector3(Width * 0.5f, Height * 0.5f, z), bars); }
                Box("Back", new Vector3(0, Height * 0.5f, Depth * 0.5f), new Vector3(Width, Height, 0.12f), stone, false);
                Box("Cross Bar", new Vector3(0, Height * 0.62f, -Depth * 0.5f), new Vector3(Width, 0.08f, 0.1f), bars, false);
                // legs down to the ground
                foreach (var lx in new[] { -Width * 0.5f, Width * 0.5f })
                    foreach (var lz in new[] { -Depth * 0.5f, Depth * 0.5f })
                        Box("Leg", new Vector3(lx, -2.2f, lz), new Vector3(0.25f, 4f, 0.25f), bars, false);
                Plugin.L.LogInfo("win screen cell at " + floor);
            }
            catch (Exception e) { Plugin.L.LogError("jail8 build: " + e.Message); }
        }

        static void Bar(Vector3 local, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.name = "Bar";
            go.transform.SetParent(cell.transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = new Vector3(0.09f, Height * 0.5f, 0.09f);
            if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
        }

        static void Box(string name, Vector3 local, Vector3 size, Material m, bool solid)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            if (!solid) UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(cell.transform, false);
            go.transform.localPosition = local;
            go.transform.localScale = size;
            if (m != null) go.GetComponent<Renderer>().sharedMaterial = m;
        }

        static void Wall(Vector3 local, Vector3 size)
        {
            var go = new GameObject("Wall");
            go.transform.SetParent(cell.transform, false);
            go.transform.localPosition = local;
            go.AddComponent<BoxCollider>().size = size;
        }

        static Shader lit;
        static Material Mat(Color c)
        {
            if (lit == null)
                foreach (var n in new[] { "Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Universal Render Pipeline/Unlit", "Standard" })
                {
                    lit = Shader.Find(n);
                    if (lit != null) { Plugin.L.LogInfo("cell shader: " + n); break; }
                }
            if (lit == null) return null;
            var m = new Material(lit);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.35f);
            return m;
        }
    }
}
