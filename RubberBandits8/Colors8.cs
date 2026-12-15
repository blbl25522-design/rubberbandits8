using System;
using System.Runtime.InteropServices;
using HarmonyLib;
using UnityEngine;

namespace RB8
{
    // The game defines colours for players 1-4 only. Players 5-8 get their own.
    public static class Colors8
    {
        public static readonly Color[] Extra =
        {
            new Color(0.93f, 0.11f, 0.16f, 1f), // 5 red
            new Color(1.00f, 0.82f, 0.00f, 1f), // 6 yellow
            new Color(0.00f, 0.80f, 0.80f, 1f), // 7 cyan
            new Color(1.00f, 0.42f, 0.71f, 1f), // 8 pink
        };

        public static bool TryGet(int playerNum, out Color c)
        {
            int i = playerNum - 4;
            if (i >= 0 && i < Extra.Length) { c = Extra[i]; return true; }
            c = default; return false;
        }

        [DllImport("kernel32.dll")] static extern IntPtr VirtualAlloc(IntPtr a, UIntPtr size, uint type, uint prot);

        public static IntPtr AllocNear(long target)
        {
            for (long d = 0x10000; d < 0x7FFF0000; d += 0x10000)
                foreach (var a in new[] { target - d, target + d })
                {
                    var p = VirtualAlloc((IntPtr)(a & ~0xFFFFL), (UIntPtr)0x1000, 0x3000, 0x40);
                    if (p != IntPtr.Zero) return p;
                }
            return IntPtr.Zero;
        }

        const int Site = 0x9FA64A; // GameController.GetPlayerColor default branch
        static readonly byte[] SiteOld = { 0x0f, 0x28, 0x05, 0x4f, 0x46, 0x6b, 0x02, 0x0f, 0x11, 0x01, 0xc3 };

        // GameController.GetPlayerColor(int) returns a struct, so redirect its default branch natively.
        public static unsafe void PatchGetPlayerColor()
        {
            var b = (long)Patcher.Base();
            var site = (byte*)(b + Site);
            for (int i = 0; i < SiteOld.Length; i++)
                if (site[i] != SiteOld[i]) { Plugin.L.LogWarning("GetPlayerColor: unexpected bytes, skipped"); return; }
            long constAddr = b + Site + 7 + 0x026b464f; // original movaps rip-relative constant

            var table = Marshal.AllocHGlobal(16 * Extra.Length);
            var f = (float*)table;
            for (int i = 0; i < Extra.Length; i++) { f[i * 4] = Extra[i].r; f[i * 4 + 1] = Extra[i].g; f[i * 4 + 2] = Extra[i].b; f[i * 4 + 3] = Extra[i].a; }

            var cave = AllocNear(b + Site);
            if (cave == IntPtr.Zero) { Plugin.L.LogWarning("GetPlayerColor: no cave memory"); return; }
            var c = new System.Collections.Generic.List<byte>();
            c.AddRange(new byte[] { 0x45, 0x8d, 0x48, 0xfc });             // lea r9d,[r8-4]
            c.AddRange(new byte[] { 0x41, 0x83, 0xf9, (byte)Extra.Length });// cmp r9d,N
            c.AddRange(new byte[] { 0x73, 0x1a });                         // jae def (+26)
            c.AddRange(new byte[] { 0x4d, 0x63, 0xc9 });                   // movsxd r9,r9d
            c.AddRange(new byte[] { 0x49, 0xc1, 0xe1, 0x04 });             // shl r9,4
            c.AddRange(new byte[] { 0x49, 0xba }); c.AddRange(BitConverter.GetBytes((long)table)); // mov r10,table
            c.AddRange(new byte[] { 0x43, 0x0f, 0x10, 0x04, 0x0a });       // movups xmm0,[r10+r9]
            c.AddRange(new byte[] { 0x0f, 0x11, 0x01, 0xc3 });             // movups [rcx],xmm0; ret
            // def:
            c.AddRange(new byte[] { 0x49, 0xba }); c.AddRange(BitConverter.GetBytes(constAddr));   // mov r10,const
            c.AddRange(new byte[] { 0x41, 0x0f, 0x10, 0x02 });             // movups xmm0,[r10]
            c.AddRange(new byte[] { 0x0f, 0x11, 0x01, 0xc3 });             // movups [rcx],xmm0; ret
            Marshal.Copy(c.ToArray(), 0, cave, c.Count);

            long rel = (long)cave - (b + Site + 5);
            var jmp = new byte[11];
            jmp[0] = 0xe9; BitConverter.GetBytes((int)rel).CopyTo(jmp, 1);
            for (int i = 5; i < 11; i++) jmp[i] = 0x90;
            Patcher.Write((IntPtr)(b + Site), jmp);
            Plugin.L.LogInfo("player colours 5-8 added");
        }
    }

    // PlayerInfo_Client.SetPlayerColor switches on playerNum 0..3 only.
    [HarmonyPatch(typeof(PlayerInfo_Client), nameof(PlayerInfo_Client.SetPlayerColor))]
    static class SetPlayerColor8
    {
        static unsafe bool Prefix(PlayerInfo_Client __instance)
        {
            try
            {
                if (!Colors8.TryGet(__instance.playerNum, out var c)) return true;
                if (__instance.playerColor == c) return false;
                __instance.playerColor = c;
                *(byte*)(__instance.Pointer + 0x29a) = 1; // "colour assigned" flag the original sets
                try { Flashbulb.Platform.Users.Users.OnColorUpdated?.Invoke(__instance.pioNetClientControlsIndex, c); } catch { }
                return false;
            }
            catch (Exception e) { Plugin.L.LogError("SetPlayerColor8: " + e.Message); return true; }
        }
    }
}
