using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ForkPlus.AutoUpdater
{
	/// <summary>
	/// 更新包下载：HttpClient 流式下载到临时 zip 文件，回调字节级进度，
	/// 带重试（网络抖动 / GitHub release CDN 偶发中断）。先走系统代理默认
	/// （与主程序 UpdateChecker 的直连优先相反：下载大文件走代理更稳，
	/// 且检测阶段已经证明直连可达与否——此处从简，HttpClient 默认 UseProxy=true
	/// 即跟随系统代理，无代理环境同样直连可达）。
	/// </summary>
	internal sealed class UpdateDownloader
	{
		/// <summary>下载进度节流：两次回调之间的最小间隔（避免高频管道写压垮 UI）。</summary>
		internal static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(150);

		private readonly string _url;

		private readonly string _destinationZipPath;

		private readonly long _minimumBytes;

		public UpdateDownloader(string url, string destinationZipPath, long minimumBytes)
		{
			_url = url;
			_destinationZipPath = destinationZipPath;
			_minimumBytes = minimumBytes;
		}

		/// <summary>下载完成后的 zip 文件路径。</summary>
		public string ZipPath => _destinationZipPath;

		/// <summary>
		/// 执行下载。onProgress(received, total)：total 为 -1 时服务器未给 Content-Length
		///（进度条转不确定模式）。成功返回 true 并把文件落在 ZipPath。
		/// </summary>
		public bool Download(Action<long, long> onProgress, CancellationToken cancellation, int maxAttempts)
		{
			using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
			string partial = _destinationZipPath + "." + Guid.NewGuid().ToString("N") + ".part";
			int attempts = Math.Max(1, maxAttempts);
			Exception lastError = null;
			for (int attempt = 1; attempt <= attempts; attempt++)
			{
				if (cancellation.IsCancellationRequested) return false;
				try
				{
					DownloadOnceAsync(client, partial, onProgress, cancellation).GetAwaiter().GetResult();
					cancellation.ThrowIfCancellationRequested();
					File.Move(partial, _destinationZipPath, overwrite: true);
					return true;
				}
				catch (Exception ex)
				{
					if (cancellation.IsCancellationRequested) return false;
					lastError = ex;
				}
				finally
				{
					try { File.Delete(partial); }
					catch (IOException) { }
					catch (UnauthorizedAccessException) { }
				}
				if (attempt < attempts && cancellation.WaitHandle.WaitOne(Math.Min(500 * attempt, 5000)))
					return false;
			}
			throw new InvalidOperationException("Download failed after " + attempts + " attempts: " + lastError?.Message, lastError);
		}

		private async Task DownloadOnceAsync(HttpClient client, string partial, Action<long, long> onProgress, CancellationToken cancellation)
		{
			using var response = await client.GetAsync(_url, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
			response.EnsureSuccessStatusCode();
			long total = response.Content.Headers.ContentLength ?? -1L;
			if (total >= 0 && total < _minimumBytes)
				throw new HttpRequestException("Downloaded payload too small (" + total + " bytes), expected at least " + _minimumBytes);
			string directory = Path.GetDirectoryName(_destinationZipPath);
			if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

			// With ResponseHeadersRead, HttpClient.Timeout stops covering the request
			// after the headers. Bound idle time while allowing long, active downloads.
			using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
			using var source = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
			using var target = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None);
			byte[] buffer = new byte[81920];
			long received = 0;
			DateTime nextReportAt = DateTime.UtcNow;
			while (true)
			{
				idle.CancelAfter(TimeSpan.FromMinutes(2));
				int read = await source.ReadAsync(buffer.AsMemory(), idle.Token).ConfigureAwait(false);
				if (read == 0) break;
				target.Write(buffer, 0, read);
				received += read;
				DateTime now = DateTime.UtcNow;
				if (now >= nextReportAt)
				{
					nextReportAt = now + ProgressInterval;
					onProgress?.Invoke(received, total);
				}
			}
			if (received < _minimumBytes || (total >= 0 && received != total))
				throw new HttpRequestException("Download incomplete (" + received + " bytes)");
			onProgress?.Invoke(received, total);
		}
	}
}
