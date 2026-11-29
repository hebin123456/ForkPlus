// v5.6.4：插件自定义后缀绑定、手动优先级覆盖与重置的行为回归。
// 覆盖：用户后缀绑定优先于清单声明；优先级覆盖改变路由顺序；重置恢复清单默认；
// 以及持久化条目（".ext=pluginId" / "pluginId=整数"）的解析容错。
// 注意：只增删本测试专属的假插件与后缀，不调用 Registry.Clear()，避免污染同集合其它用例。
using System;
using System.Collections.Generic;
using System.Linq;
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

		private const string HighId = "test.zcustom.high";
		private const string LowId = "test.zcustom.low";

		private static void Cleanup()
		{
			DiffViewPluginRegistry.Unregister(HighId);
			DiffViewPluginRegistry.Unregister(LowId);
			DiffViewPluginRegistry.UnbindExtension(".zfoo");
			DiffViewPluginRegistry.UnbindExtension(".zbar");
			DiffViewPluginRegistry.ClearPriorityOverride(HighId);
			DiffViewPluginRegistry.ClearPriorityOverride(LowId);
		}

		[Fact]
		public void CustomExtension_OverridesDeclaredExtension()
		{
			try
			{
				var high = new FakePlugin(HighId, 10000, ".zfoo");
				var low = new FakePlugin(LowId, 5000, ".zbar");
				DiffViewPluginRegistry.Register(high);
				DiffViewPluginRegistry.Register(low);

				Assert.Same(high, DiffViewPluginRegistry.ResolveClaimed("x.zfoo"));

				DiffViewPluginRegistry.BindExtension("zfoo", LowId);
				Assert.Same(low, DiffViewPluginRegistry.ResolveClaimed("x.zfoo"));
				Assert.Same(low, DiffViewPluginRegistry.ResolveClaimed("x.zbar"));
				Assert.Null(DiffViewPluginRegistry.ResolveClaimed("x.zbaz"));
			}
			finally
			{
				Cleanup();
			}
		}

		[Fact]
		public void PriorityOverride_ReordersAndResetRestores()
		{
			try
			{
				var high = new FakePlugin(HighId, 10000, ".zfoo");
				var low = new FakePlugin(LowId, 5000, ".zfoo");
				DiffViewPluginRegistry.Register(high);
				DiffViewPluginRegistry.Register(low);

				Assert.Same(high, DiffViewPluginRegistry.ResolveClaimed("x.zfoo"));
				Assert.Equal(10000, DiffViewPluginRegistry.GetEffectivePriority(high));

				DiffViewPluginRegistry.SetPriorityOverride(LowId, 20000);
				Assert.Same(low, DiffViewPluginRegistry.ResolveClaimed("x.zfoo"));
				Assert.Equal(20000, DiffViewPluginRegistry.GetEffectivePriority(low));
				IDiffViewPlugin[] snapshot = DiffViewPluginRegistry.GetRegisteredPlugins();
				int highIndex = Array.FindIndex(snapshot, p => p.Id == HighId);
				int lowIndex = Array.FindIndex(snapshot, p => p.Id == LowId);
				Assert.True(highIndex >= 0 && lowIndex >= 0 && lowIndex < highIndex,
					"手动提高优先级后应排在前面");

				DiffViewPluginRegistry.ClearPriorityOverride(LowId);
				Assert.Same(high, DiffViewPluginRegistry.ResolveClaimed("x.zfoo"));
				Assert.Equal(5000, DiffViewPluginRegistry.GetEffectivePriority(low));
			}
			finally
			{
				Cleanup();
			}
		}

		[Fact]
		public void Reset_ClearsBindingsAndOverrides()
		{
			try
			{
				var high = new FakePlugin(HighId, 10000, ".zfoo");
				var low = new FakePlugin(LowId, 5000, ".zbar");
				DiffViewPluginRegistry.Register(high);
				DiffViewPluginRegistry.Register(low);

				DiffViewPluginRegistry.BindExtension(".zfoo", LowId);
				DiffViewPluginRegistry.SetPriorityOverride(LowId, 20000);
				Assert.Same(low, DiffViewPluginRegistry.ResolveClaimed("x.zfoo"));

				DiffViewPluginRegistry.UnbindExtension(".zfoo");
				DiffViewPluginRegistry.ClearPriorityOverride(LowId);
				Assert.Same(high, DiffViewPluginRegistry.ResolveClaimed("x.zfoo"));
				Assert.Empty(DiffViewPluginRegistry.GetUserBindings().Where(
					b => b.Key == ".zfoo" || b.Value == LowId));
				Assert.Equal(5000, DiffViewPluginRegistry.GetEffectivePriority(low));
			}
			finally
			{
				Cleanup();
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
