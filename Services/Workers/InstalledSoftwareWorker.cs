using Microsoft.Extensions.Logging;
using Services.Models;
using System;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Services.Workers
{
    public class InstalledSoftwareWorker : ServiceWorker
    {
        private const string SOFTAREPACK_FILENNAME = "softwarepack.json";
        private readonly FileSystemWatcher _watcher;
        private readonly string _configPath;
        private readonly ILogger _logger;
        private readonly SemaphoreSlim _fileAccessGate = new(1,1);

        public InstalledSoftware InstalledSoftware { get; private set; }

        public event EventHandler<InstalledSoftware> InstalledSoftwareUpdated;

        #region Ctor
        public InstalledSoftwareWorker(ILogger logger, string configPath)
        {
            _logger = logger;
            _configPath = configPath;

            _watcher = new(_configPath, "*.json")
            {
                EnableRaisingEvents = true
            };

            _watcher.Changed += async (s, e) =>
            {
                if (!e.Name.Contains(SOFTAREPACK_FILENNAME))
                {
                    return;
                }

                await this.Process();
            };
        }
        #endregion

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (!base.IsEnabled)
                {
                    _logger?.LogTrace("InstalledSoftwareWorker is disabled. Skipping processing.");
                    return;
                }

                try
                {
                    base.RaiseProcessedStarted();

                    await this.Process();

                    base.RaiseProcessedFinished();
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Process error");
                    await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);

                    continue;
                }

                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
            }
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            _watcher.Dispose();
            await base.StopAsync(cancellationToken);
        }

        public override async Task Process()
        {
            if (_fileAccessGate.CurrentCount <= 0)
            {
                return;
            }

            await _fileAccessGate.WaitAsync();

            if (!File.Exists(Path.Combine(_configPath, SOFTAREPACK_FILENNAME)))
            {
                _fileAccessGate.Release();
                return;
            }

            using (FileStream fs = File.Open(Path.Combine(_configPath, SOFTAREPACK_FILENNAME), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                this.InstalledSoftware = await JsonSerializer.DeserializeAsync<InstalledSoftware>(fs);
            }

            this.InstalledSoftwareUpdated?.Invoke(this, this.InstalledSoftware);
            _logger?.LogTrace("Installed software updated.");
            _fileAccessGate.Release();
        }
    }
}
