using System;
using System.Collections.Generic;
using UnityEngine;

namespace RB8
{
    // Levels place 4 player spawn points, so players 5-8 share them and start on top of players 1-4.
    // For each level pick up to 4 extra spots on open, flat ground that can be seen from a spawn point and are as far
    // as possible from every other spawn, then move players 5-8 there right after they appear.
    public static class Spawn8
    {
        // per player: the body we last saw and when it appeared
        class Body { public IntPtr Ptr; public float Born; public bool Done; public int Tries; public float Check = -1; public Vector3 Target; }

        static readonly Dictionary<int, Body> bodies = new Dictionary<int, Body>();
        static readonly Dictionary<int, Vector3> assigned = new Dictionary<int, Vector3>();
        static List<Vector3> extras;
        static IntPtr levelKey;
        static float nextScan;

        static Transform Torso(int n, out GameObject root)
        {
            root = GameObject.Find("Server/Spawned Objects/Player_" + n + "/RagdollController [Server]");
            return root != null ? root.transform.Find("Torso") : null;
        }

        // A body that appears within 2 m of another player (a shared spawn point) is moved to an extra spot of
        // this level once it has settled; checked again a moment later in case the spawn sequence put it back.
        public static void Frame()
        {
            if (Time.time < nextScan) return;
            nextScan = Time.time + 0.1f;
            if (Jail8.OnWinScreen) return;   // the win screen has its own placement (podium + cell)
            var torsos = new Dictionary<int, Transform>();
            var roots = new Dictionary<int, GameObject>();
            for (int n = 0; n < 10; n++)
            {
                var t = Torso(n, out var r);
                if (t == null) { bodies.Remove(n); continue; }
                torsos[n] = t; roots[n] = r;
                if (!bodies.TryGetValue(n, out var b) || b.Ptr != r.Pointer) bodies[n] = new Body { Ptr = r.Pointer, Born = Time.time };
            }
            if (torsos.Count <= 4) return;
            foreach (var kv in torsos)
            {
                int n = kv.Key; var b = bodies[n];
                if (b.Done) continue;
                var pos = kv.Value.position;
                if (b.Check > 0)
                {
                    if (Time.time < b.Check) continue;
                    var off = pos - b.Target; off.y = 0;
                    if (off.magnitude < 2f) { b.Done = true; Plugin.L.LogInfo("spawn8: player " + n + " placed at " + b.Target); continue; }
                    b.Check = -1;
                    if (++b.Tries >= 4) { b.Done = true; continue; }
                }
                if (Time.time - b.Born < 0.8f) continue;
                if (Time.time - b.Born > 15f) { b.Done = true; continue; }   // only right after spawning
                // crowded? only the later-numbered of two overlapping players moves
                bool crowded = false;
                foreach (var o in torsos)
                {
                    if (o.Key == n) continue;
                    var d = o.Value.position - pos; d.y = 0;
                    if (d.magnitude < 2f && o.Key < n) { crowded = true; break; }
                }
                if (!crowded) { if (Time.time - b.Born > 3f) b.Done = true; continue; }
                var to = Spot(n);
                if (to == null) { b.Done = true; continue; }
                var g = Ground(pos + Vector3.up, 4f);
                float lift = g != null ? pos.y - g.Value.y : 1.4f;
                var delta = new Vector3(to.Value.x - pos.x, to.Value.y + lift - pos.y, to.Value.z - pos.z);
                foreach (var rb in roots[n].GetComponentsInChildren<Rigidbody>()) { rb.position += delta; rb.velocity = Vector3.zero; }
                b.Target = to.Value; b.Check = Time.time + 1.2f;
            }
        }

        // the extra spot for player n on the current level
        static Vector3? Spot(int n)
        {
            var gc = UnityEngine.Object.FindObjectOfType<GameController_Server>();
            var pts = gc?.levelInfo?.PlayerSpawnPoints;
            if (pts == null || pts.Count == 0) return null;
            if (pts.Pointer != levelKey) { levelKey = pts.Pointer; extras = null; assigned.Clear(); }
            if (extras == null) extras = Compute(pts);
            if (assigned.TryGetValue(n, out var v)) return v;
            foreach (var e in extras)
            {
                bool used = false;
                foreach (var u in assigned.Values) if ((u - e).sqrMagnitude < 0.01f) { used = true; break; }
                if (!used) { assigned[n] = e; return e; }
            }
            return null;
        }

        static bool Static(Collider c) => c != null && !c.isTrigger && (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic);

        static Vector3? Ground(Vector3 from, float depth)
        {
            var hits = Physics.RaycastAll(from, Vector3.down, depth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            RaycastHit? best = null;
            foreach (var h in hits) if (Static(h.collider) && (best == null || h.distance < best.Value.distance)) best = h;
            if (best == null || best.Value.normal.y < 0.75f) return null;
            return best.Value.point;
        }

        static bool Blocked(Vector3 a, Vector3 b)
        {
            var d = b - a;
            foreach (var h in Physics.RaycastAll(a, d.normalized, d.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (Static(h.collider)) return true;
            return false;
        }

        static List<Vector3> Compute(Il2CppSystem.Collections.Generic.List<SpawnPoint> pts)
        {
            var res = new List<Vector3>();
            var spawns = new List<Vector3>();
            for (int i = 0; i < pts.Count; i++)
            {
                var sp = pts[i];
                if (sp == null || sp.AfterLifeSpawnPoint) continue;
                var g = Ground(sp.transform.position + Vector3.up, 4f);
                if (g != null) spawns.Add(g.Value);
            }
            if (spawns.Count == 0) return res;
            var c = Vector3.zero; float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var s in spawns) { c += s; minY = Math.Min(minY, s.y); maxY = Math.Max(maxY, s.y); }
            c /= spawns.Count;

            var cands = new List<Vector3>();
            for (int i = 0; i < spawns.Count; i++)
                for (int j = i + 1; j < spawns.Count; j++) cands.Add((spawns[i] + spawns[j]) * 0.5f);
            foreach (var s in spawns)
            {
                var dir = c - s; dir.y = 0;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
                dir.Normalize();
                foreach (var ang in new[] { 0f, -35f, 35f, -70f, 70f, -110f, 110f })
                    foreach (var r in new[] { 3f, 4.5f, 6f, 8f })
                        cands.Add(s + Quaternion.Euler(0, ang, 0) * dir * r);
            }

            // keep only open, flat ground in the spawns' height band that a spawn point can see
            var ok = new List<Vector3>();
            foreach (var cand in cands)
            {
                var g = Ground(new Vector3(cand.x, maxY + 6f, cand.z), maxY - minY + 9f);
                if (g == null) continue;
                var p = g.Value;
                if (p.y < minY - 1.5f || p.y > maxY + 1.5f) continue;
                bool flat = true;
                foreach (var o in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    var q = Ground(p + o * 1.2f + Vector3.up * 2f, 3.5f);
                    if (q == null || Math.Abs(q.Value.y - p.y) > 0.5f) { flat = false; break; }
                }
                if (!flat) continue;
                if (Physics.CheckSphere(p + Vector3.up * 1.2f, 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Blocked(p + Vector3.up * 3f, p + Vector3.up * 0.6f)) continue;
                Vector3 near = spawns[0]; float nd = float.MaxValue;
                foreach (var s in spawns) { var d = (s - p).sqrMagnitude; if (d < nd) { nd = d; near = s; } }
                if (Blocked(near + Vector3.up * 1.2f, p + Vector3.up * 1.2f)) continue;
                ok.Add(p);
            }

            // greedily take the spots farthest from every spawn and from each other
            var taken = new List<Vector3>(spawns);
            for (int k = 0; k < 4; k++)
            {
                float bestD = -1; Vector3 best = default;
                foreach (var p in ok)
                {
                    float m = float.MaxValue;
                    foreach (var t in taken) m = Math.Min(m, Vector3.Distance(p, t));
                    if (m > bestD) { bestD = m; best = p; }
                }
                if (bestD < 2.5f) break;
                res.Add(best); taken.Add(best);
            }
            Plugin.L.LogInfo("extra spawn spots: " + res.Count + " (" + ok.Count + " usable of " + cands.Count + ")");
            return res;
        }
    }
}
