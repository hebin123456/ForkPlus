// v5.6.4：插件自定义后缀绑定、手动优先级覆盖与重置的行为回归。
// 覆盖：用户后缀绑定优先于清单声明；优先级覆盖改变路由顺序；重置恢复清单默认；
// 以及持久化条目（".ext=pluginId" / "pluginId=整数"）的解析容错。
using System.Collections.Generic;
using ForkPlus.Plugins.Abstractions;
using ForkPlus.UI.Plugins;
using Xunit;

namespace ForkPlus.Tests
{
	[Collection("HeadlessAvalonia")]
	public class PluginCustomizationTests
	{
		private sealed class FakePlugin : IDiffViewPlugin
		{
			public string Id { get; }
			public string DisplayNameKey => Id;
			public int Priority { get; }
			public IReadOnlyList<string> FileExtensions { get; }
			public bool CanHandle(DiffViewRequest request) => true;
			public IDiffView CreateView() => null;

			public FakePlugin(string id, int priority, params string[] extensions)
			{
				Id = id;
				Priority = priority;
				FileExtensions = extensions;
			}
		}

		[Fact]
		public void CustomExtension_OverridesDeclaredExtension()
		{
			DiffViewPluginRegistry.Clear();
			try
			{
				var high = new FakePlugin("high", 100, ".foo");
				var low = new FakePlugin("low", 1, ".bar");
				DiffViewPluginRegistry.Register(high);
				DiffViewPluginRegistry.Register(low);

				Assert.Same(high, DiffViewPluginRegistry.ResolveClaimed("x.foo"));

				DiffViewPluginRegistry.BindExtension("foo", "low");
				Assert.Same(low, DiffViewPluginRegistry.ResolveClaimed("x.foo"));
				Assert.Same(low, DiffViewPluginRegistry.ResolveClaimed("x.bar"));
				Assert.Null(DiffViewPluginRegistry.ResolveClaimed("x.baz"));
			}
			finally
			{
				DiffViewPluginRegistry.Clear();
			}
		}

		[Fact]
		public void PriorityOverride_ReordersAndResetRestores()
		{
			DiffViewPluginRegistry.Clear();
			try
			{
				var high = new FakePlugin("high", 100, ".foo");
				var low = new FakePlugin("low", 50, ".foo");
				DiffViewPluginRegistry.Register(high);
				DiffViewPluginRegistry.Register(low);

				Assert.Same(high, DiffViewPluginRegistry.ResolveClaimed("x.foo"));
				Assert.Equal(100, DiffViewPluginRegistry.GetEffectivePriority(high));

				DiffViewPluginRegistry.SetPriorityOverride("low", 200);
				Assert.Same(low, DiffViewPluginRegistry.ResolveClaimed("x.foo"));
				Assert.Equal(200, DiffViewPluginRegistry.GetEffectivePriority(low));
				Assert.Same(low, DiffViewPluginRegistry.GetRegisteredPlugins()[0]);

				DiffViewPluginRegistry.ClearPriorityOverrides();
				Assert.Same(high, DiffViewPluginRegistry.ResolveClaimed("x.foo"));
				Assert.Equal(50, DiffViewPluginRegistry.GetEffectivePriority(low));
			}
			finally
			{
				DiffViewPluginRegistry.Clear();
			}
		}

		[Fact]
		public void Reset_ClearsBindingsAndOverrides()
		{
			DiffViewPluginRegistry.Clear();
			try
			{
				var high = new FakePlugin("high", 100, ".foo");
				var low = new FakePlugin("low", 50, ".bar");
				DiffViewPluginRegistry.Register(high);
				DiffViewPluginRegistry.Register(low);

				DiffViewPluginRegistry.BindExtension(".foo", "low");
				DiffViewPluginRegistry.SetPriorityOverride("low", 200);
				Assert.Same(low, DiffViewPluginRegistry.ResolveClaimed("x.foo"));

				DiffViewPluginRegistry.ClearUserBindings();
				DiffViewPluginRegistry.ClearPriorityOverrides();
				Assert.Same(high, DiffViewPluginRegistry.ResolveClaimed("x.foo"));
				Assert.Empty(DiffViewPluginRegistry.GetUserBindings());
				Assert.Equal(50, DiffViewPluginRegistry.GetEffectivePriority(low));
			}
			finally
			{
				DiffViewPluginRegistry.Clear();
			}
		}

		[Fact]
		public void ParsePersistedEntries_IgnoresMalformed()
		{
			KeyValuePair<string, string>[] extensions = DiffViewPluginLoader.ParseCustomExtensions(
				new[] { ".foo=low", "bad", "=x", ".bar=" });
			Assert.Single(extensions);
			Assert.Equal(".foo", extensions[0].Key);
			Assert.Equal("low", extensions[0].Value);

			KeyValuePair<string, int>[] overrides = DiffViewPluginLoader.ParsePriorityOverrides(
				new[] { "low=200", "x=abc", "bad", "=5", "zero=0" });
			Assert.Equal(2, overrides.Length);
			Assert.Equal("low", overrides[0].Key);
			Assert.Equal(200, overrides[0].Value);
			Assert.Equal("zero", overrides[1].Key);
			Assert.Equal(0, overrides[1].Value);
		}
	}
}
