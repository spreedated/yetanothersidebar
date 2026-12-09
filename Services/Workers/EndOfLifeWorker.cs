#pragma warning disable S1075 // S1075: URIs should not be hardcoded

using Microsoft.Extensions.Logging;
using Refit;
using Services.Models;
using Services.RefitInterfaces;
using System;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Services.Workers
{
    public class EndOfLifeWorker : ServiceWorker
    {
        private readonly string[] _products =
        [
            "blender",
            "godot"
        ];

        private const int DEFAULT_INTERVAL_SECONDS = 60 * 60;
        private readonly ILogger _logger;
        public event EventHandler<EolResponse> LatestEolDataUpdated;
        public EolResponse LatestData { get; private set; }

        #region Ctor
        public EndOfLifeWorker(ILogger logger)
        {
            _logger = logger;
        }
        #endregion

        private static HttpClient CreateHttpClient()
        {
            return new()
            {
                Timeout = TimeSpan.FromSeconds(10),
                DefaultRequestHeaders =
                {
                    { "Accept", "*/*" },
                    { "User-Agent", "YetAnotherMonitor/1.0" }
                },
                BaseAddress = new Uri("https://endoflife.date/api/v1/")
            };
        }

        public override async Task Process()
        {
            EolResponse resp = new()
            {
                DateRetrieved = DateTime.Now
            };

            foreach (string p in _products)
            {
                using (HttpClient client = CreateHttpClient())
                {
                    IEndOfLifeEndpoints rr = RestService.ForGenerated<IEndOfLifeEndpoints>(client);

                    ApiResponse<string> dataResponse = await rr.GetProductData(p);

                    if (dataResponse.Error != null)
                    {
                        throw new EntryPointNotFoundException("Service Unavailable");
                    }

                    if (dataResponse.StatusCode == HttpStatusCode.Unauthorized)
                    {
                        return;
                    }

                    resp.AddProduct(JsonDocument.Parse(dataResponse.Content).RootElement.GetProperty("result").GetProperty("latest").Deserialize<EolProduct>() with { Name = p });
                }
            }

            this.LatestData = resp;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (!base.IsEnabled)
                {
                    _logger?.LogTrace("EndOfLifeWorker is disabled. Skipping processing.");
                    return;
                }

                try
                {
                    base.RaiseProcessedStarted();

                    await this.Process();

                    base.RaiseProcessedFinished();
                    this.LatestEolDataUpdated?.Invoke(this, this.LatestData);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(ex, "Process error");
                    await Task.Delay(TimeSpan.FromSeconds(DEFAULT_INTERVAL_SECONDS), stoppingToken);

                    continue;
                }

                await Task.Delay(TimeSpan.FromSeconds(DEFAULT_INTERVAL_SECONDS), stoppingToken);
            }
        }
    }
}
