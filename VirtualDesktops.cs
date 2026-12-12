using System.IO;
using System.Runtime.InteropServices;

namespace easyDesktop;

// Minimal wrapper over the undocumented Windows 11 (24H2+) virtual-desktop COM APIs
// (same interfaces used by MScholtes/VirtualDesktop). Everything fails soft:
// IsAvailable=false if this Windows build does not expose them.
internal static class VirtualDesktops
{
    private static readonly Guid CLSID_ImmersiveShell = new("C2F03A33-21F5-47FA-B4BB-156362A2F239");
    private static readonly Guid CLSID_VirtualDesktopManagerInternal = new("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");

    private static IVirtualDesktopManagerInternal? _mgr;
    private static bool _initTried;

    public static bool IsAvailable
    {
        get { Ensure(); return _mgr != null; }
    }

    private static void Ensure()
    {
        if (_initTried) return;
        _initTried = true;
        try
        {
            var shell = (IServiceProvider10)Activator.CreateInstance(Type.GetTypeFromCLSID(CLSID_ImmersiveShell)!)!;
            Guid riid = typeof(IVirtualDesktopManagerInternal).GUID;
            Guid service = CLSID_VirtualDesktopManagerInternal;
            _mgr = (IVirtualDesktopManagerInternal)shell.QueryService(ref service, ref riid);
            Log($"available, count={_mgr.GetCount()}");
        }
        catch (Exception ex)
        {
            _mgr = null;
            Log($"unavailable: {ex.Message}");
        }
    }

    public static void Log(string msg)
    {
        try
        {
            Directory.CreateDirectory(@"C:\tmp");
            File.AppendAllText(@"C:\tmp\vds.log", $"VDESK {DateTimeOffset.Now:HH:mm:ss.fff} {msg}\n");
        }
        catch { }
    }

    public static List<IVirtualDesktop> GetAll()
    {
        var list = new List<IVirtualDesktop>();
        if (!IsAvailable) return list;
        try
        {
            _mgr!.GetDesktops(out var array);
            try
            {
                array.GetCount(out int n);
                for (int i = 0; i < n; i++)
                {
                    Guid iid = typeof(IVirtualDesktop).GUID;
                    array.GetAt(i, ref iid, out object obj);
                    if (obj is IVirtualDesktop d) list.Add(d);
                }
            }
            finally
            {
                Marshal.ReleaseComObject(array);
            }
        }
        catch (Exception ex) { Log($"GetAll failed: {ex.Message}"); }
        return list;
    }

    public static int Count => IsAvailable ? GetAll().Count : -1;

    public static Guid? CurrentId()
    {
        if (!IsAvailable) return null;
        try { return _mgr!.GetCurrentDesktop().GetId(); }
        catch (Exception ex) { Log($"CurrentId failed: {ex.Message}"); return null; }
    }

    public static int CurrentIndex()
    {
        var cur = CurrentId();
        if (cur == null) return -1;
        var all = GetAll();
        for (int i = 0; i < all.Count; i++)
            if (all[i].GetId() == cur.Value) return i;
        return -1;
    }

    [DllImport("api-ms-win-core-winrt-string-l1-1-0.dll")]
    private static extern int WindowsCreateString(string source, uint length, out IntPtr value);

    [DllImport("api-ms-win-core-winrt-string-l1-1-0.dll")]
    private static extern int WindowsDeleteString(IntPtr hstring);

    [DllImport("api-ms-win-core-winrt-string-l1-1-0.dll")]
    private static extern IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out uint length);

    public static string? GetName(IVirtualDesktop d)
    {
        try
        {
            IntPtr hs = d.GetName();
            if (hs == IntPtr.Zero) return "";
            try
            {
                IntPtr buf = WindowsGetStringRawBuffer(hs, out uint len);
                return Marshal.PtrToStringUni(buf, (int)len) ?? "";
            }
            finally { WindowsDeleteString(hs); }
        }
        catch { return null; }
    }

    public static bool SetName(IVirtualDesktop d, string name)
    {
        if (!IsAvailable) return false;
        IntPtr hs = IntPtr.Zero;
        try
        {
            int hr = WindowsCreateString(name, (uint)name.Length, out hs);
            if (hr != 0) { Log($"WindowsCreateString failed hr={hr}"); return false; }
            _mgr!.SetDesktopName(d, hs);
            return true;
        }
        catch (Exception ex) { Log($"SetName('{name}') failed: {ex.Message}"); return false; }
        finally { if (hs != IntPtr.Zero) WindowsDeleteString(hs); }
    }

    public static bool CreateDesktop()
    {
        if (!IsAvailable) return false;
        try { _mgr!.CreateDesktop(); return true; }
        catch (Exception ex) { Log($"CreateDesktop failed: {ex.Message}"); return false; }
    }

    public static bool SwitchTo(IVirtualDesktop d)
    {
        if (!IsAvailable) return false;
        try { _mgr!.SwitchDesktop(d); return true; }
        catch (Exception ex) { Log($"SwitchDesktop failed: {ex.Message}"); return false; }
    }

    public static bool Remove(IVirtualDesktop d, IVirtualDesktop fallback)
    {
        if (!IsAvailable) return false;
        try { _mgr!.RemoveDesktop(d, fallback); return true; }
        catch (Exception ex) { Log($"RemoveDesktop failed: {ex.Message}"); return false; }
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("372E1D3B-38D3-42E4-A15B-8AB2B178F513")]
    internal interface IApplicationView
    {
        void Placeholder();
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("3F07F4BE-B107-441A-AF0F-39D82529072C")]
    internal interface IVirtualDesktop
    {
        bool IsViewVisible(IApplicationView view);
        Guid GetId();
        IntPtr GetName();
        IntPtr GetWallpaperPath();
        bool IsRemote();
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9")]
    internal interface IObjectArray
    {
        void GetCount(out int count);
        void GetAt(int index, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object obj);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("6D5140C1-7436-11CE-8034-00AA006009FA")]
    internal interface IServiceProvider10
    {
        [return: MarshalAs(UnmanagedType.IUnknown)]
        object QueryService(ref Guid service, ref Guid riid);
    }

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("53F5CA0B-158F-4124-900C-057158060B27")]
    internal interface IVirtualDesktopManagerInternal
    {
        int GetCount();
        void MoveViewToDesktop(IApplicationView view, IVirtualDesktop desktop);
        bool CanViewMoveDesktops(IApplicationView view);
        IVirtualDesktop GetCurrentDesktop();
        void GetDesktops(out IObjectArray desktops);
        [PreserveSig] int GetAdjacentDesktop(IVirtualDesktop from, int direction, out IVirtualDesktop desktop);
        void SwitchDesktop(IVirtualDesktop desktop);
        void SwitchDesktopAndMoveForegroundView(IVirtualDesktop desktop);
        IVirtualDesktop CreateDesktop();
        void MoveDesktop(IVirtualDesktop desktop, int nIndex);
        void RemoveDesktop(IVirtualDesktop desktop, IVirtualDesktop fallback);
        IVirtualDesktop FindDesktop(ref Guid desktopid);
        void GetDesktopSwitchIncludeExcludeViews(IVirtualDesktop desktop, out IObjectArray unknown1, out IObjectArray unknown2);
        void SetDesktopName(IVirtualDesktop desktop, IntPtr name);
        void SetDesktopWallpaper(IVirtualDesktop desktop, [MarshalAs(UnmanagedType.HString)] string path);
        void UpdateWallpaperPathForAllDesktops([MarshalAs(UnmanagedType.HString)] string path);
        void CopyDesktopState(IApplicationView pView0, IApplicationView pView1);
        void CreateRemoteDesktop([MarshalAs(UnmanagedType.HString)] string path, out IVirtualDesktop desktop);
        void SwitchRemoteDesktop(IVirtualDesktop desktop, IntPtr switchtype);
        void SwitchDesktopWithAnimation(IVirtualDesktop desktop);
        void GetLastActiveDesktop(out IVirtualDesktop desktop);
        void WaitForAnimationToComplete();
    }
}
