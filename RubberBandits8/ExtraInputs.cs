using System;
using System.Runtime.InteropServices;

namespace RB8
{
    // The networked input packet (RagdollInputPacket) has 6 slots: controller indices 0..5.
    // Its indexer throws for other indices. We rewrite that throw path so indices 6..9 (pads 5-8)
    // return objects from a table we own. In local play the client and the server run in the same
    // process, so both sides see the same objects.
    public static class ExtraInputs
    {
        const int GetItemThrow = 0x779B67;      // RagdollInputPacket.get_Item, default branch (75 bytes, reused as code cave)
        const int SetCave = 0x779B88;           // set_Item extension lives in the same cave
        const int SetItemRet = 0x779C87;        // RagdollInputPacket.set_Item, default branch: ret + 8 bytes padding
        static readonly byte[] Original = { 0x48, 0x89, 0x5c, 0x24, 0x20, 0x48, 0x8d, 0x0d, 0xed, 0x13, 0x59, 0x03 };
        public static IntPtr Table;
        static readonly RagdollPlayerInput[] keep = new RagdollPlayerInput[Lists.Indices];
        // GC-visible storage: the table lives inside an il2cpp object array so stored inputs stay alive
        static Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<RagdollPlayerInput> store;
        public static RagdollPlayerInput In6 => store?[6];
        public static RagdollPlayerInput In7 => store?[7];
        public static bool Patched, Filled;

        public static void Patch()
        {
            var b = Patcher.Base();
            var p = b + GetItemThrow;
            var cur = new byte[Original.Length];
            Marshal.Copy(p, cur, 0, cur.Length);
            for (int i = 0; i < cur.Length; i++)
                if (cur[i] != Original[i]) { Plugin.L.LogWarning("packet indexer patch skipped (different build?)"); return; }
            var setp = b + SetItemRet;
            if (Marshal.ReadByte(setp) != 0xC3 || Marshal.ReadByte(setp + 1) != 0xCC || Marshal.ReadByte(setp + 4) != 0xCC) { Plugin.L.LogWarning("packet set patch skipped (different build?)"); return; }
            store = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<RagdollPlayerInput>(Lists.Indices);
            Table = store.Pointer + 0x20;
            var code = new System.Collections.Generic.List<byte>();
            code.AddRange(new byte[] { 0x83, 0xFA, (byte)Lists.Indices, 0x73, 0x16, 0x48, 0x63, 0xD2, 0x48, 0xB8 });
            code.AddRange(BitConverter.GetBytes((long)Table));
            code.AddRange(new byte[] { 0x48, 0x8B, 0x04, 0xD0, 0x48, 0x83, 0xC4, 0x28, 0xC3, 0x31, 0xC0, 0x48, 0x83, 0xC4, 0x28, 0xC3 });
            Patcher.Write(p, code.ToArray());
            var set = new System.Collections.Generic.List<byte>();
            set.AddRange(new byte[] { 0x83, 0xFA, (byte)Lists.Indices, 0x73, 0x11, 0x48, 0x63, 0xD2, 0x48, 0xB8 });
            set.AddRange(BitConverter.GetBytes((long)Table));
            set.AddRange(new byte[] { 0x4C, 0x89, 0x04, 0xD0, 0xC3 });
            Patcher.Write(b + SetCave, set.ToArray());
            int rel = SetCave - (SetItemRet + 5);
            var jmp = new byte[5]; jmp[0] = 0xE9; BitConverter.GetBytes(rel).CopyTo(jmp, 1);
            Patcher.Write(setp, jmp);
            Patched = true;
            Plugin.L.LogInfo("packet indexer extended to " + Lists.Indices + " slots");
        }

        public static void Fill()
        {
            if (!Patched || Filled) return;
            for (int i = 6; i < Lists.Indices; i++)
            {
                keep[i] = RagdollPlayerInput.CreateOnClient().Cast<RagdollPlayerInput>();
                store[i] = keep[i];
            }
            Filled = true;
            Plugin.L.LogInfo("extra input objects ready");
        }
    }
}
