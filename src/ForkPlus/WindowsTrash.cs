using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace ForkPlus
{
	[SupportedOSPlatform("windows")]
	public static class WindowsTrash
	{
		// The legacy SHFileOperation/AllowUndo API can permanently delete items.
		// Require the recycle flag both when scheduling and in the shell callback.
		private const uint RecycleOnDelete = 0x00080000, EarlyFailure = 0x00100000;
		private const uint Silent = 0x4, NoErrorUi = 0x400, AllowUndo = 0x40;
		private const uint RecycleIfPossible = 0x80;

		internal static void Move(string path)
		{
			if (!OperatingSystem.IsWindowsVersionAtLeast(6, 2)) throw new PlatformNotSupportedException();
			var id = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"); // IShellItem
			SHCreateItemFromParsingName(path, IntPtr.Zero, ref id, out var item);
			try
			{
				var operation = (IFileOperation)Activator.CreateInstance(
					Type.GetTypeFromCLSID(new Guid("3ad05575-8857-4850-9277-11b85bdb8e09"), true));
				try
				{
					operation.SetOperationFlags(RecycleOnDelete | AllowUndo | Silent | NoErrorUi | EarlyFailure);
					var sink = new RecycleSink();
					operation.DeleteItem(item, sink);
					operation.PerformOperations();
					operation.GetAnyOperationsAborted(out bool aborted);
					if (aborted || !sink.Recycled) throw new IOException("Recycle Bin unavailable");
				}
				finally { Marshal.FinalReleaseComObject(operation); }
			}
			finally { Marshal.Release(item); }
		}

		[DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
		private static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id, out IntPtr item);

		[ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		private interface IFileOperation
		{
			void Advise();
			void Unadvise();
			void SetOperationFlags(uint flags);
			void SetProgressMessage();
			void SetProgressDialog();
			void SetProperties();
			void SetOwnerWindow();
			void ApplyPropertiesToItem();
			void ApplyPropertiesToItems();
			void RenameItem();
			void RenameItems();
			void MoveItem();
			void MoveItems();
			void CopyItem();
			void CopyItems();
			void DeleteItem(IntPtr item, [MarshalAs(UnmanagedType.Interface)] IFileOperationProgressSink sink);
			void DeleteItems();
			void NewItem();
			void PerformOperations();
			void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
		}

		[ComVisible(true), Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
		public interface IFileOperationProgressSink
		{
			void StartOperations();
			void FinishOperations(int result);
			void PreRenameItem(uint flags, IntPtr item, IntPtr name);
			void PostRenameItem(uint flags, IntPtr item, IntPtr name, int result, IntPtr renamed);
			void PreMoveItem(uint flags, IntPtr item, IntPtr dest, IntPtr name);
			void PostMoveItem(uint flags, IntPtr item, IntPtr dest, IntPtr name, int result, IntPtr moved);
			void PreCopyItem(uint flags, IntPtr item, IntPtr dest, IntPtr name);
			void PostCopyItem(uint flags, IntPtr item, IntPtr dest, IntPtr name, int result, IntPtr copied);
			[PreserveSig] int PreDeleteItem(uint flags, IntPtr item);
			void PostDeleteItem(uint flags, IntPtr item, int result, IntPtr recycled);
			void PreNewItem(uint flags, IntPtr dest, IntPtr name);
			void PostNewItem(uint flags, IntPtr dest, IntPtr name, IntPtr template, uint attributes, int result, IntPtr created);
			void UpdateProgress(uint total, uint completed);
			void ResetTimer();
			void PauseTimer();
			void ResumeTimer();
		}

		[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
		public sealed class RecycleSink : IFileOperationProgressSink
		{
			internal bool Recycled { get; private set; }
			public int PreDeleteItem(uint flags, IntPtr item) =>
				(flags & RecycleIfPossible) != 0 ? 0 : unchecked((int)0x80004004); // E_ABORT
			public void PostDeleteItem(uint flags, IntPtr item, int result, IntPtr recycled) =>
				Recycled = result >= 0 && recycled != IntPtr.Zero;
			public void StartOperations() { }
			public void FinishOperations(int result) { }
			public void PreRenameItem(uint flags, IntPtr item, IntPtr name) { }
			public void PostRenameItem(uint flags, IntPtr item, IntPtr name, int result, IntPtr renamed) { }
			public void PreMoveItem(uint flags, IntPtr item, IntPtr dest, IntPtr name) { }
			public void PostMoveItem(uint flags, IntPtr item, IntPtr dest, IntPtr name, int result, IntPtr moved) { }
			public void PreCopyItem(uint flags, IntPtr item, IntPtr dest, IntPtr name) { }
			public void PostCopyItem(uint flags, IntPtr item, IntPtr dest, IntPtr name, int result, IntPtr copied) { }
			public void PreNewItem(uint flags, IntPtr dest, IntPtr name) { }
			public void PostNewItem(uint flags, IntPtr dest, IntPtr name, IntPtr template, uint attributes, int result, IntPtr created) { }
			public void UpdateProgress(uint total, uint completed) { }
			public void ResetTimer() { }
			public void PauseTimer() { }
			public void ResumeTimer() { }
		}
	}
}
