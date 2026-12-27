using System;
using System.IO;
using System.Runtime.InteropServices;

namespace PushUps
{
    /// <summary>
    /// The normal Windows "choose a folder" window. .NET Framework only offers the old tree view,
    /// so this talks to Windows directly. The interfaces below are copied from its documentation:
    /// the order of the methods matters, even of those that are never called.
    /// </summary>
    static class FolderPicker
    {
        const uint PickFolders = 0x20, RealFoldersOnly = 0x40, FullPath = 0x80058000;

        /// <summary>Returns the chosen folder, or null if the person cancelled.</summary>
        public static string Ask(IntPtr owner, string title, string startAt)
        {
            var dialog = (IFileDialog)new FileOpenDialog();
            try
            {
                dialog.GetOptions(out uint options);
                dialog.SetOptions(options | PickFolders | RealFoldersOnly);
                dialog.SetTitle(title);

                var start = ClosestExisting(startAt);
                var shellItem = typeof(IShellItem).GUID;
                if (start != null && SHCreateItemFromParsingName(start, IntPtr.Zero, ref shellItem, out var item) == 0)
                    dialog.SetFolder(item);

                if (dialog.Show(owner) != 0) return null;
                dialog.GetResult(out var result);
                result.GetDisplayName(FullPath, out var path);
                return path;
            }
            finally
            {
                Marshal.ReleaseComObject(dialog);
            }
        }

        /// <summary>The suggested folder may not exist yet, so open the nearest one above it that does.</summary>
        static string ClosestExisting(string folder)
        {
            while (folder != null && !Directory.Exists(folder)) folder = Path.GetDirectoryName(folder);
            return folder;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid type, out IShellItem item);

        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        class FileOpenDialog { }

        [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(uint count, IntPtr types);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid type, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }
    }
}
