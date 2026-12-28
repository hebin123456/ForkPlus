using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using System.Threading.Tasks;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Git.Commands;
using ForkPlus.Settings;
using ForkPlus.UI.Controls;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Utils.Http;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;

namespace ForkPlus.UI.Dialogs
{
	/// <summary>
	/// v3.9.0：AI 结果窗口基类。封装 ModelComboBox 初始化/切换等共享逻辑。
	/// AiTextResultWindow / AiCodeReviewWindow / AiCommitComposerWindow 继承此类。
	/// CSS 读取和 Markdown→HTML 转换委托给 AiStreamingWebView 静态方法，与 AiDevelopmentWindow 共用。
	/// </summary>
	public abstract class AiResultWindowBase : CustomWindow
	{
		internal abstract AiTaskHeader HeaderBar { get; }
		internal ComboBox ModelComboBox => HeaderBar.ModelComboBox;
		internal Button CopyButton => HeaderBar.CopyButton;

		protected async Task CopyResultAsync(string markdown)
		{
			if (string.IsNullOrWhiteSpace(markdown) || Clipboard == null) return;
			try
			{
				await Clipboard.SetTextAsync(markdown);
				if (IsVisible && !HeaderBar.StatusProgressBar.IsVisible)
					StatusTextBlock.Text = PreferencesLocalization.Current("Copied to clipboard");
			}
			catch (Exception ex)
			{
				Log.Warn("Copy to clipboard failed: " + ex.Message);
				if (IsVisible && !HeaderBar.StatusProgressBar.IsVisible)
					StatusTextBlock.Text = PreferencesLocalization.Current("Could not copy the result.");
			}
		}

		internal Button StopButton => HeaderBar.StopButton;
		internal Button RetryButton => HeaderBar.RetryButton;
		internal TextBlock TitleTextBlock => HeaderBar.TitleTextBlock;
		internal TextBlock StatusTextBlock => HeaderBar.StatusTextBlock;

		// ── ModelComboBox 共享逻辑（v3.10.3 委托 AiModelComboBoxHelper，与 AiDevelopmentWindow 共用） ──

		/// <summary>初始化模型下拉框。先用当前选中模型占位，再后台拉取完整列表。</summary>
		protected void InitializeModelComboBox()
		{
			ModelComboBox.SelectionChanged -= ModelComboBox_SelectionChanged;
			ModelComboBox.SelectionChanged += ModelComboBox_SelectionChanged;
			AiModelComboBoxHelper.Initialize(ModelComboBox, Dispatcher);
		}

		/// <summary>切换模型时保存到设置。子类可 override OnModelChanged 做额外反馈。</summary>
		protected void ModelComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
		{
			AiModelComboBoxHelper.HandleSelectionChanged(ModelComboBox, OnModelChanged);
		}

		/// <summary>模型切换后的回调，子类可 override 做额外反馈（如更新状态栏文字）。</summary>
		protected virtual void OnModelChanged(string selected)
		{
			StatusTextBlock.Text = PreferencesLocalization.FormatCurrent("Model switched to: {0}", selected);
		}

		// ── CSS / Markdown 共享逻辑（委托给 AiStreamingWebView 静态方法，v3.9.0 统一收口） ──

		/// <summary>读取 md-ai-output.css 嵌入资源（委托 AiStreamingWebView.GetCss）。</summary>
		protected static string GetCss()
		{
			return AiStreamingWebView.GetCss();
		}

		/// <summary>Markdown → HTML（委托 AiStreamingWebView.ConvertMarkdownToHtml）。</summary>
		protected static GitCommandResult<string> ConvertMarkdownToHtml(string markdown)
		{
			return AiStreamingWebView.ConvertMarkdownToHtml(markdown);
		}
	}
}
