using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VidyasagarEyeCare
{
    public static class KeyBlocker
    {
        public const int VK_TAB = 0x09;
        public const int VK_ESCAPE = 0x1B;
        public const int VK_SPACE = 0x20;
        public const int VK_DELETE = 0x2E;
        public const int VK_LWIN = 0x5B;
        public const int VK_RWIN = 0x5C;
        public const int VK_APPS = 0x5D;
        public const int VK_F4 = 0x73;
        public const int VK_F11 = 0x7A;

        public static bool ShouldSuppress(int vkCode, bool altDown, bool ctrlDown, bool shiftDown, bool pinDialogOpen)
        {
            // Never attempt to suppress Ctrl+Alt+Del (Windows Secure Attention Sequence).
            if (ctrlDown && altDown && vkCode == VK_DELETE)
            {
                return false;
            }

            // OS escape shortcuts remain suppressed even when the instructor PIN dialog is open.
            if (vkCode == VK_LWIN || vkCode == VK_RWIN || vkCode == VK_APPS)
            {
                return true;
            }
            if (altDown && (vkCode == VK_TAB || vkCode == VK_ESCAPE || vkCode == VK_F4 || vkCode == VK_SPACE))
            {
                return true;
            }
            if (ctrlDown && vkCode == VK_ESCAPE)
            {
                // Covers both Ctrl+Esc (Start Menu) and Ctrl+Shift+Esc (Task Manager shortcut).
                return true;
            }

            if (!pinDialogOpen)
            {
                if (vkCode == VK_ESCAPE || vkCode == VK_F11)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public sealed class KeyboardHook : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        private const uint LLKHF_ALTDOWN = 0x20;

        private const int VK_CONTROL = 0x11;
        private const int VK_SHIFT = 0x10;
        private const int VK_MENU = 0x12;

        private readonly HotkeyChord _chord;
        private readonly Action _onInstructorChord;
        private readonly LowLevelKeyboardProc _proc;
        private IntPtr _hookId;
        private volatile bool _pinDialogOpen;

        public KeyboardHook(HotkeyChord chord, Action onInstructorChord)
        {
            _chord = chord ?? HotkeyChord.DefaultChord();
            _onInstructorChord = onInstructorChord;
            _proc = new LowLevelKeyboardProc(HookCallback);
            _hookId = IntPtr.Zero;
        }

        public bool PinDialogOpen
        {
            get { return _pinDialogOpen; }
            set { _pinDialogOpen = value; }
        }

        public bool IsInstalled
        {
            get { return _hookId != IntPtr.Zero; }
        }

        public bool Install()
        {
            if (_hookId != IntPtr.Zero)
            {
                return true;
            }
            using (Process curProcess = Process.GetCurrentProcess())
            using (ProcessModule curModule = curProcess.MainModule)
            {
                IntPtr moduleHandle = GetModuleHandle(curModule.ModuleName);
                _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, moduleHandle, 0);
            }
            return _hookId != IntPtr.Zero;
        }

        public void Uninstall()
        {
            if (_hookId != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hookId);
                _hookId = IntPtr.Zero;
            }
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                KBDLLHOOKSTRUCT data = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                int vkCode = (int)data.vkCode;

                bool isKeyDown = (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN);
                bool isKeyUp = (msg == WM_KEYUP || msg == WM_SYSKEYUP);

                if (isKeyUp && (vkCode == KeyBlocker.VK_LWIN || vkCode == KeyBlocker.VK_RWIN || vkCode == KeyBlocker.VK_APPS))
                {
                    return (IntPtr)1;
                }

                if (isKeyDown)
                {
                    bool ctrlDown = IsKeyDown(VK_CONTROL);
                    bool shiftDown = IsKeyDown(VK_SHIFT);
                    bool altDown = ((data.flags & LLKHF_ALTDOWN) != 0) || IsKeyDown(VK_MENU);

                    if (_chord.Matches(ctrlDown, altDown, shiftDown, vkCode))
                    {
                        if (_onInstructorChord != null)
                        {
                            _onInstructorChord();
                        }
                        return (IntPtr)1;
                    }

                    if (KeyBlocker.ShouldSuppress(vkCode, altDown, ctrlDown, shiftDown, _pinDialogOpen))
                    {
                        return (IntPtr)1;
                    }
                }
            }
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private static bool IsKeyDown(int vk)
        {
            return (GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        public void Dispose()
        {
            Uninstall();
        }

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
    }
}
