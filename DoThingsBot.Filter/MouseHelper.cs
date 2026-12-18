using System;
using System.Runtime.InteropServices;

namespace DoThingsBot.Filter
{
    internal static class MouseHelper
    {
        [DllImport("user32.dll",
            CharSet = CharSet.Auto,
            SetLastError = true)]
        private static extern bool PostMessage(
            IntPtr hwnd,
            uint msg,
            IntPtr wParam,
            UIntPtr lParam);

        private const uint WM_MOUSEMOVE = 0x0200;
        private const uint WM_LBUTTONDOWN = 0x0201;
        private const uint WM_LBUTTONUP = 0x0202;

        public static void Click(int hwnd, int x, int y)
        {
            Click(new IntPtr(hwnd), x, y);
        }

        public static void Click(IntPtr hwnd, int x, int y)
        {
            if (hwnd == IntPtr.Zero)
                throw new ArgumentException(
                    "Invalid game window.");

            uint loc = (uint)((y * 0x10000) + x);
            UIntPtr point = new UIntPtr(loc);

            bool move = PostMessage(
                hwnd,
                WM_MOUSEMOVE,
                IntPtr.Zero,
                point);

            bool down = PostMessage(
                hwnd,
                WM_LBUTTONDOWN,
                new IntPtr(1),
                point);

            bool up = PostMessage(
                hwnd,
                WM_LBUTTONUP,
                IntPtr.Zero,
                point);

            FilterLog.Write(
                $"[MouseHelper] HWND={hwnd}, " +
                $"X={x}, Y={y}, " +
                $"Move={move}, Down={down}, Up={up}");

            if (!move || !down || !up)
                FilterLog.Write(
                    "[MouseHelper] Mouse simulation failed.");
        }
    }
}