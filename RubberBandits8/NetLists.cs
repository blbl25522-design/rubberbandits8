using System;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime;

namespace RB8
{
    // PioNet replicated lists carry a max length fixed at schema creation (4 for per-player lists,
    // 6 for per-controller-index lists). Serializing 8 players then asserts and the match load fails.
    // Raise every list maximum in 4..9 to 10 inside the shared ListFieldDefinition constructor.
    public static class NetLists
    {
        const int Site = 0x20CB0FA, Back = 0x20CB0FF;           // mov esi,r8d ; mov ebx,edx
        static readonly byte[] Old = { 0x41, 0x8b, 0xf0, 0x8b, 0xda };

        public static IntPtr Counters;
        public static int Calls => Counters == IntPtr.Zero ? -1 : Marshal.ReadInt32(Counters);
        public static int Raised => Counters == IntPtr.Zero ? -1 : Marshal.ReadInt32(Counters + 4);
        public static unsafe void Patch()
        {
            long b = (long)Patcher.Base();
            var site = (byte*)(b + Site);
            for (int i = 0; i < Old.Length; i++)
                if (site[i] != Old[i]) { Plugin.L.LogWarning("net list limits: unexpected bytes, skipped"); return; }
            var cave = Colors8.AllocNear(b + Site);
            if (cave == IntPtr.Zero) { Plugin.L.LogWarning("net list limits: no cave memory"); return; }
            long c = (long)cave;
            Counters = Marshal.AllocHGlobal(16);
            Marshal.WriteInt64(Counters, 0); Marshal.WriteInt64(Counters + 8, 0);
            var code = new System.Collections.Generic.List<byte> { 0x49, 0xbb };   // mov r11,Counters
            code.AddRange(BitConverter.GetBytes((long)Counters));
            code.AddRange(new byte[]
            {
                0xf0, 0x41, 0xff, 0x03,       // lock inc dword [r11]      (calls)
                0x41, 0x8b, 0xf0,             // mov esi,r8d   (maxCount)
                0x8b, 0xda,                   // mov ebx,edx
                0x83, 0xfe, 0x04, 0x7c, 0x0f, // cmp esi,4 ; jl done
                0x83, 0xfe, 0x0a, 0x7d, 0x0a, // cmp esi,10; jge done
                0xbe, 0x0a, 0, 0, 0,          // mov esi,10
                0xf0, 0x41, 0xff, 0x43, 0x04, // lock inc dword [r11+4]   (raised)
                0xe9,                         // done: jmp Back
            });
            code.AddRange(BitConverter.GetBytes((int)(b + Back - (c + code.Count + 4))));
            Marshal.Copy(code.ToArray(), 0, cave, code.Count);
            var jmp = new byte[5];
            jmp[0] = 0xe9; BitConverter.GetBytes((int)(c - (b + Site + 5))).CopyTo(jmp, 1);
            Patcher.Write((IntPtr)(b + Site), jmp);
            Plugin.L.LogInfo("net list limits 4..9 -> 10");
        }
    
        // Definitions created before the plugin loaded (static constructors) keep their old limits:
        // rewrite them in place. Layout: +0x0C max, +0x14..+0x24 count bits, +0x40 2*max,
        // +0x48..+0x58 its bits, +0x6C max.
        static int Bits(int v) { int b = 0; while ((v >>= 1) != 0) b++; return b + 1; }

        public static unsafe void FixExisting()
        {
            int fixedN = 0, seen = 0;
            var ldf = typeof(PioNet.ListFieldDefinition);
            var listCls = (IntPtr)typeof(Il2CppClassPointerStore<>).MakeGenericType(ldf).GetField("NativeClassPtr").GetValue(null);
            uint align = 0;
            int size = IL2CPP.il2cpp_class_value_size(listCls, ref align);
            if (size < 0x70) { Plugin.L.LogWarning("net list fix-up: unexpected size " + size); return; }
            var buf = stackalloc byte[size];
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var n = asm.GetName().Name;
                if (n != "Assembly-CSharp" && n != "PioNetScripts" && n != "PioNet") continue;
                Type[] types;
                try { types = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); }
                foreach (var t in types)
                {
                    PropertyInfo[] props;
                    try { props = t.GetProperties(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly); } catch { continue; }
                    foreach (var p in props)
                    {
                        bool isInt = p.PropertyType == typeof(PioNet.IntFieldDefinition) && p.Name.IndexOf("team", StringComparison.OrdinalIgnoreCase) >= 0;
                        if ((p.PropertyType != ldf && !isInt) || t.IsGenericTypeDefinition) continue;
                        try
                        {
                            var cls = (IntPtr)typeof(Il2CppClassPointerStore<>).MakeGenericType(t).GetField("NativeClassPtr").GetValue(null);
                            if (cls == IntPtr.Zero) continue;
                            var fi = IL2CPP.il2cpp_class_get_field_from_name(cls, p.Name);
                            if (fi == IntPtr.Zero) continue;
                            IL2CPP.il2cpp_runtime_class_init(cls);
                            IL2CPP.il2cpp_field_static_get_value(fi, buf);
                            if (isInt)
                            {
                                // IntFieldDefinition: +08 min, +0C max, +14..+24 bit lengths
                                int mn = *(int*)(buf + 0x08), mx = *(int*)(buf + 0x0c);
                                if (mn < -1 || mn > 0 || mx < 3 || mx >= 10) continue;
                                *(int*)(buf + 0x0c) = 10;
                                for (int o = 0x14; o <= 0x24; o += 4) if (*(int*)(buf + o) < Bits(10 - mn)) *(int*)(buf + o) = Bits(10 - mn);
                                IL2CPP.il2cpp_field_static_set_value(fi, buf);
                                Plugin.L.LogInfo($"team field {t.Name}.{p.Name} range [{mn},{mx}] -> [{mn},10]");
                                continue;
                            }
                            seen++;
                            int max = *(int*)(buf + 0x6c);
                            if (max < 4 || max >= 10 || *(int*)(buf + 0x0c) != max || *(int*)(buf + 0x40) != 2 * max) continue;
                            const int M = 10;
                            *(int*)(buf + 0x0c) = M; *(int*)(buf + 0x40) = 2 * M; *(int*)(buf + 0x6c) = M;
                            for (int o = 0x14; o <= 0x24; o += 4) *(int*)(buf + o) = Bits(M);
                            for (int o = 0x48; o <= 0x58; o += 4) *(int*)(buf + o) = Bits(2 * M);
                            IL2CPP.il2cpp_field_static_set_value(fi, buf);
                            fixedN++;
                        }
                        catch (Exception e) { Plugin.L.LogWarning("net list fix-up " + t.Name + "." + p.Name + ": " + e.Message); }
                    }
                }
            }
            Plugin.L.LogInfo($"net list fix-up: {fixedN} of {seen} existing list definitions raised to 10");
        }
}
}
