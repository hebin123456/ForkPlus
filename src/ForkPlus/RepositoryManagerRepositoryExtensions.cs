namespace ForkPlus
{
	public static class RepositoryManagerRepositoryExtensions
	{
		public static string Name(this RepositoryManager.Repository r)
		{
			return r.Alias ?? PathHelper.GetReadableFileName(r.Path);
		}

		public static string Folder(this RepositoryManager.Repository r, string[] sourceDirs)
		{
			return RepositoryManager.Locate(r.Path, sourceDirs).Folder;
		}
	}
}
