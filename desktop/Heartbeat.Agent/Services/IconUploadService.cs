using Heartbeat.Agent.Http;
using Heartbeat.Agent.Utils;
using Heartbeat.Core.DTOs.Apps;
using Serilog;

namespace Heartbeat.Agent.Services
{
    /// <summary>
    /// 图标上传的窄 seam：生产实现经 IconHelper 提取真实进程图标（不可脱离活进程测试），
    /// 测试注入 fake（IAccessTokenProvider 先例）。
    /// </summary>
    public interface IIconUploadService
    {
        Task EnsureIconUploadedAsync(string appName);
    }

    public class IconUploadService(HeartbeatApiClient apiClient) : IIconUploadService
    {
        private readonly HashSet<string> _uploadedApps = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DateTimeOffset> _retryAfter = new(StringComparer.OrdinalIgnoreCase);
        private readonly object _gate = new();
        private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

        public async Task EnsureIconUploadedAsync(string appName)
        {
            lock (_gate)
            {
                if (_uploadedApps.Contains(appName))
                    return;
                if (_retryAfter.TryGetValue(appName, out var retryAfter)
                    && retryAfter > DateTimeOffset.UtcNow)
                    return;
                _retryAfter[appName] = DateTimeOffset.UtcNow.Add(RetryDelay);
            }

            Log.Debug("检查图标: {App}", appName);

            var iconData = IconHelper.GetIconPngByProcessName(appName);
            if (iconData == null || iconData.Length == 0)
            {
                Log.Warning("无法提取图标，跳过上传: {App}", appName);
                return;
            }

            Log.Debug("正在上传图标: {App}，大小 {Size} bytes", appName, iconData.Length);
            var request = new IconUploadRequest
            {
                AppName = appName,
                IconData = iconData
            };

            var result = await apiClient.UploadAppIconAsync(request);
            if (result.Success)
            {
                lock (_gate)
                {
                    _uploadedApps.Add(appName);
                    _retryAfter.Remove(appName);
                }
                Log.Information("图标上传成功: {App}", appName);
            }
        }
    }
}
