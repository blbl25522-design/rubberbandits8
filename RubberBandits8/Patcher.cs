using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace RB8
{
    // Small in-memory byte patches of GameAssembly.dll (build 20237407 / v1.9.0.32010).
    // Every site is checked against the original bytes first; a mismatch skips that patch.
    public static class Patcher
    {
        [DllImport("kernel32.dll")] static extern bool VirtualProtect(IntPtr a, UIntPtr s, uint np, out uint op);
        [DllImport("kernel32.dll")] static extern bool FlushInstructionCache(IntPtr p, IntPtr a, UIntPtr s);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

        public struct P { public int Rva; public byte[] Old, New; public string What; }

        static P B(int rva, string old, string nu, string what) => new P { Rva = rva, Old = Hex(old), New = Hex(nu), What = what };
        static byte[] Hex(string s) { s = s.Replace(" ", ""); var b = new byte[s.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16); return b; }

        // gamepad arrays: 4 slots -> 9 (index 1..4 = pads 1-4, index 5 = 2nd keyboard (slot 4 unused), index 6..9 = pads 5-8)
        public static readonly P[] Sites =
        {
            B(0x5DC736, "ba04000000", "ba09000000", "InputManager.ctor gamepadsBool"),
            B(0x5DC756, "ba04000000", "ba09000000", "InputManager.ctor gamepadsString"),
            B(0x5DC776, "ba04000000", "ba09000000", "InputManager.ctor gamepads"),
            B(0x5DDB14, "ba04000000", "ba09000000", "InputSystemSingleton_Client.ctor array 1"),
            B(0x5DDB37, "ba04000000", "ba09000000", "InputSystemSingleton_Client.ctor array 2"),
            B(0x5D9FC4, "83fb04", "83fb09", "InputManager.Awake loop"),
            B(0x5DC9B3, "83f804", "83f809", "InputSystemSingleton_Client.Awake loop"),
            B(0x5DBAFF, "83fb04", "83fb09", "InputManager device change loop 1"),
            B(0x5DBBBA, "83fb04", "83fb09", "InputManager device change loop 2"),
            B(0x5DD3AF, "83fa04", "83fa09", "InputSystemSingleton_Client device change loop 1"),
            B(0x5DD415, "83fb04", "83fb09", "InputSystemSingleton_Client device change loop 2"),
            B(0x5DC57D, "83fb04", "83fb09", "InputManager.Update loop"),
            // GetPlayerControllerType: indices 0 and 5 are keyboard; keep 5 (2nd keyboard)
            // pause button polling 0..4 -> 0..9
            B(0x9F669E, "83fb04", "83fb09", "GameController_Client.Update pause loop"),
            // local join polling: controller indices 0..5 -> 0..9, per-index arrays 6 -> 10
            B(0x769340, "ba06000000", "ba0a000000", "RagdollPioNetPlayer_Client.ctor array 1"),
            B(0x769363, "ba06000000", "ba0a000000", "RagdollPioNetPlayer_Client.ctor array 2"),
            B(0x769386, "ba06000000", "ba0a000000", "RagdollPioNetPlayer_Client.ctor array 3"),
            B(0x76767A, "83fb06", "83fb0a", "RagdollPioNetPlayer_Client.CreateInput loop"),
            B(0x768E20, "4183fe06", "4183fe0a", "RagdollPioNetPlayer_Client.Update join loop"),
            // server refuses a spawn when the game already has 4 players -> 8
            B(0x76AC59, "83781804", "83781808", "RagdollPioNetPlayer_Server.ClientToServer_SpawnPlayer player cap"),
            B(0x657898, "83f803", "83f807", "PlayerInfo_Server.ChangeTeam free-for-all team ids 0..3 -> 0..7 (8 players recursed forever)"),
            // CustomGameSettings.PlayerTeams is new int[4] -> new int[8] (indexed by player)
            B(0x9EE75C, "ba04000000", "ba08000000", "CustomGameSettings.ctor PlayerTeams length"),
            B(0x7E25A0, "ba04000000", "ba08000000", "CustomGameConfigurationMenuProxy_Server.ApplySettings PlayerTeams length"),
            B(0xA0AB86, "ba04000000", "ba08000000", "GameController_Server.ApplyMigratedState PlayerTeams length (1)"),
            B(0xA0ABEA, "ba04000000", "ba08000000", "GameController_Server.ApplyMigratedState PlayerTeams length (2)"),
            B(0x6611A4, "ba04000000", "ba08000000", "PointsScreenController_Server.UpdateGameScores rank points table length"),
            // audio distance job: re-allocates PlayerPositions as NativeArray(4) even when more players
            // exist, then writes past the end (engine crash). Length 10, keep Allocator.Persistent(4)/ClearMemory(1).
            B(0x697A4B, "ba0400000048894424200f57c0448bc20f11442450448d4afd", "6a0441586a0141596a0a5a48894424200f57c00f1144245090", "AudioPlayerDistanceJob.Schedule NativeArray length 4->10"),
            // duplicate local user names get " (2)".." (4)" -> up to " (16)"
            B(0x76C7E0, "83f804", "83f810", "RagdollPioNetPlayer_Server.SpawnPlayer name suffix loop"),
        };

        public static int Applied, Failed;

        public static void Write(IntPtr p, byte[] bytes)
        {
            VirtualProtect(p, (UIntPtr)bytes.Length, 0x40, out var old);
            Marshal.Copy(bytes, 0, p, bytes.Length);
            VirtualProtect(p, (UIntPtr)bytes.Length, old, out _);
            FlushInstructionCache(GetCurrentProcess(), p, (UIntPtr)bytes.Length);
        }

        public static IntPtr Base()
        {
            foreach (ProcessModule m in Process.GetCurrentProcess().Modules)
                if (m.ModuleName.Equals("GameAssembly.dll", StringComparison.OrdinalIgnoreCase)) return m.BaseAddress;
            return IntPtr.Zero;
        }

        public static void ApplyAll(P[] sites)
        {
            var b = Base();
            if (b == IntPtr.Zero) { Plugin.L.LogError("GameAssembly.dll not found"); return; }
            foreach (var s in sites)
            {
                var p = b + s.Rva;
                var cur = new byte[s.Old.Length];
                Marshal.Copy(p, cur, 0, cur.Length);
                if (cur.SequenceEqual(s.New)) { Applied++; continue; }
                if (!cur.SequenceEqual(s.Old)) { Failed++; Plugin.L.LogWarning("patch skipped (different game build?): " + s.What); continue; }
                VirtualProtect(p, (UIntPtr)s.New.Length, 0x40, out var old);
                Marshal.Copy(s.New, 0, p, s.New.Length);
                VirtualProtect(p, (UIntPtr)s.New.Length, old, out _);
                FlushInstructionCache(GetCurrentProcess(), p, (UIntPtr)s.New.Length);
                Applied++;
            }
            Plugin.L.LogInfo("native patches: " + Applied + " applied, " + Failed + " skipped");
        }
    }
}
