using System;
using System.IO;
using System.Runtime.InteropServices;

namespace AntiDupl.NET.WinForms
{
    internal static class GroupPhotoRecycleBin
    {
        private const uint NoErrorUi = 0x0400;
        private const uint WarnOnPermanentDeletion = 0x4000;
        private const uint RecycleOnDelete = 0x00080000;
        private const uint EarlyFailure = 0x00100000;

        public static bool Move(string path, IntPtr owner)
        {
            FileAttributes attributes = File.GetAttributes(path);
            if ((attributes & FileAttributes.Directory) != 0)
                return false;
            var operation = (IFileOperation)new FileOperation();
            object item = null;
            try
            {
                var shellItem = new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                SHCreateItemFromParsingName(path, IntPtr.Zero, ref shellItem, out item);
                operation.SetOwnerWindow(owner);
                operation.SetOperationFlags(RecycleOnDelete | EarlyFailure | NoErrorUi | WarnOnPermanentDeletion);
                operation.DeleteItem(item, IntPtr.Zero);
                operation.PerformOperations();
                operation.GetAnyOperationsAborted(out bool aborted);
                return !aborted && !File.Exists(path);
            }
            finally
            {
                if (item != null)
                    Marshal.ReleaseComObject(item);
                Marshal.ReleaseComObject(operation);
            }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out object item);

        [ComImport, Guid("3AD05575-8857-4850-9277-11B85BDB8E09")]
        private class FileOperation { }

        // Preserve the native slot order, including methods this caller does not invoke.
        [ComImport, Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOperation
        {
            void Advise();
            void Unadvise();
            void SetOperationFlags(uint flags);
            void SetProgressMessage();
            void SetProgressDialog();
            void SetProperties();
            void SetOwnerWindow(IntPtr owner);
            void ApplyPropertiesToItem();
            void ApplyPropertiesToItems();
            void RenameItem();
            void RenameItems();
            void MoveItem();
            void MoveItems();
            void CopyItem();
            void CopyItems();
            void DeleteItem([MarshalAs(UnmanagedType.Interface)] object item, IntPtr sink);
            void DeleteItems();
            void NewItem();
            void PerformOperations();
            void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
        }
    }
}
