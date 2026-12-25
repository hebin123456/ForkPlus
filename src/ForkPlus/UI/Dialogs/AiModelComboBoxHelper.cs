using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Threading;
using ForkPlus;
using ForkPlus.Accounts.AiServices;
using ForkPlus.Settings;
using ForkPlus.UI.UserControls.Preferences;
using ForkPlus.Utils.Http;

namespace ForkPlus.UI.Dialogs
{
	/// <summary>
	/// AI 窗口右上角模型下拉框的统一逻辑（v3.10.3 收口）。
	/// 原先 AiResultWindowBase 与 AiDevelopmentWindow 各持有一份几乎相同的实现，行为漂移；
	/// 现两处共用：
	/// 1. <see cref="Initialize"/>：先用当前选中模型占位，后台拉取 /v1/models 完整列表后替换填充；
	/// 2. <see cref="HandleSelectionChanged"/>：切换模型时保存设置并回调（窗口自行做状态反馈）。
	/// </summary>
	internal static class AiModelComboBoxHelper
	{
		// 标记已初始化的下拉框。程序填充列表时不要把临时选择写回全局设置。
		private static readonly ConditionalWeakTable<ComboBox, StrongBox<bool>> Updating = new();

		public static void Initialize(ComboBox comboBox, Dispatcher dispatcher)
		{
			if (Updating.TryGetValue(comboBox, out _))
			{
				return;
			}
			var updating = new StrongBox<bool>();
			Updating.Add(comboBox, updating);
			var settings = ForkPlusSettings.Default;
			Populate(settings.AiReviewModels, settings.AiReviewSelectedModel);
			if (!settings.AiReviewAutoFetchModels || !OpenAiService.IsAiReviewConfigured())
			{
				return;
			}

			System.Threading.ThreadPool.QueueUserWorkItem(delegate(object state)
			{
				try
				{
					var result = OpenAiService.CreateFromAiReviewSettings().ListModels();
					if (result.Succeeded && result.Result?.Length > 0)
					{
						dispatcher.Post(() => Populate(result.Result, comboBox.SelectedItem as string));
					}
				}
				catch (Exception ex)
				{
					Log.Warn("Failed to load AI model list: " + ex.Message);
				}
			});

			void Populate(string[] models, string selected)
			{
				updating.Value = true;
				try
				{
					comboBox.Items.Clear();
					var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
					foreach (var model in models ?? Array.Empty<string>())
					{
						if (!string.IsNullOrWhiteSpace(model) && seen.Add(model))
						{
							comboBox.Items.Add(model);
							if (string.Equals(model, selected, StringComparison.OrdinalIgnoreCase))
							{
								comboBox.SelectedIndex = comboBox.Items.Count - 1;
							}
						}
					}
					if (comboBox.SelectedIndex < 0)
					{
						comboBox.Items.Insert(0, string.IsNullOrWhiteSpace(selected)
							? PreferencesLocalization.Current("Select model...") : selected);
						comboBox.SelectedIndex = 0;
					}
				}
				finally
				{
					updating.Value = false;
				}
			}
		}

		/// <summary>切换模型时保存到设置，并回调 onModelChanged 做窗口内反馈（如更新状态栏文字）。</summary>
		public static void HandleSelectionChanged(ComboBox comboBox, Action<string> onModelChanged)
		{
			if (comboBox.SelectedItem == null || (Updating.TryGetValue(comboBox, out var updating) && updating.Value))
			{
				return;
			}
			string selected = (string)comboBox.SelectedItem;
			if (string.IsNullOrWhiteSpace(selected) || selected == PreferencesLocalization.Current("Select model..."))
			{
				return;
			}
			if (!string.Equals(selected, ForkPlusSettings.Default.AiReviewSelectedModel, StringComparison.OrdinalIgnoreCase))
			{
				ForkPlusSettings.Default.AiReviewSelectedModel = selected;
				ForkPlusSettings.Default.Save();
			}
			onModelChanged?.Invoke(selected);
		}
	}
}
