using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentIcons.Common;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using neXn.SteamController2026.SDL3.Models;
using neXn.Ui.Avalonia;
using Services.Models;
using Services.Workers;
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using YamAva.Logic;
using YamAva.ViewElements;
using YamAva.Views;

namespace YamAva.ViewModels
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        private const string VERSION_OLD_BRUSH_KEY = "VersionOldBrush";
        private const string VERSION_CURRENT_BRUSH_KEY = "VersionCurrentBrush";
        private const string VERSION_NEWER_BRUSH_KEY = "VersionNewerBrush";

        private readonly System.Timers.Timer _weatherLoadingSpinnerTimer;
        private int _weatherLoadingSpinnerTicks = 5;

        [ObservableProperty]
        public partial string AppTitle { get; set; }

        [ObservableProperty]
        public partial string AppVersion { get; set; }

        [ObservableProperty]
        public partial string Title { get; set; }

        [ObservableProperty]
        public partial string Status { get; set; }

        [ObservableProperty]
        public partial bool TopMostEnabled { get; set; }

        #region Ctor
        public MainWindowViewModel() : base("MainWindowViewModel")
        {
            this.AppTitle = Globals.Assembly.GetCustomAttribute<AssemblyTitleAttribute>()?.Title;
            this.AppVersion = $"v{Globals.Assembly.GetName().Version}";
            this.Title = $"{this.AppTitle} {this.AppVersion}";

            Random rnd = new();
            this.LgsLoadingIndicatorMode = (LoadingIndicatorMode)rnd.Next(0, Enum.GetValues<LoadingIndicatorMode>().Length);

            if (Design.IsDesignMode)
            {
                this.WeatherResponse = new()
                {
                    WeatherCurrent = new()
                    {
                        TempC = 20,
                        Condition = new()
                        {
                            Text = "Sunny",
                            Icon = "https://cdn.weatherapi.com/weather/64x64/day/113.png",
                            Code = 1000
                        },
                        AirQuality = new()
                        {
                            GbDefraIndex = 1,
                            UsEpaIndex = 1,
                            So2 = 1,
                            No2 = 1,
                            O3 = 1,
                            Pm10 = 1,
                            Co = 1,
                            Pm25 = 1
                        },
                        Cloud = 20,
                        FeelslikeC = 19,
                        Humidity = 50,
                        WindKph = 10,
                        WindDir = "NE",
                        WindDegree = 45,
                        IsDay = true,
                        Uv = 5,
                        VisKm = 6,
                        GustKph = 7,
                        WindMph = 8,
                        LastUpdated = DateTime.Now,
                        LastUpdatedEpoch = (int)new DateTimeOffset(DateTime.Now).ToUnixTimeSeconds(),
                        PrecipIn = 0,
                        PrecipMm = 0,
                        PressureIn = 30,
                        PressureMb = 1016
                    }
                };

                this.FpvSoftwareVersions = new()
                {
                    BetaflightFw = new Version(4, 3, 0),
                    BlueJay = new Version(1, 2, 3),
                    EdgeTX = new Version(3, 4, 5),
                    ExpressLRS = new Version(2, 3, 4),
                    Whoopstor3 = "1.0.0"
                };

                this.AudioVolume = (int)Math.Abs(0.56f * 100);

                this.SteamControllerModel = new()
                {
                    BatteryPercentage = 86,
                    PowerState = SteamControllerPowerState.OnBattery
                };

                foreach (double v in new double[] { 10, 20, 30, 40, 50, 60, 70, 80, 90, 100 })
                {
                    this.DownloadHistory.Add(v);
                }

                foreach (double v in new double[] { 5, 10, 15, 20, 25, 30, 35, 40, 45, 50 })
                {
                    this.UploadHistory.Add(v);
                }

                this.UnifiData = new()
                {
                    ClientsConnected = 10,
                    CpuUsage = 20,
                    LastUpdated = DateTime.Now,
                    MemoryUsage = 30,
                    Uptime = "1d 2h 3m"
                };
            }

            if (!Design.IsDesignMode)
            {
                _weatherLoadingSpinnerTimer = new()
                {
                    Interval = 1000
                };

                _weatherLoadingSpinnerTimer.Elapsed += (s, v) =>
                {
                    _weatherLoadingSpinnerTicks--;

                    if (_weatherLoadingSpinnerTicks <= 0)
                    {
                        Application.Current.Dispatcher.Post(() => this.IsWeatherLoading = true);
                        _weatherLoadingSpinnerTicks = 5;
                        _weatherLoadingSpinnerTimer.Stop();
                    }
                };

                this.TopMostEnabled = Globals.UserConfig.RuntimeConfiguration.TopMost;

                Globals.BackgroundServices.Services.GetService<EndOfLifeWorker>().LatestEolDataUpdated += (s, v) =>
                {
                    this.EolResponse = v;
                };

                Globals.BackgroundServices.Services.GetService<InstalledSoftwareWorker>().InstalledSoftwareUpdated += (s, v) =>
                {
                    this.InstalledSoftware = v;
                };

                Globals.BackgroundServices.Services.GetService<LgDeviceWorker>().LatestVersionsUpdated += (s, v) =>
                {
                    this.LogitechDevices = new ObservableCollection<LogitechDevice>(v);

                    Task.Run(async () =>
                    {
                        await Task.Delay(2500);
                        this.LgsDataUpdated();
                    });
                };

                Globals.BackgroundServices.Services.GetService<WeatherWorker>().LatestWeatherUpdated += (s, v) =>
                {
                    this.WeatherResponse = v;
                };

                Globals.BackgroundServices.Services.GetService<WeatherWorker>().ProcessingStarted += (s, v) =>
                {
                    if (_weatherLoadingSpinnerTimer.Enabled)
                    {
                        return;
                    }

                    _weatherLoadingSpinnerTimer.Start();
                };

                Globals.BackgroundServices.Services.GetService<WeatherWorker>().ProcessingFinished += (s, v) =>
                {
                    this.IsWeatherLoading = false;

                    _weatherLoadingSpinnerTimer.Stop();
                    _weatherLoadingSpinnerTicks = 5;
                };

                Globals.BackgroundServices.Services.GetService<FpvSoftwareWorker>().LatestVersionsUpdated += (s, v) =>
                {
                    this.FpvSoftwareVersions = v;
                };

                Globals.BackgroundServices.Services.GetService<UniFiWorker>().LatestUnifiUpdated += (s, v) =>
                {
                    if (v.Error)
                    {
                        this.UnifiData = new()
                        {
                            ClientsConnected = -1,
                            CpuUsage = -1,
                            LastUpdated = DateTime.Now,
                            MemoryUsage = -1,
                            Uptime = "---"
                        };
                        return;
                    }
                    
                    this.UnifiData = v;
                };

                Globals.BackgroundServices.Services.GetService<UniFiThroughputWorker>().LatestUnifiThroughputUpdated += (s, v) =>
                {
                    this.UnifiThroughputData = v;
                    if (v.Error)
                    {
                        this.UnifiThroughputData = new()
                        {
                            DownloadBps = -1,
                            UploadBps = -1
                        };
                        return;
                    }

                    this.UnifiThroughputData = v;
                };

                Globals.BackgroundServices.Services.GetService<SteamControllerWorker>().StateUpdated += (s, v) =>
                {
                    if (v != null)
                    {
                        this.SteamControllerModel = v;
                    }

                    if (v == null || v.PowerState == SteamControllerPowerState.Unknown || v.PowerState == SteamControllerPowerState.Disconnected)
                    {
                        this.IsSteamControllerDisconnected = true;
                    }
                    else
                    {
                        this.IsSteamControllerDisconnected = false;
                    }
                };

                AudioWorker aw = Globals.BackgroundServices.Services.GetService<AudioWorker>();
                aw.VolumeChanged += this.OnVolumeChanged;
                this.OnVolumeChanged(this, aw.Volume);
                Application.Current.Dispatcher.Post(() =>
                {
                    ((MainWindow)this.Instance).DigitalSegmentHundreds.DigitChanged += (s, e) =>
                    {
                        if (e == -1)
                        {
                            return;
                        }

                        int vol = (int)aw.Volume * 100;

                        if (e == 0)
                        {
                            aw.Volume = int.Parse($"{e}{vol.ToString()[0]}{vol.ToString()[1]}") / (float)100;
                        }

                        if (e == 1)
                        {
                            aw.Volume = 100 / (float)100;
                        }
                    };

                    ((MainWindow)this.Instance).DigitalSegmentTens.DigitChanged += (s, e) =>
                    {
                        if (e == -1)
                        {
                            return;
                        }

                        float volf = aw.Volume * 100;
                        int vol = (int)volf;

                        if (vol >= 10 && vol < 100 && e <= 9)
                        {
                            aw.Volume = int.Parse($"{e}{vol.ToString()[1]}") / (float)100;
                        }

                        if (vol <= 9 && e <= 9)
                        {
                            aw.Volume = int.Parse($"{e}{vol.ToString()[0]}") / (float)100;
                        }
                    };

                    ((MainWindow)this.Instance).DigitalSegmentOnes.DigitChanged += (s, e) =>
                    {
                        if (e == -1)
                        {
                            return;
                        }

                        float volf = aw.Volume * 100;
                        int vol = (int)volf;

                        if (vol >= 10 && vol < 100 && e <= 9)
                        {
                            aw.Volume = (float)Math.Round(int.Parse($"{vol.ToString()[0]}{e}") / (float)100, 2);
                            return;
                        }

                        if (e <= 9)
                        {
                            aw.Volume = e / (float)100;
                        }
                    };
                });

                // Start background services
                Task.Run(() =>
                {
                    foreach (var s in Globals.BackgroundServices.Services.GetServices<IHostedService>())
                    {
                        Task.Run(async () =>
                        {
                            await s.StartAsync(CancellationToken.None);
                            this.LogServiceStarted(s.GetType().FullName);
                        });
                    }
                });
            }
        }
        #endregion

        private static SolidColorBrush GetVersionColor(string latest, string installed)
        {
            if (latest == null || installed == null)
            {
                return GetBrush(VERSION_CURRENT_BRUSH_KEY);
            }

            if (latest.Equals(installed, StringComparison.InvariantCultureIgnoreCase))
            {
                return GetBrush(VERSION_CURRENT_BRUSH_KEY);
            }

            return GetBrush(VERSION_OLD_BRUSH_KEY);
        }

        private static SolidColorBrush GetVersionColor(Version latest, Version installed)
        {
            if (latest == null || installed == null)
            {
                return GetBrush(VERSION_CURRENT_BRUSH_KEY);
            }

            Version l = new(latest.Major, Math.Max(latest.Minor, 0), Math.Max(latest.Build, 0), Math.Max(latest.Revision, 0));
            Version i = new(installed.Major, Math.Max(installed.Minor, 0), Math.Max(installed.Build, 0), Math.Max(installed.Revision, 0));

            if (l < i)
            {
                return GetBrush(VERSION_NEWER_BRUSH_KEY);
            }

            if (l == i)
            {
                return GetBrush(VERSION_CURRENT_BRUSH_KEY);
            }

            return GetBrush(VERSION_OLD_BRUSH_KEY);
        }

        private static SolidColorBrush GetBrush(string key)
        {
            if (Application.Current?.TryFindResource(key, out var resource) == true && resource is SolidColorBrush brush)
            {
                return brush;
            }

            // Fallback to a default brush if resource not found
            return new SolidColorBrush(Colors.WhiteSmoke);
        }

        [RelayCommand]
        private void CloseApplication()
        {
            this.Instance.Close();
        }

        [RelayCommand]
        private static void OpenConfigFolder()
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = Globals.AppLocalBaseUserPath,
                UseShellExecute = true
            });
        }

        [RelayCommand]
        private void ToggleTopMost()
        {
            Globals.UserConfig.RuntimeConfiguration.TopMost ^= true;
            this.Instance.Topmost = Globals.UserConfig.RuntimeConfiguration.TopMost;
            this.TopMostEnabled = Globals.UserConfig.RuntimeConfiguration.TopMost;
            Task.Run(async () => await Globals.UserConfig.SaveAsync());
        }

        #region End of Life
        [ObservableProperty]
        public partial EolResponse EolResponse { get; set; }
        partial void OnEolResponseChanged(EolResponse value)
        {
            this.CompareToInstalledSoftware();
        }

        [ObservableProperty]
        public partial Version Blender { get; set; }

        [ObservableProperty]
        public partial SolidColorBrush BlenderVersionColor { get; set; } = new SolidColorBrush(Colors.WhiteSmoke);

        [ObservableProperty]
        public partial Version Godot { get; set; }

        [ObservableProperty]
        public partial SolidColorBrush GodotVersionColor { get; set; } = new SolidColorBrush(Colors.WhiteSmoke);
        #endregion

        #region Logitech Devices
        [ObservableProperty]
        public partial ObservableCollection<LogitechDevice> LogitechDevices { get; set; }

        [ObservableProperty]
        public partial LoadingIndicatorMode LgsLoadingIndicatorMode { get; set; }

        private void LgsDataUpdated()
        {
            if (this.Instance == null)
            {
                while (this.Instance == null || this.LogitechDevices == null || this.LogitechDevices.Count <= 0)
                {
                    Thread.Sleep(100);
                }
            }

            this.Instance.Dispatcher.Invoke(() =>
            {
                StackPanel p = ((MainWindow)this.Instance).LgsStackPanel;

                if (p.Children.Count != this.LogitechDevices.Count)
                {
                    p.Children.Clear();

                    foreach (LogitechDevice d in this.LogitechDevices)
                    {
                        LgsDeviceElement lde = new()
                        {
                            LogitechDevice = d
                        };

                        p.Children.Add(lde);
                    }

                    return;
                }

                foreach (LogitechDevice d in this.LogitechDevices)
                {
                    LgsDeviceElement k = p.Children.OfType<LgsDeviceElement>().FirstOrDefault(x => x.LogitechDevice.DeviceId == d.DeviceId);

                    if (k == null)
                    {
                        LgsDeviceElement lde = new()
                        {
                            LogitechDevice = d
                        };
                        p.Children.Add(lde);
                    }
                    else
                    {
                        k.LogitechDevice = d;
                    }
                }
            });
        }
        [RelayCommand]
        private static void RefreshLgDevices()
        {
            Task.Run(async () =>
            {
                await Globals.BackgroundServices.Services.GetServices<IHostedService>().OfType<ServiceWorker>().First(x => x.GetType() == typeof(LgDeviceWorker)).Process();
            });
        }
        #endregion

        #region Weather
        [ObservableProperty]
        public partial bool IsWeatherServiceEnabled { get; set; } = true;

        [ObservableProperty]
        public partial WeatherApi WeatherResponse { get; set; }

        [ObservableProperty]
        public partial bool IsWeatherLoading { get; set; }

        [RelayCommand]
        private static void RefreshWeather()
        {
            Task.Run(async () =>
            {
                await Globals.BackgroundServices.Services.GetServices<IHostedService>().OfType<ServiceWorker>().First(x => x.GetType() == typeof(WeatherWorker)).Process();
            });
        }
        #endregion

        #region SteamController
        [ObservableProperty]
        public partial SteamControllerStatus SteamControllerModel { get; set; }
        [ObservableProperty]
        public partial bool IsSteamControllerDisconnected { get; set; }
        #endregion

        #region FpvFirmwares
        [ObservableProperty]
        public partial bool IsFpvServiceEnabled { get; set; } = true;

        [ObservableProperty]
        public partial FpvSoftwareVersions FpvSoftwareVersions { get; set; }
        partial void OnFpvSoftwareVersionsChanged(FpvSoftwareVersions value)
        {
            this.CompareToInstalledSoftware();
        }
        #endregion

        #region Installed Software List
        [ObservableProperty]
        public partial bool IsInstalledSoftwareListEnabled { get; set; } = true;

        [ObservableProperty]
        public partial InstalledSoftware InstalledSoftware { get; set; }
        partial void OnInstalledSoftwareChanged(InstalledSoftware value)
        {
            this.CompareToInstalledSoftware();
        }

        [ObservableProperty]
        public partial SolidColorBrush BluejayVersionColor { get; set; } = new SolidColorBrush(Colors.WhiteSmoke);

        [ObservableProperty]
        public partial SolidColorBrush BetaflightVersionColor { get; set; } = new SolidColorBrush(Colors.WhiteSmoke);

        [ObservableProperty]
        public partial SolidColorBrush ElrsVersionColor { get; set; } = new SolidColorBrush(Colors.WhiteSmoke);

        [ObservableProperty]
        public partial SolidColorBrush EdgeTxVersionColor { get; set; } = new SolidColorBrush(Colors.WhiteSmoke);

        [ObservableProperty]
        public partial SolidColorBrush WhoopStorVersionColor { get; set; } = new SolidColorBrush(Colors.WhiteSmoke);

        private void CompareToInstalledSoftware()
        {
            Application.Current.Dispatcher.Post(() =>
            {
                if (this.InstalledSoftware != null)
                {
                    if (this.FpvSoftwareVersions != null)
                    {
                        this.BluejayVersionColor = GetVersionColor(this.FpvSoftwareVersions.BlueJay, this.InstalledSoftware.Bluejay);
                        this.BetaflightVersionColor = GetVersionColor(this.FpvSoftwareVersions.BetaflightFw, this.InstalledSoftware.BetaflightFw);
                        this.ElrsVersionColor = GetVersionColor(this.FpvSoftwareVersions.ExpressLRS, this.InstalledSoftware.ExpressLrs);
                        this.EdgeTxVersionColor = GetVersionColor(this.FpvSoftwareVersions.EdgeTX, this.InstalledSoftware.EdgeTx);
                        this.WhoopStorVersionColor = GetVersionColor(this.FpvSoftwareVersions.Whoopstor3, this.InstalledSoftware.Whoopstor);
                    }

                    if (this.EolResponse != null)
                    {
                        this.Blender = this.EolResponse.Products.FirstOrDefault(x => x.Name.Equals("blender", StringComparison.CurrentCultureIgnoreCase))?.Version;
                        this.Godot = this.EolResponse.Products.FirstOrDefault(x => x.Name.Equals("godot", StringComparison.CurrentCultureIgnoreCase))?.Version;

                        this.BlenderVersionColor = GetVersionColor(this.Blender, this.InstalledSoftware.Blender);
                        this.GodotVersionColor = GetVersionColor(this.Godot, this.InstalledSoftware.Godot);
                    }
                }
            });
        }
        #endregion

        #region Unifi
        public ObservableCollection<double> DownloadHistory { get; } = [];
        public ObservableCollection<double> UploadHistory { get; } = [];

        [ObservableProperty]
        public partial bool IsUnifiServiceEnabled { get; set; } = true;

        [ObservableProperty]
        public partial UnifiData UnifiData { get; set; }

        [ObservableProperty]
        public partial UnifiThroughput UnifiThroughputData { get; set; }

        partial void OnUnifiThroughputDataChanged(UnifiThroughput oldValue, UnifiThroughput newValue)
        {
            if (oldValue == null || newValue == null)
            {
                return;
            }

            if (oldValue.DownloadBps == newValue.DownloadBps && oldValue.UploadBps == newValue.UploadBps)
            {
                return;
            }

            if (DownloadHistory.Count > 60)
            {
                DownloadHistory.RemoveAt(0);
            }

            if (UploadHistory.Count > 60)
            {
                UploadHistory.RemoveAt(0);
            }

            if (this.DownloadHistory.Count == 0 || this.UploadHistory.Count == 0)
            {
                this.DownloadHistory.Add(newValue.DownloadKbps);
                this.UploadHistory.Add(newValue.UploadKbps);
            }

            this.DownloadHistory.Add(newValue.DownloadKbps);
            this.UploadHistory.Add(newValue.UploadKbps);
        }
        #endregion

        #region Audio
        [ObservableProperty]
        public partial int AudioVolume { get; set; }

        [ObservableProperty]
        public partial Symbol AudioIcon { get; set; } = Symbol.Speaker0;

        private void OnVolumeChanged(object sender, float volume)
        {
            this.AudioVolume = (int)Math.Abs(volume * 100);

            string volStr = this.AudioVolume.ToString();

            Application.Current.Dispatcher.Post(() =>
            {
                if (this.Instance != null && ((MainWindow)this.Instance).DigitalSegmentHundreds != null)
                {
                    if (volStr.Length == 3)
                    {
                        ((MainWindow)this.Instance).DigitalSegmentHundreds.SetDigit(1);
                        ((MainWindow)this.Instance).DigitalSegmentTens.SetDigit(0);
                        ((MainWindow)this.Instance).DigitalSegmentOnes.SetDigit(0);
                    }

                    if (volStr.Length == 2)
                    {
                        ((MainWindow)this.Instance).DigitalSegmentHundreds.SetDigit(10);
                        ((MainWindow)this.Instance).DigitalSegmentTens.SetDigit(int.Parse(volStr[0].ToString()));
                        ((MainWindow)this.Instance).DigitalSegmentOnes.SetDigit(int.Parse(volStr[1].ToString()));
                    }

                    if (volStr.Length == 1)
                    {
                        ((MainWindow)this.Instance).DigitalSegmentHundreds.SetDigit(10);
                        ((MainWindow)this.Instance).DigitalSegmentTens.SetDigit(10);
                        ((MainWindow)this.Instance).DigitalSegmentOnes.SetDigit(this.AudioVolume);
                    }
                }
            });

            if (this.AudioVolume <= 10)
            {
                this.AudioIcon = Symbol.Speaker0;
            }

            if (this.AudioVolume >= 11 && this.AudioVolume <= 50)
            {
                this.AudioIcon = Symbol.Speaker1;
            }

            if (this.AudioVolume >= 51)
            {
                this.AudioIcon = Symbol.Speaker2;
            }

            if (this.AudioVolume <= 0)
            {
                this.AudioIcon = Symbol.SpeakerMute;
            }
        }
        #endregion

        #region Connection Icon
        private bool _areWorkersRunning = true;

        [ObservableProperty]
        public partial Symbol ConnectionIcon { get; set; } = Symbol.PlugConnected;

        [ObservableProperty]
        public partial SolidColorBrush ConnectionIconColor { get; set; } = new SolidColorBrush(Colors.Green);

        [RelayCommand]
        private void ToggleWorkers()
        {
            _areWorkersRunning ^= true;
            this.ConnectionIcon = _areWorkersRunning ? Symbol.PlugConnected : Symbol.PlugDisconnected;
            this.ConnectionIconColor = new SolidColorBrush(_areWorkersRunning ? Colors.Green : Colors.Red);

            foreach (var service in Globals.BackgroundServices.Services.GetServices<ServiceWorker>().Where(x => nameof(x) != "LgDeviceWorker"))
            {
                service.ToggleService();
            }
        }
        #endregion

        #region Logging
        [LoggerMessage(Level = LogLevel.Trace, Message = "Started background service {ServiceName}")]
        private partial void LogServiceStarted(string serviceName);
        #endregion
    }
}
