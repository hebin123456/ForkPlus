using System;
using System.IO;
using ForkPlus.UI.Dialogs;

namespace ForkPlus
{
	public static class TempFileManagerExtensions
	{
		internal const string TagMessageName = "fork-tagMessage.txt";

		// A tag and a Git Flow release can be running in different repositories.
		// Keep each command's message private until that command has finished.
		internal static string WriteTagMessage(this TempFileManager temporary, string message)
		{
			string folder = Directory.CreateTempSubdirectory("forkplus-tag-").FullName;
			temporary.AddDirectoryPath(folder);
			string path = Path.Combine(folder, TagMessageName);
			File.WriteAllText(path, message ?? string.Empty);
			return path;
		}

		[Null]
		public static string CreateTemporaryFile(this TempFileManager tempFileManager, string filePath, MemoryStream fileContent, string suffix)
		{
			string path = Path.GetFileNameWithoutExtension(filePath) + "~" + suffix + Path.GetExtension(filePath);
			string tempFilePath = tempFileManager.GetTempFilePath(path);
			try
			{
				using FileStream stream = new FileStream(tempFilePath, FileMode.Create, FileAccess.Write);
				fileContent?.WriteTo(stream);
			}
			catch (Exception ex)
			{
				Log.Error("Failed to write to '" + tempFilePath + "'", ex);
				new ErrorWindow(ex.ToString()).ShowDialog();
				return null;
			}
			return tempFilePath;
		}
	}
}
