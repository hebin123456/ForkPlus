using System;
using System.Collections;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ForkPlus.UI.Dialogs;
using Xunit;

namespace ForkPlus.Tests
{
	/// <summary>
	/// 5.7.2：初始化 git mm 仓库弹窗「清单分组」多选下拉的 headless 截图证据。
	/// 02：命令预览的 -g 参数为英文逗号无空格连接的多个分组；
	/// 01：下拉弹层里多个 CheckBox 勾选状态。
	/// 存 docs/evidence/e2e/gitmm-multigroup/。
	/// </summary>
	[Collection("HeadlessAvalonia")]
	public class GitMmGroupMultiSelectScreenshotTests
	{
		private const string ModuleDir = "gitmm-multigroup";
		private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

		private static string EvidenceDir()
		{
			string dir = new DirectoryInfo(AppContext.BaseDirectory).Parent?.Parent?.Parent?.Parent?.FullName;
			while (dir != null && !Directory.Exists(Path.Combine(dir, "src", "ForkPlus.Tests")))
			{
				dir = Directory.GetParent(dir)?.FullName;
			}
			string target = Path.Combine(dir, "docs", "evidence", "e2e", ModuleDir);
			Directory.CreateDirectory(target);
			return target;
		}

		private static Type GroupItemType
		{
			get { return typeof(InitGitMmRepositoryWindow).GetNestedType("SelectableGroup", Flags); }
		}

		private static IList SetGroupItems(InitGitMmRepositoryWindow dialog, params string[] groups)
		{
			Type groupType = GroupItemType;
			IList collection = (IList)Activator.CreateInstance(typeof(ObservableCollection<>).MakeGenericType(groupType));
			foreach (string name in groups)
			{
				object item = Activator.CreateInstance(groupType);
				groupType.GetProperty("Name").SetValue(item, name);
				groupType.GetField("OnSelectionChanged").SetValue(item, new Action(delegate
				{
					typeof(InitGitMmRepositoryWindow).GetMethod("SyncGroupTextFromItems", Flags).Invoke(dialog, null);
				}));
				collection.Add(item);
			}
			typeof(InitGitMmRepositoryWindow).GetField("_groupItems", Flags).SetValue(dialog, collection);
			dialog.ManifestGroupComboBox.ItemsSource = (IEnumerable)collection;
			return collection;
		}

		private static string CommandPreviewOf(ForkPlusDialogWindow dialog)
		{
			return dialog.GetVisualDescendants().OfType<TextBlock>()
				.First(t => t.Name == "CommandPreviewTextBlock").Text;
		}

		/// <summary>命令预览：-g 参数为英文逗号无空格连接的多个分组。</summary>
		[Fact]
		public void MultiGroup_CommandPreview_Screenshot()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var dialog = new InitGitMmRepositoryWindow();
				dialog.Show();
				Dispatcher.UIThread.RunJobs();

				dialog.ManifestUrlTextBox.Text = "https://github.com/example/manifest.git";
				dialog.ParentDirectoryTextBox.Text = "/src/workspaces";
				dialog.ManifestFileComboBox.Text = "dependency.xml";
				dialog.ManifestBranchComboBox.Text = "master";
				dialog.ManifestGroupComboBox.Text = "default,team-a,team-c";
				for (int i = 0; i < 4; i++)
				{
					Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
				}

				Assert.Equal("git mm init -u https://github.com/example/manifest.git -m dependency.xml -b master -g default,team-a,team-c",
					CommandPreviewOf(dialog));
				ScreenshotHelper.Snap(dialog, "02-multigroup-command-preview", ModuleDir);
				dialog.Close();
			});
		}

		/// <summary>弹层：多个 CheckBox 勾选状态 + 勾选后文本逗号连接。</summary>
		[Fact]
		public void MultiGroup_DropDown_Screenshot()
		{
			HeadlessAppBootstrap.Run(delegate
			{
				var dialog = new InitGitMmRepositoryWindow();
				dialog.Show();
				Dispatcher.UIThread.RunJobs();

				SetGroupItems(dialog, "default", "team-a", "team-b", "team-c");
				ComboBox combo = dialog.ManifestGroupComboBox;
				combo.IsDropDownOpen = true;
				for (int i = 0; i < 8; i++)
				{
					Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
				}

				Popup popup = combo.GetVisualDescendants().OfType<Popup>().First(p => p.Name == "PART_Popup");
				Assert.True(popup.IsOpen);
				var checkBoxes = popup.Child.GetVisualDescendants().OfType<CheckBox>().ToList();
				Assert.Equal(4, checkBoxes.Count);
				checkBoxes[0].IsChecked = true;
				checkBoxes[1].IsChecked = true;
				checkBoxes[3].IsChecked = true;
				Dispatcher.UIThread.RunJobs(DispatcherPriority.Background);
				Assert.Equal("default,team-a,team-c", combo.Text);

				var rtb = new RenderTargetBitmap(
					new PixelSize(Math.Max(1, (int)Math.Ceiling(popup.Child.Bounds.Width)),
						Math.Max(1, (int)Math.Ceiling(popup.Child.Bounds.Height))));
				rtb.Render(popup.Child);
				rtb.Save(Path.Combine(EvidenceDir(), "01-multigroup-dropdown-checkboxes.png"));
				dialog.Close();
			});
		}
	}
}
