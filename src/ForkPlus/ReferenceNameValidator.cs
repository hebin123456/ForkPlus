namespace ForkPlus
{
	public static class ReferenceNameValidator
	{
		[Null]
		public static string Validate(string referenceName)
		{
			if (string.IsNullOrEmpty(referenceName)) return "Name cannot be empty";
			if (referenceName.EndsWith('/')) return "Name cannot end with '/'";
			if (referenceName.StartsWith('-')) return "Name cannot begin with '-'";
			return ValidateCommon(referenceName);
		}

		// Prefixes such as "feature/" and an empty version tag prefix are valid.
		[Null]
		public static string ValidateGitFlow(string referenceName) =>
			string.IsNullOrEmpty(referenceName) ? null : ValidateCommon(referenceName);

		[Null]
		private static string ValidateCommon(string name)
		{
			foreach (char c in name)
				if (c <= ' ' || c == 127) return "Name cannot contain spaces or control characters";
			if (name.Contains(".lock/", System.StringComparison.Ordinal))
				return "Name components cannot end with '.lock'";
			return EndsWithDot(name) ?? HasTwoConsecutiveDots(name) ?? HasControlASCIICharacters(name)
				?? HasIllegalCharacters(name) ?? HasIllegalSequence(name) ?? HasBackslash(name)
				?? IsAtSymbol(name) ?? StartsWithSlash(name) ?? HasSlashAndDot(name) ?? StartsWithDot(name)
				?? HasSlashAndEndsWithDotLock(name) ?? EndsWithDotLock(name) ?? HasTwoConsecutiveSlashes(name);
		}

		[Null]
		private static string HasTwoConsecutiveDots(string reference)
		{
			if (reference.Contains(".."))
			{
				return "Name cannot contain '..'";
			}
			return null;
		}

		[Null]
		private static string HasTwoConsecutiveSlashes(string reference)
		{
			if (reference.Contains("//"))
			{
				return "Name cannot contain multiple consecutive '/'";
			}
			return null;
		}

		[Null]
		private static string HasControlASCIICharacters(string reference)
		{
			if (reference.Contains("~") || reference.Contains("^") || reference.Contains(":"))
			{
				return "Name cannot contain ASCII control characters '~', '^' or ':'";
			}
			return null;
		}

		[Null]
		private static string HasIllegalCharacters(string reference)
		{
			if (reference.Contains("?") || reference.Contains("*") || reference.Contains("["))
			{
				return "Name cannot contain '?', '*' or '['";
			}
			return null;
		}

		[Null]
		private static string HasIllegalSequence(string reference)
		{
			if (reference.Contains("@{"))
			{
				return "Name cannot contain '@{'";
			}
			return null;
		}

		[Null]
		private static string HasBackslash(string reference)
		{
			if (reference.Contains("\\"))
			{
				return "Name cannot contain '\\'";
			}
			return null;
		}

		[Null]
		private static string IsAtSymbol(string reference)
		{
			if (reference == "@")
			{
				return "Name cannot be the single '@' character";
			}
			return null;
		}

		[Null]
		private static string StartsWithSlash(string reference)
		{
			if (reference.StartsWith("/"))
			{
				return "Name cannot begin with '/'";
			}
			return null;
		}

		[Null]
		private static string HasSlashAndDot(string reference)
		{
			if (reference.Contains("/."))
			{
				return "Name cannot contain '/.'";
			}
			return null;
		}

		[Null]
		private static string HasSlashAndEndsWithDotLock(string reference)
		{
			if (reference.Contains("/") && reference.EndsWith(".lock"))
			{
				return "Name cannot contain '/' and end with '.lock'";
			}
			return null;
		}

		[Null]
		private static string EndsWithDot(string reference)
		{
			if (reference.EndsWith("."))
			{
				return "Name cannot end with '.'";
			}
			return null;
		}

		[Null]
		private static string EndsWithDotLock(string reference)
		{
			if (reference.EndsWith(".lock"))
			{
				return "Name cannot end with '.lock'";
			}
			return null;
		}

		[Null]
		private static string StartsWithDot(string reference)
		{
			if (reference.StartsWith("."))
			{
				return "Name cannot start with '.'";
			}
			return null;
		}
	}
}
