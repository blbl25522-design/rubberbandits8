using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RB8
{
    [BepInPlugin("rb8.players8", "RubberBandits8", "1.1.0")]
    public class Plugin : BasePlugin
    {
        public static BepInEx.Logging.ManualLogSource L;
        public const int Pads = 8;   // physical pad slots
        public const int Slots = 9;  // game array length: controller index i (1..9) reads slot i-1; index 5 is the 2nd keyboard
        public static int SlotOfPad(int pad) => pad < 4 ? pad : pad + 1;
        public override void Load()
        {
            L = Log;
            Patcher.ApplyAll(Patcher.Sites);
            try { ExtraInputs.Patch();
            try { NetLists.Patch(); NetLists.FixExisting(); } catch (Exception e) { L.LogError("net lists: " + e); }
            try { PadLoop.Patch(); } catch (Exception e) { L.LogError("pad loop: " + e); }
            try { Colors8.PatchGetPlayerColor(); } catch (Exception e) { L.LogError("colours: " + e); } } catch (Exception e) { L.LogError("packet patch: " + e); }
            try { new HarmonyLib.Harmony("rb8.players8").PatchAll(typeof(Plugin).Assembly); L.LogInfo("hooks installed"); }
            catch (Exception e) { L.LogError("hooks: " + e); }
            ClassInjector.RegisterTypeInIl2Cpp<Players8>();
            var go = new GameObject("RubberBandits8");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<Players8>();
            L.LogInfo("RubberBandits8 loaded");
        }
    }

    public class Players8 : MonoBehaviour
    {
        public Players8(IntPtr p) : base(p) { }
        public static readonly Gamepad[] Slot = new Gamepad[Plugin.Pads];
        public static string Status = "";

        void Update()
        {
            try { ExtraInputs.Fill(); } catch (Exception e) { Plugin.L.LogError("extra inputs: " + e); ExtraInputs.Filled = true; }
            try { PadSlots.Tick(); } catch (Exception e) { Plugin.L.LogError("PadSlots: " + e); }
            try { Lists.Tick(); } catch (Exception e) { Plugin.L.LogError("Lists: " + e); }
            Points8.Frame();
            try { Jail8.Frame(); } catch (Exception e) { Plugin.L.LogError("jail8 frame: " + e.Message); }
            try { Spawn8.Frame(); } catch (Exception e) { Plugin.L.LogError("spawn8 frame: " + e.Message); }
            try { Vote8.Frame(); } catch (Exception e) { Plugin.L.LogError("vote8 frame: " + e.Message); }
        }
    }

    // per-controller-index lists that the game sizes for 6 indices (0..5)
    public static class Lists
    {
        public const int Indices = 10; // 0 kb, 1-4 pads, 5 kb2, 6-9 pads 5-8
        static float next;
        public static void Tick()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            SteamUsersGrow.Tick();
            try { TopBar8.Tick(); } catch (Exception e) { Plugin.L.LogError("TopBar8: " + e.Message); }
            try { Points8.Tick(); } catch (Exception e) { Plugin.L.LogError("points8: " + e.Message); }
            try { Vote8.Tick(); } catch (Exception e) { Plugin.L.LogError("vote8: " + e.Message); }
            foreach (var p in UnityEngine.Object.FindObjectsOfType<RagdollPioNetPlayer>())
            {
                var l = p.m_playerInfos;
                if (l == null) continue;
                while (l.Count < Indices) l.Add(null);
            }
        }
    }

    public static class PadSlots
    {
        static InputManager im; static InputSystemSingleton_Client isc;
        static readonly int[] lastIds = new int[Plugin.Slots];

        static float readyAt = -1;
        public static void Tick()
        {
            // wait until the startup/login flow is done (first level scene loaded) before touching the arrays
            if (readyAt < 0)
            {
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                    if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).name.EndsWith("[Client]") && UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).name != "Network [Client]") readyAt = Time.unscaledTime + 3f;
                return;
            }
            if (Time.unscaledTime < readyAt) return;
            var s = Players8.Slot;
            bool changed = false;
            // free slots whose device went away
            for (int i = 0; i < s.Length; i++)
                if (s[i] != null && (!s[i].added || !s[i].enabled)) { s[i] = null; changed = true; }
            // assign new devices to the first free slot
            var all = Gamepad.all;
            for (int d = 0; d < all.Count; d++)
            {
                var g = all[d];
                if (!g.enabled) continue;
                bool have = false;
                for (int i = 0; i < s.Length; i++) if (s[i] != null && s[i].deviceId == g.deviceId) { have = true; break; }
                if (have) continue;
                for (int i = 0; i < s.Length; i++) if (s[i] == null) { s[i] = g; changed = true; Plugin.L.LogInfo("pad " + (i + 1) + " (controller index " + (Plugin.SlotOfPad(i) + 1) + ") <- " + g.name + " #" + g.deviceId); break; }
            }
            if (im == null) im = UnityEngine.Object.FindObjectOfType<InputManager>();
            if (isc == null) isc = UnityEngine.Object.FindObjectOfType<InputSystemSingleton_Client>();
            if (im != null && (changed || im.gamepads == null || im.gamepads.Length != Plugin.Slots || Differs(im.gamepads))) Write(im.gamepads = Make(), im.gamepadsBool = Bools(), im);
            if (isc != null && (changed || isc.gamepads == null || isc.gamepads.Length != Plugin.Slots || Differs(isc.gamepads))) { isc.gamepads = Make(); isc.gamepadsBool = Bools(); }
        }

        static void Write(object a, object b, InputManager m)
        {
            var names = new Il2CppStringArray(Plugin.Slots);
            for (int i = 0; i < Plugin.Slots; i++) { var g = At(i); names[i] = g != null ? g.displayName : ""; }
            m.gamepadsString = names;
        }

        // game array slot -> pad (slot 4 is reserved for the 2nd keyboard player = controller index 5)
        public static Gamepad At(int slot) => slot < 4 ? Players8.Slot[slot] : slot == 4 ? null : Players8.Slot[slot - 1];

        static bool Differs(Il2CppReferenceArray<Gamepad> arr)
        {
            for (int i = 0; i < Plugin.Slots; i++)
            {
                var a = arr[i]; var b = At(i);
                if ((a == null) != (b == null)) return true;
                if (a != null && a.deviceId != b.deviceId) return true;
            }
            return false;
        }

        static Il2CppReferenceArray<Gamepad> Make()
        {
            var arr = new Il2CppReferenceArray<Gamepad>(Plugin.Slots);
            for (int i = 0; i < Plugin.Slots; i++) arr[i] = At(i);
            return arr;
        }

        static Il2CppStructArray<bool> Bools()
        {
            var arr = new Il2CppStructArray<bool>(Plugin.Slots);
            for (int i = 0; i < Plugin.Slots; i++) arr[i] = At(i) != null;
            return arr;
        }
    }
}
