using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ForkPlus.Git
{
	/// <summary>
	/// 凭据记忆（Layer D）：跨平台的 HTTP(S) 凭据持久化与"不再询问"偏好。
	/// 设计见 docs/credential-popup-unification.md（Layer D 一节）。
	///
	/// 背景：Layer C 的 <see cref="GcmCompatibleStore"/> 只在 Windows 上生效（Advapi32），
	/// Linux/macOS 的 store/erase 一直是空操作——非 Windows 用户每次 fetch/push 都要
	/// 重输账号密码。本存储补齐该缺口，并落实凭据弹窗记忆语义
	/// （2026-09-14 起"记住密码"与"不再弹出"两档并入同一静默语义）：
	/// - 第一档（默认行为，无勾选框）：自动记住上次输入的账号，host → username 映射，
	///   Username 弹窗预填；
	/// - "记住密码"（显式勾选）：password 非空即"已记住"，credential get / askpass
	///   全链路静默回填（完全不弹窗）；NeverAskAgain 标记不再参与静默命中，仅保留
	///   偏好页开关状态 + 密码被 erase 后的快速失败标记两语义。
	///
	/// 记录按 host（含端口）唯一。请求指定账号时不回填其他账号的密码。密码失效时 git 调 erase
	/// （App IPC mode 5）→ <see cref="ForgetPassword"/> 清密码但保留账号记忆与
	/// "不再询问"标记，下次弹窗仍预填账号。
	///
	/// 持久化：ForkDirectoryPath/credentials.json，FileHelper.AtomicWrite 落盘
	/// （跨设备 rename 安全）。明文密码是已知权衡——Linux 无跨桌面环境统一的
	/// keyring 抽象（libsecret 依赖 D-Bus session，CI/远程环境普遍缺失），
	/// 与 accounts.json 的既有处理一致，依赖用户主目录权限保护。
	/// 线程模型：AskPass IPC 线程（get/erase）与 UI 线程（弹窗/偏好页）并发访问，
	/// 所有变更方法持锁；查询方法返回快照。
	/// </summary>
	public class SavedCredentialStore
	{
		/// <summary>单条已保存凭据（host 唯一）。Password 非空 = 用户勾选过"记住密码"。</summary>
		public class SavedCredential
		{
			public string Host { get; set; }

			[Null]
			public string Username { get; set; }

			[Null]
			public string Password { get; set; }

			public bool NeverAskAgain { get; set; }

			internal bool MatchesUser(string username) =>
				string.IsNullOrEmpty(username) || string.IsNullOrEmpty(Username) ||
				string.Equals(username, Username, StringComparison.Ordinal);

			internal SavedCredential Snapshot() => (SavedCredential)MemberwiseClone();

			public bool HasPassword
			{
				get
				{
					return !string.IsNullOrEmpty(Password);
				}
			}
		}

		// git askpass 的 HTTP(S) 询问格式（git 的 askpass 提示不带尾随空格的变体也兼容；
		// IgnoreCase 兼容个别工具/旧版 git 的大小写差异）：
		//   Username for 'https://example.com':
		//   Password for 'https://user@example.com':
		// 修复（2026-09-15，生产日志实锤的 git-mm 变体）：git-mm 自有询问是
		// 小写 + URL 不带引号，password 变体 userinfo 为空（https://@host/path）：
		//   username for https://codehub-git-codeartsx.rnd.yinwang.com/.../manifest.git
		//   password for https://@codehub-git-codeartsx.rnd.yinwang.com/.../manifest.git
		// 旧解析全部不匹配 → 密码弹窗落兜底分支（无"记住密码"勾选、不写记忆）→ 反复弹。
		private static readonly Regex UsernamePromptRegex = new Regex("^Username for '([^']+)'", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly Regex UsernamePromptBareUrlRegex = new Regex("^Username for (https?://[^\\s']+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly Regex PasswordPromptRegex = new Regex("^Password for '([^']+)'", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private static readonly Regex PasswordPromptBareUrlRegex = new Regex("^Password for (https?://[^\\s']+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

		private readonly object _sync = new object();

		private readonly string _filePath;

		private List<SavedCredential> _entries;

		/// <summary>进程内单例（生产用默认路径；测试经 <see cref="SwapForTests"/> 注入隔离实例）。</summary>
		[Null]
		private static SavedCredentialStore _current;

		private static readonly object CurrentLock = new();

		public static SavedCredentialStore Current
		{
			get
			{
				lock (CurrentLock)
					return _current ??= new SavedCredentialStore(Path.Combine(global::ForkPlus.App.ForkDirectoryPath, "credentials.json"));
			}
		}

		public SavedCredentialStore(string filePath)
		{
			_filePath = filePath ?? throw new ArgumentNullException("filePath");
			_entries = Load();
		}

		/// <summary>测试注入：替换单例并返回旧实例（还原用）。单线程 xUnit collection 下安全。</summary>
		internal static SavedCredentialStore SwapForTests(SavedCredentialStore replacement)
		{
			lock (CurrentLock)
			{
				SavedCredentialStore previous = _current;
				_current = replacement;
				return previous;
			}
		}

		// ============================ 会话级 git-mm 单词提示缓存 ============================
		// git-mm 经 GIT_ASKPASS 的单词提示（"username"/"password"）不带 URL，无法关联
		// host，只能用于同类提示，不得自动转发到带 URL 的请求或写入该主机的凭据。
		private static readonly object _sessionSync = new object();

		[Null]
		private static string _sessionBareUsername;

		[Null]
		private static string _sessionBarePassword;

		public static bool TryGetSessionBareUsername([Null] out string username)
		{
			lock (_sessionSync)
			{
				username = _sessionBareUsername;
				return !string.IsNullOrEmpty(username);
			}
		}

		public static bool TryGetSessionBarePassword([Null] out string password)
		{
			lock (_sessionSync)
			{
				password = _sessionBarePassword;
				return !string.IsNullOrEmpty(password);
			}
		}

		public static void RememberSessionBareUsername([Null] string username)
		{
			if (string.IsNullOrEmpty(username))
			{
				return;
			}
			lock (_sessionSync)
			{
				_sessionBareUsername = username;
			}
		}

		public static void RememberSessionBarePassword([Null] string password)
		{
			if (string.IsNullOrEmpty(password))
			{
				return;
			}
			lock (_sessionSync)
			{
				_sessionBarePassword = password;
			}
		}

		/// <summary>清空 git-mm 无主机询问的会话缓存。</summary>
		internal static void ClearSessionBareCredentials()
		{
			lock (_sessionSync)
			{
				_sessionBareUsername = null;
				_sessionBarePassword = null;
			}
		}

		// ============================ askpass prompt 解析 ============================

		/// <summary>解析 Username 询问（仅 HTTP(S)）。命中时给出 host。支持 git 标准带引号
		/// 与 git-mm 无引号（小写 "username for https://..."）两种格式。</summary>
		public static bool TryParseUsernamePrompt([Null] string prompt, out string host)
		{
			host = null;
			if (string.IsNullOrEmpty(prompt))
			{
				return false;
			}
			Match match = UsernamePromptRegex.Match(prompt);
			if (!match.Success)
			{
				// 修复（2026-09-15）：git-mm 变体——URL 不带引号
				match = UsernamePromptBareUrlRegex.Match(prompt);
			}
			if (!match.Success)
			{
				return false;
			}
			return TryParseCredentialUrl(match.Groups[1].Value, out host, out string _);
		}

		/// <summary>解析 Password 询问（仅 HTTP(S)）。命中时给出 host 与 prompt 携带的 username（可空）。
		/// 支持 git 标准带引号与 git-mm 无引号（"password for https://@host/path"，userinfo 可为空）两种格式。</summary>
		public static bool TryParsePasswordPrompt([Null] string prompt, out string host, [Null] out string username)
		{
			host = null;
			username = null;
			if (string.IsNullOrEmpty(prompt))
			{
				return false;
			}
			Match match = PasswordPromptRegex.Match(prompt);
			if (!match.Success)
			{
				// 修复（2026-09-15）：git-mm 变体——URL 不带引号
				match = PasswordPromptBareUrlRegex.Match(prompt);
			}
			if (!match.Success)
			{
				return false;
			}
			return TryParseCredentialUrl(match.Groups[1].Value, out host, out username);
		}

		private static bool TryParseCredentialUrl(string url, out string host, [Null] out string username)
		{
			host = null;
			username = null;
			// 修复（2026-09-15）：git-mm password 变体的空 userinfo（https://@host/path）——
			// 剥掉空 "@"，统一按无 userinfo 解析（Uri 对空 userinfo 的容忍度不可靠）
			if (url.Contains("://@"))
			{
				url = url.Replace("://@", "://");
			}
			if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri))
			{
				return false;
			}
			if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
			{
				return false;
			}
			if (string.IsNullOrEmpty(uri.Host))
			{
				return false;
			}
			// git credential passes host:port, including an explicitly specified default port.
			ReadOnlySpan<char> authority = url.AsSpan(url.IndexOf("://", StringComparison.Ordinal) + 3);
			int end = authority.IndexOfAny('/', '?', '#');
			if (end >= 0)
				authority = authority[..end];
			var address = authority[(authority.LastIndexOf('@') + 1)..];
			bool explicitPort = address.LastIndexOf(':') > address.LastIndexOf(']') && address[^1] != ':';
			host = explicitPort ? uri.Host + ":" + uri.Port : uri.Host;
			// 修复（2026-09-11，"下次用户名窗口变成之前输过的密码"）：prompt URL 的 userinfo
			// 可能以 `<用户名>:<密码>@host` 携带密文（旧 git / 细粒度 token 链接），
			// 若原样整个存进 Username，下一次 Username 询问就会把 `user:secret` 预填进用户名框
			// （用户感知为"密码串进了用户名窗"）。这里只取第一个 ':' 前的用户名部分，
			// 与 AskPassRequest.SshUserPassword.ParseUsername 的既有解析口径对齐；凭据匹配时还要校验请求指定的账号。
			username = ParseUserInfoUsername(uri.UserInfo);
			return username == null || username.AsSpan().IndexOfAny('\n', '\r', '\0') < 0;
		}

		/// <summary>从 URL userinfo 提取纯用户名：空 → null；含 ':' 时只取冒号前（丢弃密文）。</summary>
		[Null]
		private static string ParseUserInfoUsername([Null] string userInfo)
		{
			if (string.IsNullOrEmpty(userInfo))
			{
				return null;
			}
			int colon = userInfo.IndexOf(':');
			if (colon == 0)
			{
				return null;
			}
			return Uri.UnescapeDataString(colon < 0 ? userInfo : userInfo.Substring(0, colon));
		}

		// ============================ 查询 ============================

		/// <summary>按 host 查条目（快照）。无记录返回 null。</summary>
		[Null]
		public SavedCredential FindEntry([Null] string host, [Null] string username = null)
		{
			if (string.IsNullOrEmpty(host))
			{
				return null;
			}
			lock (_sync)
			{
				var entry = Find(host);
				if (entry == null || !entry.MatchesUser(username))
					return null;
				return entry.Snapshot();
			}
		}

		/// <summary>
		/// "已记住密码"静默命中：password 非空即 credential get / askpass 直接回填，
		/// 完全不弹窗（修复（2026-09-14，"勾了记住密码还不停询问"）：第二档"记住密码"
		/// 与第三档"不再弹出"并入同一静默语义——明文本就落盘，弹窗确认无安全增益，
		/// 反而每次操作都打断用户）。
		/// NeverAskAgain 标记不再参与命中，仅保留两个语义：偏好页开关状态 + 密码被
		/// erase 后的快速失败标记（凭据缺失时不弹窗直接空响应，见
		/// <see cref="ShowAskPassWindowCommand"/>）。仅记账号（第一档）不命中——
		/// 弹窗预填账号。
		/// </summary>
		public bool TryGetSilentCredential([Null] string host, [Null] out string username, [Null] out string password)
		{
			username = null;
			password = null;
			if (string.IsNullOrEmpty(host))
			{
				return false;
			}
			lock (_sync)
			{
				SavedCredential entry = Find(host);
				if (entry == null || !entry.HasPassword)
				{
					return false;
				}
				username = entry.Username;
				password = entry.Password;
				return true;
			}
		}

		/// <summary>偏好设置页展示用：全部条目（按 host 排序的快照）。</summary>
		public List<SavedCredential> GetAll()
		{
			lock (_sync)
			{
				return _entries.OrderBy(e => e.Host, StringComparer.OrdinalIgnoreCase).Select(e => e.Snapshot()).ToList();
			}
		}

		// ============================ 变更（均落盘） ============================

		/// <summary>记住账号（保留已有密码与"不再询问"标记）。</summary>
		public void RememberUsername([Null] string host, [Null] string username)
		{
			if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(username))
			{
				return;
			}
			lock (_sync)
			{
				FindOrCreate(host).Username = username;
				Save();
			}
		}

		/// <summary>记住密码（显式勾选语义：password 非空即已记住）。</summary>
		public void RememberPassword([Null] string host, [Null] string username, [Null] string password)
		{
			if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(password))
			{
				return;
			}
			lock (_sync)
			{
				SavedCredential entry = FindOrCreate(host);
				if (!string.IsNullOrEmpty(username))
				{
					entry.Username = username;
				}
				entry.Password = password;
				Save();
			}
		}

		/// <summary>设置"不再询问"标记（true 时凭据缺失不弹窗、快速失败）。</summary>
		public void SetNeverAsk([Null] string host, bool enabled)
		{
			if (string.IsNullOrEmpty(host))
			{
				return;
			}
			lock (_sync)
			{
				FindOrCreate(host).NeverAskAgain = enabled;
				Save();
			}
		}

		/// <summary>
		/// 偏好设置页整条写入（新增/编辑同源）：账号、密码、"不再弹出"一次性落盘。
		/// 空 username/password 按 null 存（清空语义）；三样皆空的条目直接删除
		/// （等价 Remove），避免垃圾条目堆积。
		/// </summary>
		public void Upsert([Null] string host, [Null] string username, [Null] string password, bool neverAsk)
		{
			if (string.IsNullOrEmpty(host))
			{
				return;
			}
			lock (_sync)
			{
				SavedCredential entry = FindOrCreate(host);
				entry.Username = (string.IsNullOrEmpty(username) ? null : username);
				entry.Password = (string.IsNullOrEmpty(password) ? null : password);
				entry.NeverAskAgain = neverAsk;
				if (entry.Username == null && entry.Password == null && !entry.NeverAskAgain)
				{
					_entries.Remove(entry);
				}
				Save();
			}
		}

		// The editor never contains a saved secret. Preserve the current password
		// only for the same host, under the same lock as authentication failures.
		internal bool TrySaveEdit(string originalHost, string host, string username, string newPassword, bool neverAsk)
		{
			lock (_sync)
			{
				var original = Find(originalHost);
				var target = Find(host);
				if (string.IsNullOrWhiteSpace(host) || (target != null && target != original) ||
					(originalHost != null && original == null))
					return false;
				if (original != null)
				{
					if (original == target)
					{
						if (string.IsNullOrEmpty(newPassword))
							newPassword = original.Password;
						// The switch displays effective silence, including a remembered
						// password. Preserve the separate fail-fast preference on save.
						neverAsk = original.NeverAskAgain;
					}
					else
					{
						if (original.HasPassword && string.IsNullOrEmpty(newPassword))
							return false;
						_entries.Remove(original);
					}
				}
				Upsert(host, username, newPassword, neverAsk);
				return true;
			}
		}

		/// <summary>
		/// erase 联动：密码失效时清密码，保留账号记忆与"不再询问"标记。
		/// 密码与标记皆空且无账号记忆的条目顺手删除，避免垃圾条目堆积。
		/// </summary>
		public void ForgetPassword([Null] string host, string username = null, string rejectedPassword = null, bool askAgain = false)
		{
			if (string.IsNullOrEmpty(host))
			{
				return;
			}
			lock (_sync)
			{
				SavedCredential entry = Find(host);
				if (entry == null || !entry.MatchesUser(username) ||
					(!string.IsNullOrEmpty(rejectedPassword) && entry.Password != rejectedPassword))
				{
					return;
				}
				entry.Password = null;
				if (askAgain)
					entry.NeverAskAgain = false;
				if (!entry.NeverAskAgain && string.IsNullOrEmpty(entry.Username))
				{
					_entries.Remove(entry);
				}
				Save();
			}
		}

		/// <summary>删除单条凭据（偏好设置页"Remove"；下次操作重新弹窗）。</summary>
		public void Remove([Null] string host)
		{
			if (string.IsNullOrEmpty(host))
			{
				return;
			}
			lock (_sync)
			{
				SavedCredential entry = Find(host);
				if (entry != null)
				{
					_entries.Remove(entry);
					Save();
				}
			}
		}

		/// <summary>全局"重新询问"开关：清除全部主机的"不再询问"标记（偏好设置页）。</summary>
		public void ClearAllNeverAsk()
		{
			lock (_sync)
			{
				bool changed = false;
				foreach (SavedCredential entry in _entries)
				{
					if (entry.NeverAskAgain)
					{
						entry.NeverAskAgain = false;
						changed = true;
					}
				}
				if (changed)
				{
					Save();
				}
			}
		}

		/// <summary>
		/// 全局"重新询问"（偏好设置页 Ask Again for All Hosts，2026-09-14 起）：
		/// 清全部密码与"不再询问"标记，保留账号记忆（第一档默认行为不可关）。
		/// 修复（2026-09-14，"勾了记住密码还不停询问"）：静默语义改为"记住密码即静默"
		/// 后，仅清标记（<see cref="ClearAllNeverAsk"/>）不再恢复弹窗——必须连密码一起
		/// 忘掉才真正"重新询问"。清空后变全空的条目顺手删除，避免垃圾条目堆积。
		/// </summary>
		public void ForgetAllPasswords()
		{
			ClearSessionBareCredentials();
			lock (_sync)
			{
				bool changed = false;
				foreach (SavedCredential entry in _entries.ToList())
				{
					if (entry.HasPassword || entry.NeverAskAgain)
					{
						entry.Password = null;
						entry.NeverAskAgain = false;
						changed = true;
					}
					if (entry.Username == null && entry.Password == null && !entry.NeverAskAgain)
					{
						_entries.Remove(entry);
					}
				}
				if (changed)
				{
					Save();
				}
			}
		}

		private SavedCredential Find(string host) =>
			_entries.FirstOrDefault(e => string.Equals(e.Host, host, StringComparison.OrdinalIgnoreCase));

		private SavedCredential FindOrCreate(string host)
		{
			SavedCredential entry = Find(host);
			if (entry == null)
			{
				entry = new SavedCredential
				{
					Host = host
				};
				_entries.Add(entry);
			}
			return entry;
		}

		// ============================ 持久化 ============================

		private List<SavedCredential> Load()
		{
			try
			{
				if (!File.Exists(_filePath))
				{
					return new List<SavedCredential>();
				}
				string content = File.ReadAllText(_filePath);
				JArray array = JsonConvert.DeserializeObject(content) as JArray;
				List<SavedCredential> list = new List<SavedCredential>();
				if (array != null)
				{
					foreach (JObject obj in array.OfType<JObject>())
					{
						SavedCredential entry = new SavedCredential
						{
							Host = (string)obj["Host"],
							Username = (string)obj["Username"],
							Password = (string)obj["Password"],
							NeverAskAgain = (obj["NeverAskAgain"] as JValue)?.Value<bool>() ?? false
						};
						if (!string.IsNullOrEmpty(entry.Host))
						{
							list.Add(entry);
						}
					}
				}
				return list;
			}
			catch (Exception)
			{
				// 文件损坏/占用：按空表起步，写入时覆盖修复（与 ForkPlusSettings.Load 的容错口径一致）
				return new List<SavedCredential>();
			}
		}

		private void Save()
		{
			try
			{
				JArray array = new JArray();
				foreach (SavedCredential entry in _entries.OrderBy((SavedCredential e) => e.Host, StringComparer.OrdinalIgnoreCase))
				{
					array.Add(new JObject
					{
						{
							"Host",
							entry.Host
						},
						{
							"Username",
							string.IsNullOrEmpty(entry.Username) ? JValue.CreateNull() : new JValue(entry.Username)
						},
						{
							"Password",
							string.IsNullOrEmpty(entry.Password) ? JValue.CreateNull() : new JValue(entry.Password)
						},
						{
							"NeverAskAgain",
							new JValue(entry.NeverAskAgain)
						}
					});
				}
				string directory = Path.GetDirectoryName(_filePath);
				if (!string.IsNullOrEmpty(directory))
				{
					Directory.CreateDirectory(directory);
				}
				FileHelper.AtomicWrite(_filePath, array.ToString(Formatting.Indented));
			}
			catch (Exception ex)
			{
				global::ForkPlus.Log.Error("Failed to save credentials.json", ex);
			}
		}
	}
}
