// ArabicChat - live Arabic typing for the Counter-Strike 1.6 / Condition Zero chat box.
//
// GoldSrc draws text strictly left-to-right and never joins Arabic letters, so typed Arabic
// shows up as separate letters in reverse order. This tray helper watches the keyboard only
// while hl.exe is the foreground window. After the chat key (Y / U, or whatever is bound to
// messagemode / messagemode2) it collects what you type; as soon as Arabic appears it swallows
// the keystrokes and re-types the line in shaped, visual order (Arabic Presentation Forms), so
// the chat box shows correct Arabic and every player on the server receives readable text.
// English typing and all gameplay keys pass through untouched. It never touches game memory.
//
//   ArabicChat.exe ["<Half-Life folder>"]          tray helper
//   ArabicChat.exe --type "<text>" [--chatkey Y]   test driver: types into the focused game window
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("CS Arabic Chat")]
[assembly: AssemblyProduct("CS 1.6 & Condition Zero Arabic Dub")]
[assembly: AssemblyVersion("1.2.0.0")]

namespace CsArabicDub
{
    static class ArabicChat
    {
        const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
        const int LLKHF_INJECTED = 0x10;
        const int VK_BACK = 0x08, VK_RETURN = 0x0D, VK_ESCAPE = 0x1B, VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12,
                  VK_CAPITAL = 0x14, VK_LEFT = 0x25, VK_RIGHT = 0x27, VK_UP = 0x26, VK_DOWN = 0x28, VK_HOME = 0x24, VK_END = 0x23,
                  VK_DELETE = 0x2E, VK_PACKET = 0xE7, VK_V = 0x56;
        static readonly IntPtr OurMagic = new IntPtr(0x41524331);   // "ARC1": events we inject
        static readonly IntPtr TestMagic = new IntPtr(0x41524354);  // "ARCT": test driver events (treated as physical)

        delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] struct KBDLLHOOKSTRUCT { public int vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion u; }

        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int idHook, HookProc fn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint threadId);
        [DllImport("user32.dll")] static extern short GetKeyState(int vk);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, [Out] StringBuilder buf, int bufLen, uint flags, IntPtr hkl);
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

        static IntPtr hook = IntPtr.Zero;
        static HookProc hookProc = HookCallback;      // keep the delegate alive
        static Control ui;
        static NotifyIcon tray;
        static bool enabled = true, testMode;
        static string hlDir;
        static HashSet<int> chatKeys = new HashSet<int> { 'Y', 'U' };
        static readonly HashSet<int> swallowedDown = new HashSet<int>();

        // chat line state
        static bool chatOpen, managed;
        static readonly StringBuilder buf = new StringBuilder();
        static string shown = "";
        static DateTime lastKey = DateTime.MinValue;

        [STAThread]
        static int Main(string[] args)
        {
            int ti = Array.IndexOf(args, "--type");
            if (ti >= 0 && ti + 1 < args.Length) return TestDriver(args[ti + 1], ArgAfter(args, "--chatkey") ?? "Y");
            testMode = args.Contains("--test");
            hlDir = args.FirstOrDefault(a => !a.StartsWith("--") && Directory.Exists(a));

            bool created;
            using (var mutex = new Mutex(true, "CsArabicDub.ArabicChat", out created))
            {
                if (!created) return 0;   // already running
                Log("started v" + Assembly.GetExecutingAssembly().GetName().Version + (testMode ? " (test mode)" : "") + ", game folder " + hlDir);
                Application.EnableVisualStyles();
                ui = new Control(); ui.CreateControl();
                var menu = new ContextMenuStrip();
                var toggle = new ToolStripMenuItem("الكتابة بالعربي في الدردشة: تشغيل  —  Arabic chat typing: ON") { Checked = true };
                toggle.Click += (s, e) =>
                {
                    enabled = !enabled; toggle.Checked = enabled; ResetLine();
                    toggle.Text = enabled ? "الكتابة بالعربي في الدردشة: تشغيل  —  Arabic chat typing: ON" : "الكتابة بالعربي في الدردشة: إيقاف  —  Arabic chat typing: OFF";
                };
                menu.Items.Add(toggle);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("خروج  —  Exit", null, (s, e) => Application.Exit());
                tray = new NotifyIcon { Icon = SystemIcons.Application, Text = "CS Arabic Chat", ContextMenuStrip = menu, Visible = true };

                var timer = new System.Windows.Forms.Timer { Interval = 250 };
                timer.Tick += (s, e) => Poll();
                timer.Start();
                Application.Run();
                timer.Stop();
                if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
                tray.Visible = false;
            }
            return 0;
        }

        // diagnostics: %TEMP%\cs_arabic_chat.log (hook state, chat keys, characters while chat is open)
        static readonly string LogPath = Path.Combine(Path.GetTempPath(), "cs_arabic_chat.log");
        static readonly bool Logging = Environment.GetCommandLineArgs().Contains("--log")
            || File.Exists(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "debug.flag"));   // opt-in only
        static void Log(string s)
        {
            if (!Logging) return;
            try
            {
                var fi = new FileInfo(LogPath);
                if (fi.Exists && fi.Length > 512 * 1024) File.Delete(LogPath);
                File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff ") + s + "\r\n");
            }
            catch { }
        }
        static string Hex(string s) { return string.Join(" ", s.Select(c => ((int)c).ToString("X4")).ToArray()); }

        static string ArgAfter(string[] a, string name) { int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        static bool GameIsForeground()
        {
            uint pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            try { using (var p = Process.GetProcessById((int)pid)) return string.Equals(p.ProcessName, "hl", StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        // Hook the keyboard only while the game has focus.
        static void Poll()
        {
            bool want = enabled && GameIsForeground();
            if (want && hook == IntPtr.Zero)
            {
                LoadChatKeys();
                hook = SetWindowsHookEx(WH_KEYBOARD_LL, hookProc, GetModuleHandle(null), 0);
                Log("hook " + (hook != IntPtr.Zero ? "on" : "FAILED err " + Marshal.GetLastWin32Error()) + ", chat keys " + string.Join(",", chatKeys.Select(k => ((char)k).ToString()).ToArray()));
            }
            else if (!want && hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hook); hook = IntPtr.Zero; ResetLine();
                Log("hook off (game not in front)");
            }
            if (chatOpen && (DateTime.UtcNow - lastKey).TotalSeconds > 45) ResetLine();
        }

        // Keys bound to messagemode / messagemode2 in the player's config (default Y and U).
        static void LoadChatKeys()
        {
            var keys = new HashSet<int>();
            if (hlDir != null)
                foreach (var mod in new[] { "cstrike", "czero" })
                {
                    string cfg = Path.Combine(hlDir, mod, "config.cfg");
                    if (!File.Exists(cfg)) continue;
                    try
                    {
                        foreach (Match m in Regex.Matches(File.ReadAllText(cfg), "bind\\s+\"([^\"]+)\"\\s+\"messagemode2?\"", RegexOptions.IgnoreCase))
                        {
                            string k = m.Groups[1].Value.ToUpperInvariant();
                            if (k.Length == 1 && (char.IsLetterOrDigit(k[0]))) keys.Add(k[0]);
                        }
                    }
                    catch { }
                }
            chatKeys = keys.Count > 0 ? keys : new HashSet<int> { 'Y', 'U' };
        }

        static void ResetLine() { chatOpen = false; managed = false; buf.Clear(); shown = ""; }

        static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                bool injected = (k.flags & LLKHF_INJECTED) != 0;
                bool physical = !injected || (testMode && k.dwExtraInfo == TestMagic);
                if (physical)
                {
                    bool down = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                    int id = k.vkCode == VK_PACKET ? 0x10000 + k.scanCode : k.vkCode;
                    if (down)
                    {
                        if (OnKeyDown(k)) { swallowedDown.Add(id); return (IntPtr)1; }
                    }
                    else if (swallowedDown.Remove(id)) return (IntPtr)1;
                }
            }
            return CallNextHookEx(hook, nCode, wParam, lParam);
        }

        static bool Down(int vk) { return (GetKeyState(vk) & 0x8000) != 0; }

        // returns true to swallow the key
        static bool OnKeyDown(KBDLLHOOKSTRUCT k)
        {
            int vk = k.vkCode;
            lastKey = DateTime.UtcNow;
            bool ctrl = Down(VK_CONTROL), alt = Down(VK_MENU);
            if (!chatOpen)
            {
                if (!ctrl && !alt && chatKeys.Contains(vk)) { ResetLine(); chatOpen = true; Log("chat opened (key " + (char)vk + ")"); }
                return false;
            }
            if (vk == VK_RETURN || vk == VK_ESCAPE) { Log(vk == VK_RETURN ? "enter" : "esc"); ResetLine(); return false; }
            if (vk == VK_BACK)
            {
                if (buf.Length > 0) buf.Length--;
                if (!managed) { shown = buf.ToString(); return false; }
                Render(); return true;
            }
            if (ctrl && vk == VK_V)
            {
                string clip = null;
                try { if (Clipboard.ContainsText()) clip = Clipboard.GetText(); } catch { }
                if (clip == null || !ArabicShaper.HasArabic(clip) && !managed) return false;
                buf.Append(clip.Replace("\r", " ").Replace("\n", " "));
                managed = true; Render(); return true;
            }
            if (vk == VK_LEFT || vk == VK_RIGHT || vk == VK_UP || vk == VK_DOWN || vk == VK_HOME || vk == VK_END || vk == VK_DELETE)
                return managed;   // the caret must stay at the end of a line we manage
            if (ctrl || alt) return false;

            string chars = vk == VK_PACKET ? ((char)k.scanCode).ToString() : TypedChars(k);
            Log("key vk=" + vk.ToString("X2") + " chars=" + (chars == null ? "none" : Hex(chars)) + " managed=" + managed);
            if (string.IsNullOrEmpty(chars) || chars.Any(char.IsControl)) return false;
            buf.Append(chars);
            if (!managed && ArabicShaper.HasArabic(chars)) managed = true;
            if (!managed) { shown = buf.ToString(); return false; }
            Render();
            return true;
        }

        // The character(s) this key produces in the game's current keyboard layout (e.g. Arabic).
        static string TypedChars(KBDLLHOOKSTRUCT k)
        {
            uint pid;
            uint tid = GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            IntPtr hkl = GetKeyboardLayout(tid);
            var state = new byte[256];
            if (Down(VK_SHIFT)) state[VK_SHIFT] = 0x80;
            if ((GetKeyState(VK_CAPITAL) & 1) != 0) state[VK_CAPITAL] = 0x01;
            var sb = new StringBuilder(8);
            int n = ToUnicodeEx((uint)k.vkCode, (uint)k.scanCode, state, sb, sb.Capacity, 4, hkl);
            return n > 0 ? sb.ToString(0, n) : null;
        }

        // Bring the game's text field from `shown` to the visual form of `buf`: delete the
        // differing tail with backspaces, then type the new tail as Unicode characters.
        // The game re-orders a chat line as soon as it holds a plain Arabic code point (U+06xx), which would
        // undo our visual order; keep the line in presentation forms: Arabic punctuation -> Latin, digits -> 0-9,
        // drop tatweel (harakat are dropped by the shaper).
        // Visual line while typing: in an Arabic line a trailing space belongs on the left, where the next word goes.
        static string TypingVisual(string logical)
        {
            string core = logical.TrimEnd(' ');
            string pad = new string(' ', logical.Length - core.Length);
            string vis = ArabicShaper.ToVisual(core);
            return ArabicShaper.IsRtlParagraph(core) ? pad + vis : vis + pad;
        }

        // The engine skips isolated alef, beh, jeem ... (see ArabicShaper.EngineSafePairs); the mod's font
        // draws private-use aliases for them. Only use those when that font is installed.
        static bool? safeAliases;
        static bool SafeAliases()
        {
            if (safeAliases == null)
                safeAliases = hlDir != null && new[] { "cstrike", "czero" }.Any(m => File.Exists(Path.Combine(hlDir, m, @"resource\fonts\NotoKufiArabic-Bold.ttf")));
            return safeAliases.Value;
        }

        static string ChatSafe(string s)
        {
            var o = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c == '\u060C') o.Append(',');
                else if (c == '\u061B') o.Append(';');
                else if (c == '\u061F') o.Append('?');
                else if (c >= '\u0660' && c <= '\u0669') o.Append((char)('0' + c - '\u0660'));
                else if (c >= '\u06F0' && c <= '\u06F9') o.Append((char)('0' + c - '\u06F0'));
                else if (c == '\u0640') continue;
                else o.Append(c);
            }
            return o.ToString();
        }

        static void Render()
        {
            string target = buf.Length == 0 ? "" : TypingVisual(ChatSafe(buf.ToString()));
            if (SafeAliases()) target = ArabicShaper.ToEngineSafe(target);
            int p = 0;
            while (p < shown.Length && p < target.Length && shown[p] == target[p]) p++;
            var inputs = new List<INPUT>();
            ushort bscan = (ushort)MapVirtualKey(VK_BACK, 0);
            for (int i = 0; i < shown.Length - p; i++) { inputs.Add(Key(VK_BACK, bscan, 0)); inputs.Add(Key(VK_BACK, bscan, 2)); }
            foreach (char c in target.Substring(p)) { inputs.Add(Key(0, c, 4)); inputs.Add(Key(0, c, 4 | 2)); }
            shown = target;
            if (inputs.Count == 0) return;
            var arr = inputs.ToArray();
            // send after the hook returns, in order
            ui.BeginInvoke((Action)(() =>
            {
                if (!GameIsForeground()) { Log("render skipped: game not in front"); ResetLine(); return; }
                uint sent = SendInput((uint)arr.Length, arr, Marshal.SizeOf(typeof(INPUT)));
                Log("render: sent " + sent + "/" + arr.Length + (sent == 0 ? " err " + Marshal.GetLastWin32Error() : "") + " -> " + Hex(shown));
            }));
        }

        static INPUT Key(ushort vk, ushort scan, uint flags)
        {
            return new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags, dwExtraInfo = OurMagic } } };
        }

        // ---- test driver: simulates a player opening chat, typing `text` and pressing Enter.
        // Refuses to type unless the game window is in the foreground.
        static int TestDriver(string text, string chatKey)
        {
        if (Environment.GetCommandLineArgs().Contains("--focus"))
            {
                var game = Process.GetProcessesByName("hl").FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero);
                if (game != null)
                {
                    keybd_event(VK_MENU, 0, 0, UIntPtr.Zero); keybd_event(VK_MENU, 0, 2, UIntPtr.Zero);   // lets us take the foreground
                    uint fgPid, fgTid = GetWindowThreadProcessId(GetForegroundWindow(), out fgPid), me = GetCurrentThreadId();
                    AttachThreadInput(me, fgTid, true);
                    ShowWindow(game.MainWindowHandle, 9); BringWindowToTop(game.MainWindowHandle); SetForegroundWindow(game.MainWindowHandle);
                    AttachThreadInput(me, fgTid, false);
                    Thread.Sleep(500);
                }
            }
            Thread.Sleep(300);
            if (!GameIsForeground()) { Console.Error.WriteLine("game window is not in the foreground - not typing"); return 2; }
            Func<ushort, ushort, uint, INPUT> mk = (vk, scan, fl) => new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = fl, dwExtraInfo = TestMagic } } };
            Action<INPUT[]> send = a => SendInput((uint)a.Length, a, Marshal.SizeOf(typeof(INPUT)));
            string pre = ArgAfter(Environment.GetCommandLineArgs(), "--pre") ?? "";   // e.g. "21": pick CT, then class 1 in the VGUI menus
            foreach (char pk in pre)
            {
                ushort ps = (ushort)MapVirtualKey(pk, 0);
                send(new[] { mk(pk, ps, 0), mk(pk, ps, 2) });
                Thread.Sleep(1200);
            }
            if (text.Length == 0 && pre.Length > 0) return 0;   // keys only
            ushort ck = (ushort)char.ToUpperInvariant(chatKey[0]);
            ushort cks = (ushort)MapVirtualKey(ck, 0);
            send(new[] { mk(ck, cks, 0), mk(ck, cks, 2) });
            Thread.Sleep(400);
            foreach (char c in text)
            {
                if (!GameIsForeground()) { uint fp; GetWindowThreadProcessId(GetForegroundWindow(), out fp); string who = "?"; try { using (var q = Process.GetProcessById((int)fp)) who = q.ProcessName + " \"" + q.MainWindowTitle + "\""; } catch { } Console.Error.WriteLine("focus lost - stopped (foreground: " + who + ")"); return 3; }
                if (c == '\b') { ushort bs = (ushort)MapVirtualKey(VK_BACK, 0); send(new[] { mk(VK_BACK, bs, 0), mk(VK_BACK, bs, 2) }); }
                else send(new[] { mk(0, c, 4), mk(0, c, 4 | 2) });
                Thread.Sleep(60);
            }
            int hold; if (int.TryParse(ArgAfter(Environment.GetCommandLineArgs(), "--hold") ?? "", out hold)) Thread.Sleep(hold * 1000);
            Thread.Sleep(300);
            if (!GameIsForeground()) return 3;
            ushort es = (ushort)MapVirtualKey(VK_RETURN, 0);
            send(new[] { mk(VK_RETURN, es, 0), mk(VK_RETURN, es, 2) });
            Console.WriteLine("typed: " + text);
            return 0;
        }
    }
}
