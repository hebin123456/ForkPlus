using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace ForkPlus
{
	/// <summary>
	/// Keep Git and its descendants on ForkPlus AskPass. Git forwards -c via
	/// GIT_CONFIG_PARAMETERS, while launchers that drop it can still inherit
	/// GIT_CONFIG_COUNT. Never change the user's persistent Git configuration.
	/// </summary>
	public static class GitCredentialEnv
	{
		public static readonly string GitAskPassKey = "GIT_ASKPASS";

		public static readonly string TerminalPromptKey = "GIT_TERMINAL_PROMPT";

		public static readonly string ConfigCountKey = "GIT_CONFIG_COUNT";

		/// <summary>
		/// 解析现有 GIT_CONFIG_COUNT。非正整数/解析失败/为 null 一律视为 0
		/// （git 对非法 COUNT 的行为是从 0 重新计数，这里与 git 的容错口径对齐）。
		/// </summary>
		public static int ParseConfigCount([Null] string rawCount)
		{
			if (int.TryParse(rawCount, out int count) && count > 0)
			{
				return count;
			}
			return 0;
		}

		// Git classifies helper values BEFORE parsing shell quotes. A quoted absolute
		// path alone is interpreted as the name of a git-credential-* subcommand.
		// The ! form runs a shell command. Quote the executable as one literal word.
		internal static string HelperCommand(string path)
		{
			if (OperatingSystem.IsWindows())
				path = PathHelper.NormalizeUnix(path);
			return "!'" + path.Replace("'", "'\\''") + "'";
		}

		public static (string, string)[] BuildAllPairs(int startIndex)
		{
			return new (string, string)[]
			{
				(GitAskPassKey, App.ForkCredentialHelperPath),
				(TerminalPromptKey, "0"),
				// Some external tools explicitly invoke GCM or rebuild their helper
				// list. Suppress GCM's UI without disabling ForkPlus's own askpass.
				("GCM_INTERACTIVE", "never"),
				("GCM_GUI_PROMPT", "false"),
				(ConfigCountKey, (startIndex + 2).ToString()),
				("GIT_CONFIG_KEY_" + startIndex, "credential.helper"),
				("GIT_CONFIG_VALUE_" + startIndex, ""),
				("GIT_CONFIG_KEY_" + (startIndex + 1), "credential.helper"),
				("GIT_CONFIG_VALUE_" + (startIndex + 1), App.CredentialHelperCommand)
			};
		}

		/// <summary>
		/// 把 Layer B 注入应用到 ProcessStartInfo 的环境字典。
		/// 读取时机很重要：必须在调用方 additionalEnv 应用之后调用，这样字典里
		/// GIT_CONFIG_COUNT 已是"父环境 + additionalEnv"合并后的值，我们的条目
		/// 顺延编号不覆盖既有注入。
		/// </summary>
		public static void ApplyToProcessStartInfo(ProcessStartInfo processStartInfo)
		{
			// 环境字典的索引器对缺失键抛 KeyNotFoundException——干净进程环境（CI runner
			// 即如此，无 GIT_CONFIG_COUNT）必须先 ContainsKey；ParseConfigCount(null) 视为 0。
			// 注：EnvironmentVariables 是 StringDictionary（老的非泛型类型，无 TryGetValue，
			// cb81dc1 的 CI 实证 CS1061），只能 ContainsKey + 索引器两段式。
			// 首次 CI 全量跑实证：此处的 KeyNotFoundException 会让所有 psi 路径的 git 请求
			// 整体失败，E2E 用例连锁红（109 项）。
			string rawCount = processStartInfo.EnvironmentVariables.ContainsKey(ConfigCountKey)
				? processStartInfo.EnvironmentVariables[ConfigCountKey]
				: null;
			int startIndex = ParseConfigCount(rawCount);
			(string, string)[] pairs = BuildAllPairs(startIndex);
			for (int i = 0; i < pairs.Length; i++)
			{
				processStartInfo.EnvironmentVariables[pairs[i].Item1] = pairs[i].Item2;
			}
		}

		/// <summary>
		/// 从 Bt 场景的平铺 env 键值数组（[k0,v0,k1,v1,...]）尾部扫描 GIT_CONFIG_COUNT。
		/// 数组是"父环境之上的增量覆盖集"，尾部（调用方 additionalEnv）优先生效；
		/// 数组里没有时回退到当前进程环境（父环境的基底）。
		/// </summary>
		public static int FindConfigCount(List<string> flatEnv)
		{
			for (int i = flatEnv.Count - 2; i >= 0; i -= 2)
			{
				if (flatEnv[i] == ConfigCountKey)
				{
					return ParseConfigCount(flatEnv[i + 1]);
				}
			}
			return ParseConfigCount(Environment.GetEnvironmentVariable(ConfigCountKey));
		}
	}
}
