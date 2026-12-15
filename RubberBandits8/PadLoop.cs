using System;
using System.Runtime.InteropServices;

namespace RB8
{
    // RagdollPioNetPlayer_Client.CreateInput builds gamepad input for controller indices 1..4 only
    // (index 0 and 5 are the two keyboards, set elsewhere). Extend the loop to 1..4,6..9.
    public static class PadLoop
    {
        const int Site = 0x7672CD;   // inc esi; cmp esi,4; jle 0x766fc0
        const int Body = 0x766FC0, After = 0x7672D8;
        static readonly byte[] Old = { 0xff, 0xc6, 0x83, 0xfe, 0x04, 0x0f, 0x8e, 0xe8, 0xfc, 0xff, 0xff };

        public static unsafe void Patch()
        {
            long b = (long)Patcher.Base();
            var site = (byte*)(b + Site);
            for (int i = 0; i < Old.Length; i++)
                if (site[i] != Old[i]) { Plugin.L.LogWarning("pad input loop: unexpected bytes, skipped"); return; }
            var cave = Colors8.AllocNear(b + Site);
            if (cave == IntPtr.Zero) { Plugin.L.LogWarning("pad input loop: no cave memory"); return; }
            long c = (long)cave;
            var code = new System.Collections.Generic.List<byte>
            {
                0xff, 0xc6,             // inc esi
                0x83, 0xfe, 0x05,       // cmp esi,5   (keyboard 2: leave its input alone)
                0x75, 0x02,             // jne +2
                0xff, 0xc6,             // inc esi
                0x83, 0xfe, 0x09,       // cmp esi,9
                0x0f, 0x8e,             // jle Body
            };
            code.AddRange(BitConverter.GetBytes((int)(b + Body - (c + code.Count + 4))));
            code.Add(0xe9);             // jmp After
            code.AddRange(BitConverter.GetBytes((int)(b + After - (c + code.Count + 4))));
            Marshal.Copy(code.ToArray(), 0, cave, code.Count);

            var jmp = new byte[Old.Length];
            jmp[0] = 0xe9; BitConverter.GetBytes((int)(c - (b + Site + 5))).CopyTo(jmp, 1);
            for (int i = 5; i < jmp.Length; i++) jmp[i] = 0x90;
            Patcher.Write((IntPtr)(b + Site), jmp);
            Plugin.L.LogInfo("pad input loop extended to controller indices 6-9");
        }
    }
}
