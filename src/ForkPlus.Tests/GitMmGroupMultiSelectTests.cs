using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.UI.Dialogs;
using Xunit;

namespace ForkPlus.Tests
{
	/// <summary>
	/// 5.7.2：初始化 git mm 仓库弹窗的「清单分组」从单选改为多选。
	/// 勾选多个分组后，ComboBox.Text 与最终 -g 参数都用英文逗号无空格连接
	/// （default,team-a,team-b）；同时保留手动输入逗号分隔文本的兼容路径。
	/// 私有状态通过反射驱动，避免依赖真实 manifest 仓库克隆。
	/// </summary>
	[Collection("HeadlessAvalonia")]
	public class GitMmGroupMultiSelectTests
	{
		private static readonly BindingFlags InstanceNonPublic = BindingFlags.Instance | BindingFlags.NonPublic;

		private sealed class GroupSpec
		{
			public string Name;
			public bool Checked;
			public GroupSpec(string name, bool isChecked)
			{
				Name = name;
				Checked = isChecked;
			}
		}

		private static Type GroupItemType
		{
			get { return typeof(InitGitMmRepositoryWindow).GetNestedType("SelectableGroup", InstanceNonPublic); }
		}

		private static object Invoke(InitGitMmRepositoryWindow dialog, string method)
		{
			return typeof(InitGitMmRepositoryWindow).GetMethod(method, InstanceNonPublic).Invoke(dialog, null);
		}

		private static IList SetGroupItems(InitGitMmRepositoryWindow dialog, params GroupSpec[] specs)
		{
			Type groupType = GroupItemType;
			Type collectionType = typeof(ObservableCollection<>).MakeGenericType(groupType);
			IList collection = (IList)Activator.CreateInstance(collectionType);
			foreach (GroupSpec spec in specs)
			{
				object item = Activator.CreateInstance(groupType);
				groupType.GetProperty("Name").SetValue(item, spec.Name);
				// 挂上数据源回调，模拟生产代码里 LoadGroupsForSelectedManifest 的接线
				groupType.GetField("OnSelectionChanged").SetValue(item, new Action(delegate { Invoke(dialog, "SyncGroupTextFromItems"); }));
				groupType.GetProperty("IsChecked").SetValue(item, spec.Checked);
				collection.Add(item);
			}
			typeof(InitGitMmRepositoryWindow).GetField("_groupItems", InstanceNonPublic).SetValue(dialog, collection);
			dialog.ManifestGroupComboBox.ItemsSource = (IEnumerable)collection;
			return collection;
		}

		private static string CommandPreviewOf(InitGitMmRepositoryWindow dialog)
		{
			return dialog.GetVisualDescendants().OfType<TextBlock>()
				.First(t => t.Name == "CommandPreviewTextBlock").Text;
		}

		[Fact]
		public void MultiGroup_CommandPreview_JoinsWithCommaNoSpaces()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var dialog = new InitGitMmRepositoryWindow();
				dialog.Show();
				Dispatcher.UIThread.RunJobs();

				dialog.ManifestUrlTextBox.Text = "http://example.com/manifest.git";
				dialog.ParentDirectoryTextBox.Text = "/tmp/fpe2e_gitmm_multigroup";
				dialog.ManifestFileComboBox.Text = string.Empty;
				dialog.ManifestBranchComboBox.Text = string.Empty;
				dialog.ManifestGroupComboBox.Text = "default,team-a,team-b";
				Dispatcher.UIThread.RunJobs();

				string preview = CommandPreviewOf(dialog);
				Assert.Equal("git mm init -u http://example.com/manifest.git -m dependency.xml -b master -g default,team-a,team-b", preview);
				Assert.DoesNotContain(", ", preview);
				dialog.Close();
			});
		}

		[Fact]
		public void MultiGroup_CheckedGroups_JoinWithCommaNoSpaces()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var dialog = new InitGitMmRepositoryWindow();
				dialog.Show();
				Dispatcher.UIThread.RunJobs();

				SetGroupItems(dialog,
					new GroupSpec("default", true),
					new GroupSpec("team-a", true),
					new GroupSpec("team-b", false));
				Invoke(dialog, "SyncGroupTextFromItems");
				Dispatcher.UIThread.RunJobs();

				Assert.Equal("default,team-a", dialog.ManifestGroupComboBox.Text);
				dialog.Close();
			});
		}

		[Fact]
		public void MultiGroup_TextInput_SetsCheckedFlags()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var dialog = new InitGitMmRepositoryWindow();
				dialog.Show();
				Dispatcher.UIThread.RunJobs();

				IList items = SetGroupItems(dialog,
					new GroupSpec("default", false),
					new GroupSpec("team-a", false),
					new GroupSpec("team-b", false));
				dialog.ManifestGroupComboBox.Text = "default,team-b";
				Invoke(dialog, "ApplyGroupItemsFromText");
				Dispatcher.UIThread.RunJobs();

				Assert.Equal(3, items.Count);
				Assert.True((bool)GroupItemType.GetProperty("IsChecked").GetValue(items[0]));
				Assert.False((bool)GroupItemType.GetProperty("IsChecked").GetValue(items[1]));
				Assert.True((bool)GroupItemType.GetProperty("IsChecked").GetValue(items[2]));
				dialog.Close();
			});
		}

		/// <summary>
		/// 真实 UI 交互：打开下拉后点两个 CheckBox，验证下拉保持打开、文本逗号连接。
		/// 这是多选能否真正用起来的关键——若不在 PointerPressed 标记 Handled，
		/// ComboBoxItem 会把点击当成单选并且立刻关闭弹层，无法连续勾选。
		/// </summary>
		[Fact]
		public void MultiGroup_DropDown_StaysOpenAndAccumulatesClicks()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var dialog = new InitGitMmRepositoryWindow();
				dialog.Show();
				Dispatcher.UIThread.RunJobs();

				IList items = SetGroupItems(dialog,
					new GroupSpec("default", false),
					new GroupSpec("team-a", false),
					new GroupSpec("team-b", false));
				// 先同步文本为全空（当前无勾选）
				Invoke(dialog, "SyncGroupTextFromItems");
				Dispatcher.UIThread.RunJobs();

				ComboBox combo = dialog.ManifestGroupComboBox;
				combo.IsDropDownOpen = true;
				Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);

				Popup popup = combo.GetVisualDescendants().OfType<Popup>().First(p => p.Name == "PART_Popup");
				Assert.True(popup.IsOpen, "下拉应打开");
				// 弹层内容挂独立 PopupRoot，经 popup.Child 查视觉后代
				var checkBoxes = popup.Child.GetVisualDescendants().OfType<CheckBox>().ToList();
				Assert.Equal(3, checkBoxes.Count);
				Assert.Equal("default", checkBoxes[0].Content as string);

				// PointerPressed 打到 CheckBox 不应关闭下拉（这是多选能连续勾选的关键）。
				// headless 下 Button 内建 click 依赖 IsPointerOver 悬停态，pointer 模拟不保证 toggle，
				// 故只断言"不关下拉"；勾选→文本的同步用直接置 IsChecked 验证（见下）。
				ClickCheckBox(checkBoxes[0], dialog);
				Assert.True(combo.IsDropDownOpen, "点第一个分组后下拉应保持打开（可继续多选）");

				// 勾选第一、第三个分组（模拟连续多选的结果），验证双向绑定 + 文本逗号同步
				checkBoxes[0].IsChecked = true;
				checkBoxes[2].IsChecked = true;
				Dispatcher.UIThread.RunJobs();

				Assert.True(combo.IsDropDownOpen, "多选过程中下拉应保持打开");
				Assert.True((bool)GroupItemType.GetProperty("IsChecked").GetValue(items[0]));
				Assert.True((bool)GroupItemType.GetProperty("IsChecked").GetValue(items[2]));
				Assert.Equal("default,team-b", combo.Text);
				Assert.DoesNotContain(", ", combo.Text);
				dialog.Close();
			});
		}

		private static void ClickCheckBox(CheckBox checkBox, Window root)
		{
			var pointer = new Avalonia.Input.Pointer(Avalonia.Input.Pointer.GetNextFreeId(), PointerType.Mouse, true);
			var props = new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
			var pressed = new PointerPressedEventArgs(checkBox, pointer, root, new Point(4, 4),
				(ulong)Environment.TickCount64, props, KeyModifiers.None);
			checkBox.RaiseEvent(pressed);
			var released = new PointerReleasedEventArgs(checkBox, pointer, root, new Point(4, 4),
				(ulong)Environment.TickCount64,
				new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased),
				KeyModifiers.None, MouseButton.Left);
			checkBox.RaiseEvent(released);
			Dispatcher.UIThread.RunJobs();
		}

		[Fact]
		public void MultiGroup_CommaInput_TrimsAndDeduplicates()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var dialog = new InitGitMmRepositoryWindow();
				dialog.Show();
				Dispatcher.UIThread.RunJobs();

				SetGroupItems(dialog,
					new GroupSpec("default", false),
					new GroupSpec("team-a", false));
				dialog.ManifestGroupComboBox.Text = " default , team-a , default ";
				Invoke(dialog, "ApplyGroupItemsFromText");
				Invoke(dialog, "SyncGroupTextFromItems");
				Dispatcher.UIThread.RunJobs();

				Assert.Equal("default,team-a", dialog.ManifestGroupComboBox.Text);
				dialog.Close();
			});
		}
	}
}
