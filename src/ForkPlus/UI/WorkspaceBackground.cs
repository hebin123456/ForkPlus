using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace ForkPlus.UI
{
	internal static class WorkspaceBackground
	{
		// Store a private copy, never reload a path supplied by imported settings.
		internal static string Location => Path.Combine(App.ForkDirectoryPath, "workspace-background.image");

		internal static (Bitmap Image, byte[] Bytes) Read(string path)
		{
			using var input = File.OpenRead(path);
			if (input.Length is <= 0 or > 16 * 1024 * 1024)
				throw new InvalidDataException("Image exceeds 16 MiB.");
			byte[] bytes = new byte[(int)input.Length];
			input.ReadExactly(bytes);
			using var codec = SKCodec.Create(new MemoryStream(bytes, false));
			if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp)
				|| (long)codec.Info.Width * codec.Info.Height > 32000000 || codec.Info.Width > 16384 || codec.Info.Height > 16384)
				throw new InvalidDataException("Unsupported image or dimensions.");
			using var stream = new MemoryStream(bytes, false);
			Bitmap bitmap = codec.Info.Width >= codec.Info.Height
				? Bitmap.DecodeToWidth(stream, Math.Min(2560, codec.Info.Width))
				: Bitmap.DecodeToHeight(stream, Math.Min(2560, codec.Info.Height));
			return (bitmap ?? throw new InvalidDataException("Invalid image."), bytes);
		}

		internal static void Store(string path, byte[] bytes)
		{
			if (bytes == null)
			{
				if (File.Exists(path)) File.Delete(path);
				return;
			}
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string temp = path + "." + Guid.NewGuid().ToString("N");
			try
			{
				File.WriteAllBytes(temp, bytes);
				File.Move(temp, path, overwrite: true);
			}
			finally { File.Delete(temp); }
		}

		// Only the flat workspace surfaces expose the image. Editor, selection,
		// popup and input brushes retain their own theme colors.
		internal static void SetSurfaces(Control workspace, bool enabled)
		{
			foreach (string key in new[] { "WorkspaceSurface", "WorkspaceFrame", "WorkspaceCanvas", "Sidebar.Static.Background",
				"FallbackBackgroundBrush", "ListBox.Static.Background", "TreeView.Static.Background",
				"TreeViewItem.Static.Background", "Item.Static.Background" })
			{
				if (enabled) workspace.Resources[key] = Brushes.Transparent;
				else workspace.Resources.Remove(key);
			}
		}
	}
}
