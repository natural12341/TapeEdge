using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace Tape {
static class Surface {
    [StructLayout(LayoutKind.Sequential)] struct Policy { public int kind, flags, tint, animation; }
    [StructLayout(LayoutKind.Sequential)] struct Data { public int id; public IntPtr ptr; public int size; }
    [StructLayout(LayoutKind.Sequential, Pack=1)] struct Blend { public byte op,flags,alpha,format; }
    [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(IntPtr h,ref Data d);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dc,ref Point p,ref Size size,IntPtr src,ref Point origin,int key,ref Blend blend,int flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    public static bool Blur(IntPtr hwnd,int kind) {
        var policy = new Policy {kind=kind,tint=kind==3?0:0x01000000,flags=0};
        var d=new Data { id=19,size=Marshal.SizeOf(policy) };
        d.ptr=Marshal.AllocHGlobal(d.size);
        try {
            Marshal.StructureToPtr(policy,d.ptr,false);
            return SetWindowCompositionAttribute(hwnd,ref d);
        } catch { return false; }
        finally { Marshal.FreeHGlobal(d.ptr); }
    }
    public static void Paint(Form f, Bitmap image) {
        var dc=GetDC(IntPtr.Zero);
        var mem=CreateCompatibleDC(dc);
        IntPtr bmp=IntPtr.Zero,old=IntPtr.Zero;
        try {
            bmp=image.GetHbitmap(Color.FromArgb(0));
            old=SelectObject(mem,bmp);
            var p=f.Location; var s=image.Size; var zero=Point.Empty;
            var blend=new Blend {alpha=255,format=1};
            if (!UpdateLayeredWindow(f.Handle,dc,ref p,ref s,mem,ref zero,0,ref blend,2))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        } finally {
            if (old!=IntPtr.Zero) SelectObject(mem,old);
            if (bmp!=IntPtr.Zero) DeleteObject(bmp);
            DeleteDC(mem); ReleaseDC(IntPtr.Zero,dc);
        }
    }
}
}

