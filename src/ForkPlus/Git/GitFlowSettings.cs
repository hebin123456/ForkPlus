namespace ForkPlus.Git
{
	public class GitFlowSettings
	{
		public string MasterBranch { get; }

		public string DevelopBranch { get; }

		public string FeaturePrefix { get; }

		public string ReleasePrefix { get; }

		public string HotfixPrefix { get; }

		public string VersionTag { get; }

		// Git Flow passes the part after the prefix as a separate positional argument.
		// A valid full ref (for example feature/-x) can still look like a CLI option.
		internal static string ShortName(string fullName, string prefix)
		{
			if (fullName == null || prefix == null || !fullName.StartsWith(prefix, System.StringComparison.Ordinal))
				return null;
			string name = fullName.Substring(prefix.Length);
			return name.Length == 0 || name.StartsWith('-') ? null : name;
		}

		public GitFlowSettings(string masterBranch, string developBranch, string featurePrefix, string releasePrefix, string hotfixPrefix, string versionTag)
		{
			MasterBranch = masterBranch;
			DevelopBranch = developBranch;
			FeaturePrefix = featurePrefix;
			ReleasePrefix = releasePrefix;
			HotfixPrefix = hotfixPrefix;
			VersionTag = versionTag;
		}
	}
}
