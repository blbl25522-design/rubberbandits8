using System;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine.InputSystem;

namespace RB8
{
    // The prefab serializes 4-slot arrays; resize them before the game's Awake fills them.
    [HarmonyPatch(typeof(InputManager), nameof(InputManager.Awake))]
    static class InputManagerAwake
    {
        static void Prefix(InputManager __instance)
        {
            try
            {
                __instance.gamepads = new Il2CppReferenceArray<Gamepad>(Plugin.Slots);
                __instance.gamepadsBool = new Il2CppStructArray<bool>(Plugin.Slots);
                __instance.gamepadsString = new Il2CppStringArray(Plugin.Slots);
            }
            catch (Exception e) { Plugin.L.LogError("InputManager.Awake prefix: " + e); }
        }
    }

    [HarmonyPatch(typeof(InputSystemSingleton_Client), nameof(InputSystemSingleton_Client.Awake))]
    static class InputSingletonAwake
    {
        static void Prefix(InputSystemSingleton_Client __instance)
        {
            try
            {
                __instance.gamepads = new Il2CppReferenceArray<Gamepad>(Plugin.Slots);
                __instance.gamepadsBool = new Il2CppStructArray<bool>(Plugin.Slots);
            }
            catch (Exception e) { Plugin.L.LogError("InputSystemSingleton_Client.Awake prefix: " + e); }
        }
    }
}


namespace RB8
{
    // Steam's user module keeps one local user per slot: the Steam account plus 3 mock guests.
    // A 5th local player gets "Could not find user for controller index N" and never spawns.
    // Grow the slot array to 10 (controller indices 0..9); checked every half second.
    static class SteamUsersGrow
    {
        internal const int Want = 10;
        internal static void Tick()
        {
            try
            {
                var su = Flashbulb.Platform.Platform.usersModule?.TryCast<Flashbulb.Platform.Users.Steam.SteamUsers>();
                if (su != null) Grow(su);
            }
            catch (Exception e) { Plugin.L.LogError("SteamUsers tick: " + e.Message); }
        }

        internal static unsafe void Grow(Flashbulb.Platform.Users.Steam.SteamUsers su)
        {
            try
            {
                var old = su._mockUsers;
                if (old == null || old.Length >= Want) return;
                var arr = new Il2CppReferenceArray<Flashbulb.Platform.Users.Steam.SteamUsers.MockUser>(Want);
                long maxId = 0;
                for (int i = 0; i < old.Length; i++)
                {
                    arr[i] = old[i];
                    if (old[i] != null) maxId = Math.Max(maxId, *(long*)(old[i].Pointer + 0x10));
                }
                for (int i = old.Length; i < Want; i++)
                {
                    var m = new Flashbulb.Platform.Users.Steam.SteamUsers.MockUser();
                    var p = m.Pointer;
                    *(long*)(p + 0x10) = maxId + 1000 + i;  // unique mock user id
                    *(int*)(p + 0x18) = -1;                 // free slot (no controller)
                    *(byte*)(p + 0x1c) = 1;                 // mock (local guest) user
                    arr[i] = m;
                }
                su._mockUsers = arr;
                Plugin.L.LogInfo("local user slots " + old.Length + " -> " + Want);
            }
            catch (Exception e) { Plugin.L.LogError("SteamUsers grow: " + e); }
        }
    }
}

namespace RB8
{
    // Levels only place 4 player spawn points. When all are occupied the game's First() throws
    // and the 5th+ player never spawns. Fall back to sharing a point (round-robin by player number).
    [HarmonyPatch(typeof(SpawnController_Server), nameof(SpawnController_Server.FindAvailableSpawnpoint))]
    static class SpawnFallback
    {
        static bool Prefix(SpawnController_Server __instance, PlayerInfo __0, ref SpawnPoint __result)
        {
            try
            {
                var gc = __instance.GetComponent<GameController>();
                var pts = gc?.levelInfo?.PlayerSpawnPoints;
                if (pts == null || pts.Count == 0) return true;
                int usable = 0;
                bool any = HasActive(pts);
                for (int i = 0; i < pts.Count; i++)
                {
                    var sp = pts[i];
                    if (!Usable(sp, any)) continue;
                    usable++;
                    if (sp.Occupant == null || sp.Occupant.Pointer == __0?.Pointer) return true; // a free point exists: vanilla logic
                }
                if (usable == 0) return true;
                int n = __0 != null ? Math.Max(0, __0.playerNum) : 0, k = n % usable;
                for (int i = 0; i < pts.Count; i++)
                {
                    var sp = pts[i];
                    if (!Usable(sp, any)) continue;
                    if (k-- == 0) { __result = sp; Jail8.Overflow(gc, __0); return false; }
                }
            }
            catch (Exception e) { Plugin.L.LogError("spawn fallback: " + e.Message); }
            return true;
        }

        // levels keep the spawn points of other modes (e.g. the win screen's Endless/Arcade sets) as inactive objects
        static bool HasActive(Il2CppSystem.Collections.Generic.List<SpawnPoint> pts)
        {
            for (int i = 0; i < pts.Count; i++) { var sp = pts[i]; if (sp != null && !sp.AfterLifeSpawnPoint && sp.gameObject.activeInHierarchy) return true; }
            return false;
        }
        static bool Usable(SpawnPoint sp, bool activeOnly) => sp != null && !sp.AfterLifeSpawnPoint && (!activeOnly || sp.gameObject.activeInHierarchy);

        // vanilla throws (team spawn groups only exist for 4 teams) or returns null: pick a point by player number
        static Exception Finalizer(Exception __exception, SpawnController_Server __instance, PlayerInfo __0, ref SpawnPoint __result)
        {
            if (__exception != null || __result == null) { __result = null; Pick(__instance, __0, ref __result); }
            return __result != null ? null : __exception;
        }

        static void Pick(SpawnController_Server __instance, PlayerInfo __0, ref SpawnPoint __result)
        {
            try
            {
                var gc = __instance.GetComponent<GameController>();
                var pts = gc?.levelInfo?.PlayerSpawnPoints;
                if (pts == null) return;
                var usable = new System.Collections.Generic.List<SpawnPoint>();
                bool any = HasActive(pts);
                for (int i = 0; i < pts.Count; i++) { var sp = pts[i]; if (Usable(sp, any)) usable.Add(sp); }
                if (usable.Count == 0) return;
                int n = __0 != null ? Math.Max(0, __0.playerNum) : 0;
                foreach (var sp in usable) if (sp.Occupant == null) { __result = sp; return; }
                __result = usable[n % usable.Count];
                Jail8.Overflow(gc, __0);
            }
            catch (Exception e) { Plugin.L.LogError("spawn fallback (pick): " + e.Message); }
        }
    }
}

namespace RB8
{
    // The hideout has 4 wanted posters (one per player). With 5+ players its Update throws a
    // NullReferenceException every frame. Keep the posters as they are while more than 4 play.
    [HarmonyPatch(typeof(WantedPoster_Server), nameof(WantedPoster_Server.Update))]
    static class WantedPosterGuard
    {
        static bool Prefix(WantedPoster_Server __instance)
        {
            try
            {
                var gc = __instance._gameController;
                return gc == null || gc.controlledPlayers == null || gc.controlledPlayers.Count <= 4;
            }
            catch { return true; }
        }
    }
}
