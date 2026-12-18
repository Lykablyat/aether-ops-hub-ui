using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace avaloniatestapp;

public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

public sealed class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public void Execute(object? parameter) => _execute(parameter);

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

public sealed class NavigationItemViewModel : ViewModelBase
{
    private bool _isSelected;

    public string Title { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public string Badge { get; init; } = string.Empty;
    public StreamGeometry? IconGeometry { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }
}

public sealed class TelemetryPointViewModel : ViewModelBase
{
    private double _normalizedHeight;
    private double _secondaryHeight;
    private string _label = string.Empty;
    private IBrush _barBrush = Brushes.Cyan;

    public string TimeSlot { get; init; } = string.Empty;

    public double NormalizedHeight
    {
        get => _normalizedHeight;
        set => SetField(ref _normalizedHeight, value);
    }

    public double SecondaryHeight
    {
        get => _secondaryHeight;
        set => SetField(ref _secondaryHeight, value);
    }

    public string Label
    {
        get => _label;
        set => SetField(ref _label, value);
    }

    public IBrush BarBrush
    {
        get => _barBrush;
        set => SetField(ref _barBrush, value);
    }
}

public sealed class SystemProcessItem : ViewModelBase
{
    private string _status = "Active";
    private double _cpuPercent;
    private double _memoryMb;
    private string _latencyText = "1.2 ms";
    private bool _isHighlighted;

    public int Pid { get; init; }
    public string Name { get; init; } = string.Empty;
    public string ServiceGroup { get; init; } = string.Empty;
    public string ClusterNode { get; init; } = string.Empty;
    public string Endpoint { get; init; } = string.Empty;
    public bool IsEvenRow { get; set; }

    public string Status
    {
        get => _status;
        set
        {
            if (SetField(ref _status, value))
            {
                OnPropertyChanged(nameof(StatusBackground));
                OnPropertyChanged(nameof(StatusBorderBrush));
                OnPropertyChanged(nameof(StatusForeground));
                OnPropertyChanged(nameof(StatusDotBrush));
                OnPropertyChanged(nameof(ActionButtonLabel));
            }
        }
    }

    public double CpuPercent
    {
        get => _cpuPercent;
        set
        {
            if (SetField(ref _cpuPercent, Math.Round(value, 1)))
            {
                OnPropertyChanged(nameof(CpuFormatted));
            }
        }
    }

    public double MemoryMb
    {
        get => _memoryMb;
        set
        {
            if (SetField(ref _memoryMb, Math.Round(value, 0)))
            {
                OnPropertyChanged(nameof(MemoryFormatted));
                OnPropertyChanged(nameof(MemoryBarPercent));
            }
        }
    }

    public string LatencyText
    {
        get => _latencyText;
        set => SetField(ref _latencyText, value);
    }

    public bool IsHighlighted
    {
        get => _isHighlighted;
        set => SetField(ref _isHighlighted, value);
    }

    public string CpuFormatted => $"{CpuPercent:0.0}%";
    public string MemoryFormatted => MemoryMb >= 1024 ? $"{MemoryMb / 1024.0:0.00} GB" : $"{MemoryMb:0} MB";
    public double MemoryBarPercent => Math.Clamp(MemoryMb / 40.96, 4, 100);

    public IBrush RowBackground => IsEvenRow
        ? new SolidColorBrush(Color.Parse("#1F1F24"))
        : new SolidColorBrush(Color.Parse("#19191D"));

    public IBrush StatusBackground => Status switch
    {
        "Active" => new SolidColorBrush(Color.Parse("#1406B6D4")),
        "Warning" => new SolidColorBrush(Color.Parse("#16F59E0B")),
        _ => new SolidColorBrush(Color.Parse("#1671717A"))
    };

    public IBrush StatusBorderBrush => Status switch
    {
        "Active" => new SolidColorBrush(Color.Parse("#4506B6D4")),
        "Warning" => new SolidColorBrush(Color.Parse("#55F59E0B")),
        _ => new SolidColorBrush(Color.Parse("#4071717A"))
    };

    public IBrush StatusForeground => Status switch
    {
        "Active" => new SolidColorBrush(Color.Parse("#22D3EE")),
        "Warning" => new SolidColorBrush(Color.Parse("#FBBF24")),
        _ => new SolidColorBrush(Color.Parse("#A1A1AA"))
    };

    public IBrush StatusDotBrush => Status switch
    {
        "Active" => new SolidColorBrush(Color.Parse("#06B6D4")),
        "Warning" => new SolidColorBrush(Color.Parse("#F59E0B")),
        _ => new SolidColorBrush(Color.Parse("#717171"))
    };

    public string ActionButtonLabel => Status switch
    {
        "Warning" => "Heal Node",
        "Idle" => "Wake Service",
        _ => "Cycle Worker"
    };

    public void RefreshRowParity(bool isEven)
    {
        IsEvenRow = isEven;
        OnPropertyChanged(nameof(IsEvenRow));
        OnPropertyChanged(nameof(RowBackground));
    }
}

public sealed class MainViewModel : ViewModelBase
{
    private readonly List<SystemProcessItem> _allProcesses = new();
    private readonly DispatcherTimer _telemetryTimer;
    private readonly Random _rng = new(42);

    private NavigationItemViewModel? _selectedNavItem;
    private bool _isSidebarExpanded = true;

    // Interactive Playground properties
    private string _searchQuery = string.Empty;
    private string _selectedStatusFilter = "All";
    private bool _showAnomaliesOnly;
    private bool _autoScaleClusters = true;
    private bool _zeroTrustTelemetry = true;
    private bool _liveStreamEnabled = true;
    private double _cpuTargetLoad = 48.0;
    private double _memoryPoolCapGb = 36.4;
    private double _networkBandwidthMbps = 685.0;

    // Computed / animated metrics
    private double _cpuLoad = 48.0;
    private double _memoryUsagePercent = 56.8;
    private double _networkUsagePercent = 68.5;
    private string _lastOperationBanner = "Cluster mesh synchronized across 12 edge nodes (0 packet drops)";
    private string _systemClockText = DateTime.Now.ToString("HH:mm:ss 'UTC'");

    public MainViewModel()
    {
        InitializeNavigation();
        InitializeProcesses();
        InitializeTelemetryChart();

        SelectNavCommand = new RelayCommand(param =>
        {
            if (param is NavigationItemViewModel item)
            {
                SelectNavigation(item);
            }
        });

        ToggleSidebarCommand = new RelayCommand(_ => IsSidebarExpanded = !IsSidebarExpanded);

        SetStatusFilterCommand = new RelayCommand(param =>
        {
            if (param is string status)
            {
                SelectedStatusFilter = status;
            }
        });

        CycleProcessStatusCommand = new RelayCommand(param =>
        {
            if (param is SystemProcessItem proc)
            {
                CycleProcess(proc);
            }
        });

        BoostProcessPriorityCommand = new RelayCommand(param =>
        {
            if (param is SystemProcessItem proc)
            {
                proc.CpuPercent = Math.Clamp(proc.CpuPercent + 6.4, 2.0, 96.0);
                proc.LatencyText = $"{Math.Max(0.3, Math.Round(_rng.NextDouble() * 1.4, 1)):0.0} ms";
                LastOperationBanner = $"Rebalanced worker threads for '{proc.Name}' (PID {proc.Pid}) on {proc.ClusterNode}";
                RecalculateMetrics();
            }
        });

        SimulateSpikeCommand = new RelayCommand(_ => SimulateLoadSpike());
        OptimizeClusterCommand = new RelayCommand(_ => OptimizeCluster());
        ResetPlaygroundCommand = new RelayCommand(_ => ResetPlayground());

        RecalculateMetrics();
        ApplyFilter();

        _telemetryTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1600)
        };
        _telemetryTimer.Tick += OnTelemetryTick;
        _telemetryTimer.Start();
    }

    public ObservableCollection<NavigationItemViewModel> NavigationItems { get; } = new();
    public ObservableCollection<SystemProcessItem> FilteredProcesses { get; } = new();
    public ObservableCollection<TelemetryPointViewModel> TelemetryHistory { get; } = new();

    public ICommand SelectNavCommand { get; }
    public ICommand ToggleSidebarCommand { get; }
    public ICommand SetStatusFilterCommand { get; }
    public ICommand CycleProcessStatusCommand { get; }
    public ICommand BoostProcessPriorityCommand { get; }
    public ICommand SimulateSpikeCommand { get; }
    public ICommand OptimizeClusterCommand { get; }
    public ICommand ResetPlaygroundCommand { get; }

    public NavigationItemViewModel? SelectedNavItem
    {
        get => _selectedNavItem;
        set
        {
            if (SetField(ref _selectedNavItem, value))
            {
                OnPropertyChanged(nameof(CurrentViewTitle));
                OnPropertyChanged(nameof(CurrentViewSubtitle));
            }
        }
    }

    public bool IsSidebarExpanded
    {
        get => _isSidebarExpanded;
        set
        {
            if (SetField(ref _isSidebarExpanded, value))
            {
                OnPropertyChanged(nameof(SidebarWidth));
            }
        }
    }

    public double SidebarWidth => IsSidebarExpanded ? 245 : 74;

    public string CurrentViewTitle => SelectedNavItem?.Title switch
    {
        "Analytics" => "Real-Time Telemetry & Throughput Analytics",
        "Processes" => "Distributed Node Processes & Daemons",
        "Settings" => "Runtime Orchestration & Guardrail Policies",
        _ => "System & Operations Command Hub"
    };

    public string CurrentViewSubtitle => SelectedNavItem?.Subtitle ??
        "Live infrastructure observability, workload distribution & interactive control plane";

    // Playground Controls
    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetField(ref _searchQuery, value))
            {
                ApplyFilter();
            }
        }
    }

    public string SelectedStatusFilter
    {
        get => _selectedStatusFilter;
        set
        {
            if (SetField(ref _selectedStatusFilter, value))
            {
                OnPropertyChanged(nameof(IsFilterAll));
                OnPropertyChanged(nameof(IsFilterActive));
                OnPropertyChanged(nameof(IsFilterWarning));
                OnPropertyChanged(nameof(IsFilterIdle));
                ApplyFilter();
            }
        }
    }

    public bool IsFilterAll => SelectedStatusFilter == "All";
    public bool IsFilterActive => SelectedStatusFilter == "Active";
    public bool IsFilterWarning => SelectedStatusFilter == "Warning";
    public bool IsFilterIdle => SelectedStatusFilter == "Idle";

    public bool ShowAnomaliesOnly
    {
        get => _showAnomaliesOnly;
        set
        {
            if (SetField(ref _showAnomaliesOnly, value))
            {
                LastOperationBanner = value
                    ? "Anomaly filter engaged: surfacing Warning & high-load services"
                    : "Anomaly filter cleared: displaying full service topology";
                ApplyFilter();
            }
        }
    }

    public bool AutoScaleClusters
    {
        get => _autoScaleClusters;
        set
        {
            if (SetField(ref _autoScaleClusters, value))
            {
                LastOperationBanner = value
                    ? "Elastic Auto-Scaling enabled: headrooms dynamically balanced"
                    : "Elastic Auto-Scaling paused: manual capacity thresholds locked";
                RecalculateMetrics();
            }
        }
    }

    public bool ZeroTrustTelemetry
    {
        get => _zeroTrustTelemetry;
        set
        {
            if (SetField(ref _zeroTrustTelemetry, value))
            {
                LastOperationBanner = value
                    ? "mTLS Zero-Trust packet inspection active across all ingress gateways"
                    : "mTLS deep packet inspection bypassed for low-latency mode";
                RecalculateMetrics();
            }
        }
    }

    public bool LiveStreamEnabled
    {
        get => _liveStreamEnabled;
        set
        {
            if (SetField(ref _liveStreamEnabled, value))
            {
                if (value)
                    _telemetryTimer.Start();
                else
                    _telemetryTimer.Stop();

                LastOperationBanner = value
                    ? "Live telemetry stream resumed (1.6s sampling cadence)"
                    : "Live telemetry stream paused (snapshot mode)";
                OnPropertyChanged(nameof(StreamStatusText));
            }
        }
    }

    public string StreamStatusText => LiveStreamEnabled ? "LIVE STREAMING" : "SNAPSHOT PAUSED";

    public double CpuTargetLoad
    {
        get => _cpuTargetLoad;
        set
        {
            if (SetField(ref _cpuTargetLoad, Math.Round(value, 1)))
            {
                RecalculateMetrics();
            }
        }
    }

    public double MemoryPoolCapGb
    {
        get => _memoryPoolCapGb;
        set
        {
            if (SetField(ref _memoryPoolCapGb, Math.Round(value, 1)))
            {
                RecalculateMetrics();
            }
        }
    }

    public double NetworkBandwidthMbps
    {
        get => _networkBandwidthMbps;
        set
        {
            if (SetField(ref _networkBandwidthMbps, Math.Round(value, 0)))
            {
                RecalculateMetrics();
            }
        }
    }

    // Metric Card 1: CPU Load
    public double CpuLoad
    {
        get => _cpuLoad;
        private set
        {
            if (SetField(ref _cpuLoad, Math.Round(value, 1)))
            {
                OnPropertyChanged(nameof(CpuLoadFormatted));
                OnPropertyChanged(nameof(CpuBadgeText));
                OnPropertyChanged(nameof(CpuBadgeBrush));
                OnPropertyChanged(nameof(CpuBadgeBackground));
                OnPropertyChanged(nameof(CpuFrequencyText));
                OnPropertyChanged(nameof(CpuArcAngle));
            }
        }
    }

    public string CpuLoadFormatted => $"{CpuLoad:0.0}%";
    public double CpuArcAngle => Math.Clamp(CpuLoad * 3.6, 8, 359);
    public string CpuFrequencyText => $"{3.4 + (CpuLoad / 100.0) * 1.4:0.00} GHz · 32 vCPU Cores";

    public string CpuBadgeText => CpuLoad switch
    {
        >= 80 => "HIGH LOAD",
        >= 60 => "ELEVATED",
        _ => AutoScaleClusters ? "OPTIMAL · AUTO" : "NOMINAL"
    };

    public IBrush CpuBadgeBrush => CpuLoad >= 80
        ? new SolidColorBrush(Color.Parse("#F87171"))
        : CpuLoad >= 60
            ? new SolidColorBrush(Color.Parse("#FBBF24"))
            : new SolidColorBrush(Color.Parse("#22D3EE"));

    public IBrush CpuBadgeBackground => CpuLoad >= 80
        ? new SolidColorBrush(Color.Parse("#22EF4444"))
        : CpuLoad >= 60
            ? new SolidColorBrush(Color.Parse("#22F59E0B"))
            : new SolidColorBrush(Color.Parse("#1F06B6D4"));

    // Metric Card 2: Memory Allocation
    public double MemoryUsagePercent
    {
        get => _memoryUsagePercent;
        private set
        {
            if (SetField(ref _memoryUsagePercent, Math.Round(value, 1)))
            {
                OnPropertyChanged(nameof(MemoryPercentFormatted));
                OnPropertyChanged(nameof(MemoryAllocationFormatted));
                OnPropertyChanged(nameof(MemoryDetailText));
                OnPropertyChanged(nameof(MemoryBadgeText));
                OnPropertyChanged(nameof(MemoryArcAngle));
            }
        }
    }

    public string MemoryPercentFormatted => $"{MemoryUsagePercent:0.0}%";
    public string MemoryAllocationFormatted => $"{MemoryPoolCapGb:0.0} / 64.0 GB";
    public string MemoryDetailText => $"Cache: {MemoryPoolCapGb * 0.24:0.0} GB · Resident: {MemoryPoolCapGb * 0.76:0.0} GB";
    public double MemoryArcAngle => Math.Clamp(MemoryUsagePercent * 3.6, 8, 359);
    public string MemoryBadgeText => MemoryUsagePercent >= 82 ? "PRESSURE" : "HEAP STABLE";

    // Metric Card 3: Network Bandwidth
    public double NetworkUsagePercent
    {
        get => _networkUsagePercent;
        private set
        {
            if (SetField(ref _networkUsagePercent, Math.Round(value, 1)))
            {
                OnPropertyChanged(nameof(NetworkPercentFormatted));
                OnPropertyChanged(nameof(NetworkThroughputFormatted));
                OnPropertyChanged(nameof(NetworkDetailText));
                OnPropertyChanged(nameof(NetworkBadgeText));
                OnPropertyChanged(nameof(NetworkArcAngle));
            }
        }
    }

    public string NetworkPercentFormatted => $"{NetworkUsagePercent:0.0}%";
    public string NetworkThroughputFormatted => $"{NetworkBandwidthMbps:0} Mbps";
    public string NetworkDetailText =>
        $"In: {NetworkBandwidthMbps * 0.62:0} Mbps · Out: {NetworkBandwidthMbps * 0.38:0} Mbps · {(ZeroTrustTelemetry ? "mTLS 1.3" : "Plain TLS")}";
    public double NetworkArcAngle => Math.Clamp(NetworkUsagePercent * 3.6, 8, 359);
    public string NetworkBadgeText => ZeroTrustTelemetry ? "ENCRYPTED MESH" : "DIRECT LINK";

    // Summary counters
    public int TotalProcessCount => _allProcesses.Count;
    public int VisibleProcessCount => FilteredProcesses.Count;
    public int ActiveCount => _allProcesses.Count(p => p.Status == "Active");
    public int WarningCount => _allProcesses.Count(p => p.Status == "Warning");
    public int IdleCount => _allProcesses.Count(p => p.Status == "Idle");

    public string FilterSummaryText =>
        $"Showing {VisibleProcessCount} of {TotalProcessCount} daemons · {ActiveCount} Active, {WarningCount} Warning, {IdleCount} Idle";

    public string LastOperationBanner
    {
        get => _lastOperationBanner;
        set => SetField(ref _lastOperationBanner, value);
    }

    public string SystemClockText
    {
        get => _systemClockText;
        set => SetField(ref _systemClockText, value);
    }

    private void InitializeNavigation()
    {
        NavigationItems.Add(new NavigationItemViewModel
        {
            Title = "Dashboard",
            Subtitle = "Unified infrastructure telemetry, live cluster health & interactive controls",
            Badge = "LIVE",
            IconGeometry = StreamGeometry.Parse("M3 13h8V3H3v10zm0 8h8v-6H3v6zm10 0h8V11h-8v10zm0-18v6h8V3h-8z"),
            IsSelected = true
        });

        NavigationItems.Add(new NavigationItemViewModel
        {
            Title = "Analytics",
            Subtitle = "Deep-dive throughput distribution, p99 latency histograms & anomaly curves",
            Badge = "99.98%",
            IconGeometry = StreamGeometry.Parse("M5 9.2h3V19H5V9.2zM10.6 5h2.8v14h-2.8V5zm5.6 8H19v6h-2.8v-6z")
        });

        NavigationItems.Add(new NavigationItemViewModel
        {
            Title = "Processes",
            Subtitle = "Containerized microservices, worker daemons & real-time scheduler queues",
            Badge = "10",
            IconGeometry = StreamGeometry.Parse("M4 6h16v2H4zm0 5h16v2H4zm0 5h16v2H4z")
        });

        NavigationItems.Add(new NavigationItemViewModel
        {
            Title = "Settings",
            Subtitle = "Zero-trust policies, auto-scaling thresholds & telemetry retention rules",
            Badge = "v4.2",
            IconGeometry = StreamGeometry.Parse("M19.14 12.94c.04-.3.06-.61.06-.94 0-.32-.02-.64-.07-.94l2.03-1.58a.49.49 0 0 0 .12-.61l-1.92-3.32a.488.488 0 0 0-.59-.22l-2.39.96c-.5-.38-1.03-.7-1.62-.94l-.36-2.54a.484.484 0 0 0-.48-.41h-3.84c-.24 0-.43.17-.47.41l-.36 2.54c-.59.24-1.13.57-1.62.94l-2.39-.96c-.22-.08-.47 0-.59.22L2.74 8.87c-.12.21-.08.47.12.61l2.03 1.58c-.05.3-.09.63-.09.94s.02.64.07.94l-2.03 1.58a.49.49 0 0 0-.12.61l1.92 3.32c.12.22.37.29.59.22l2.39-.96c.5.38 1.03.7 1.62.94l.36 2.54c.05.24.24.41.48.41h3.84c.24 0 .44-.17.47-.41l.36-2.54c.59-.24 1.13-.56 1.62-.94l2.39.96c.22.08.47 0 .59-.22l1.92-3.32c.12-.22.07-.47-.12-.61l-2.01-1.58zM12 15.6c-1.98 0-3.6-1.62-3.6-3.6s1.62-3.6 3.6-3.6 3.6 1.62 3.6 3.6-1.62 3.6-3.6 3.6z")
        });

        _selectedNavItem = NavigationItems[0];
    }

    private void SelectNavigation(NavigationItemViewModel selected)
    {
        foreach (var nav in NavigationItems)
        {
            nav.IsSelected = ReferenceEquals(nav, selected);
        }

        SelectedNavItem = selected;

        // Contextually adapt filter or banner to demonstrate navigation interactivity
        if (selected.Title == "Analytics")
        {
            LastOperationBanner = "Switched to Analytics view: highlighting real-time ingress/egress telemetry vectors";
        }
        else if (selected.Title == "Processes")
        {
            ShowAnomaliesOnly = false;
            SelectedStatusFilter = "All";
            LastOperationBanner = "Switched to Processes view: inspecting all 10 distributed service workers";
        }
        else if (selected.Title == "Settings")
        {
            LastOperationBanner = "Switched to Settings view: use the Interactive Control Playground to tune runtime parameters";
        }
        else
        {
            LastOperationBanner = "System & Operations Command Hub active — all telemetry pipelines nominal";
        }
    }

    private void InitializeProcesses()
    {
        _allProcesses.AddRange(new[]
        {
            new SystemProcessItem
            {
                Pid = 4012,
                Name = "hyperion-ingress-gateway",
                ServiceGroup = "Edge Routing · Envoy",
                ClusterNode = "us-east-rack-01",
                Endpoint = "10.24.0.12:8443",
                Status = "Active",
                CpuPercent = 24.6,
                MemoryMb = 1840,
                LatencyText = "0.8 ms"
            },
            new SystemProcessItem
            {
                Pid = 4188,
                Name = "chronos-timeseries-engine",
                ServiceGroup = "Telemetry Store · Rust",
                ClusterNode = "us-east-rack-02",
                Endpoint = "10.24.1.04:9090",
                Status = "Active",
                CpuPercent = 38.2,
                MemoryMb = 3420,
                LatencyText = "1.4 ms"
            },
            new SystemProcessItem
            {
                Pid = 4209,
                Name = "aegis-zero-trust-verifier",
                ServiceGroup = "Security Mesh · mTLS",
                ClusterNode = "eu-west-core-01",
                Endpoint = "10.28.0.19:443",
                Status = "Active",
                CpuPercent = 16.4,
                MemoryMb = 920,
                LatencyText = "0.5 ms"
            },
            new SystemProcessItem
            {
                Pid = 4390,
                Name = "vortex-tensor-inference",
                ServiceGroup = "AI Compute · CUDA",
                ClusterNode = "gpu-node-alpha",
                Endpoint = "10.32.8.01:50051",
                Status = "Warning",
                CpuPercent = 79.5,
                MemoryMb = 3980,
                LatencyText = "14.2 ms"
            },
            new SystemProcessItem
            {
                Pid = 4451,
                Name = "nebula-distributed-cache",
                ServiceGroup = "In-Memory Grid · Redis",
                ClusterNode = "us-east-rack-01",
                Endpoint = "10.24.0.55:6379",
                Status = "Active",
                CpuPercent = 19.8,
                MemoryMb = 2650,
                LatencyText = "0.3 ms"
            },
            new SystemProcessItem
            {
                Pid = 4602,
                Name = "kafka-stream-replicator",
                ServiceGroup = "Event Backbone · JVM",
                ClusterNode = "eu-west-core-02",
                Endpoint = "10.28.4.11:9092",
                Status = "Warning",
                CpuPercent = 64.1,
                MemoryMb = 3110,
                LatencyText = "8.7 ms"
            },
            new SystemProcessItem
            {
                Pid = 4780,
                Name = "glacial-snapshot-archiver",
                ServiceGroup = "Cold Storage · S3 Sync",
                ClusterNode = "ap-south-vault-01",
                Endpoint = "10.40.2.09:7400",
                Status = "Idle",
                CpuPercent = 2.4,
                MemoryMb = 410,
                LatencyText = "3.1 ms"
            },
            new SystemProcessItem
            {
                Pid = 4895,
                Name = "pulse-health-orchestrator",
                ServiceGroup = "Control Plane · Go",
                ClusterNode = "us-east-rack-03",
                Endpoint = "10.24.2.10:8080",
                Status = "Active",
                CpuPercent = 11.2,
                MemoryMb = 640,
                LatencyText = "0.6 ms"
            },
            new SystemProcessItem
            {
                Pid = 5014,
                Name = "sentinel-audit-collector",
                ServiceGroup = "Compliance Log · eBPF",
                ClusterNode = "eu-west-core-01",
                Endpoint = "10.28.0.77:5140",
                Status = "Idle",
                CpuPercent = 3.8,
                MemoryMb = 520,
                LatencyText = "1.9 ms"
            },
            new SystemProcessItem
            {
                Pid = 5192,
                Name = "quantum-query-planner",
                ServiceGroup = "OLAP Engine · C++20",
                ClusterNode = "us-east-rack-02",
                Endpoint = "10.24.1.88:5432",
                Status = "Active",
                CpuPercent = 29.7,
                MemoryMb = 2190,
                LatencyText = "1.1 ms"
            }
        });
    }

    private void InitializeTelemetryChart()
    {
        var baseHeights = new[] { 38.0, 52.0, 46.0, 68.0, 58.0, 74.0, 63.0, 49.0, 82.0, 71.0, 59.0, 66.0 };
        var secondary = new[] { 26.0, 35.0, 32.0, 44.0, 40.0, 52.0, 45.0, 36.0, 60.0, 48.0, 42.0, 47.0 };

        for (var i = 0; i < baseHeights.Length; i++)
        {
            var secondsAgo = (baseHeights.Length - 1 - i) * 5;
            var h = baseHeights[i];
            TelemetryHistory.Add(new TelemetryPointViewModel
            {
                TimeSlot = secondsAgo == 0 ? "NOW" : $"-{secondsAgo}s",
                NormalizedHeight = h,
                SecondaryHeight = secondary[i],
                Label = $"{h:0}%",
                BarBrush = GetBarBrush(h)
            });
        }
    }

    private static IBrush GetBarBrush(double val)
    {
        if (val >= 78)
            return new SolidColorBrush(Color.Parse("#A855F7")); // Vibrant Violet
        if (val >= 60)
            return new SolidColorBrush(Color.Parse("#22D3EE")); // Bright Cyan
        return new SolidColorBrush(Color.Parse("#06B6D4"));     // Deep Cyan
    }

    private void OnTelemetryTick(object? sender, EventArgs e)
    {
        SystemClockText = DateTime.Now.ToString("HH:mm:ss 'UTC'");

        // Gently jitter CPU, Memory, Network around playground targets
        var cpuJitter = (_rng.NextDouble() - 0.48) * 3.2;
        CpuLoad = Math.Clamp(CpuTargetLoad + cpuJitter - (AutoScaleClusters ? 3.5 : 0.0), 6.0, 99.0);

        var memJitter = (_rng.NextDouble() - 0.5) * 1.1;
        MemoryUsagePercent = Math.Clamp(((MemoryPoolCapGb + memJitter) / 64.0) * 100.0, 8.0, 98.0);

        var netJitter = (_rng.NextDouble() - 0.46) * 24.0;
        var effectiveNet = Math.Clamp(NetworkBandwidthMbps + netJitter, 50.0, 1000.0);
        NetworkUsagePercent = Math.Clamp(effectiveNet / 10.0, 5.0, 99.5);

        // Update telemetry chart bars smoothly
        foreach (var point in TelemetryHistory)
        {
            var delta = (_rng.NextDouble() - 0.48) * 10.0;
            var target = (CpuLoad * 0.55) + (NetworkUsagePercent * 0.45) + delta;
            var clamped = Math.Clamp(target, 18.0, 96.0);
            point.NormalizedHeight = Math.Round(clamped, 0);
            point.SecondaryHeight = Math.Round(Math.Clamp(clamped * 0.68, 12.0, 76.0), 0);
            point.Label = $"{point.NormalizedHeight:0}%";
            point.BarBrush = GetBarBrush(point.NormalizedHeight);
        }

        // Subtle live process fluctuation
        if (_allProcesses.Count > 0)
        {
            var randomProc = _allProcesses[_rng.Next(_allProcesses.Count)];
            if (randomProc.Status != "Idle")
            {
                var shift = (_rng.NextDouble() - 0.48) * 2.8;
                randomProc.CpuPercent = Math.Clamp(randomProc.CpuPercent + shift, 3.0, 95.0);
            }
        }
    }

    private void RecalculateMetrics()
    {
        var scaleReduction = AutoScaleClusters ? 4.0 : 0.0;
        var securityOverhead = ZeroTrustTelemetry ? 2.2 : 0.0;

        CpuLoad = Math.Clamp(CpuTargetLoad - scaleReduction + securityOverhead, 5.0, 99.0);
        MemoryUsagePercent = Math.Clamp((MemoryPoolCapGb / 64.0) * 100.0, 6.0, 99.0);
        NetworkUsagePercent = Math.Clamp(NetworkBandwidthMbps / 10.0, 5.0, 100.0);

        // Reflect slider targets into telemetry bars immediately for responsive slider feel
        for (var i = 0; i < TelemetryHistory.Count; i++)
        {
            var wave = Math.Sin(i * 0.65) * 12.0;
            var h = Math.Clamp((CpuLoad * 0.5) + (NetworkUsagePercent * 0.4) + wave, 18.0, 96.0);
            TelemetryHistory[i].NormalizedHeight = Math.Round(h, 0);
            TelemetryHistory[i].SecondaryHeight = Math.Round(Math.Clamp((MemoryUsagePercent * 0.65) + (wave * 0.5), 12.0, 78.0), 0);
            TelemetryHistory[i].Label = $"{h:0}%";
            TelemetryHistory[i].BarBrush = GetBarBrush(h);
        }

        OnPropertyChanged(nameof(CpuBadgeText));
        OnPropertyChanged(nameof(NetworkDetailText));
        OnPropertyChanged(nameof(NetworkBadgeText));
    }

    public void ApplyFilter()
    {
        var query = SearchQuery?.Trim() ?? string.Empty;

        var matching = _allProcesses.Where(p =>
        {
            if (ShowAnomaliesOnly && p.Status != "Warning" && p.CpuPercent < 50.0)
                return false;

            if (SelectedStatusFilter != "All" && !string.Equals(p.Status, SelectedStatusFilter, StringComparison.OrdinalIgnoreCase))
                return false;

            if (!string.IsNullOrEmpty(query))
            {
                return p.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                       || p.ServiceGroup.Contains(query, StringComparison.OrdinalIgnoreCase)
                       || p.ClusterNode.Contains(query, StringComparison.OrdinalIgnoreCase)
                       || p.Status.Contains(query, StringComparison.OrdinalIgnoreCase)
                       || p.Pid.ToString().Contains(query, StringComparison.OrdinalIgnoreCase);
            }

            return true;
        }).ToList();

        FilteredProcesses.Clear();
        for (var i = 0; i < matching.Count; i++)
        {
            matching[i].RefreshRowParity(i % 2 == 0);
            FilteredProcesses.Add(matching[i]);
        }

        OnPropertyChanged(nameof(VisibleProcessCount));
        OnPropertyChanged(nameof(ActiveCount));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(IdleCount));
        OnPropertyChanged(nameof(FilterSummaryText));
    }

    private void CycleProcess(SystemProcessItem proc)
    {
        if (proc.Status == "Warning")
        {
            proc.Status = "Active";
            proc.CpuPercent = 22.4;
            proc.LatencyText = "0.9 ms";
            LastOperationBanner = $"Healed node '{proc.Name}' (PID {proc.Pid}) — latency restored to 0.9 ms";
        }
        else if (proc.Status == "Idle")
        {
            proc.Status = "Active";
            proc.CpuPercent = 18.0;
            proc.LatencyText = "1.1 ms";
            LastOperationBanner = $"Woke daemon '{proc.Name}' (PID {proc.Pid}) — assigned to active worker pool";
        }
        else
        {
            proc.Status = "Idle";
            proc.CpuPercent = 2.1;
            proc.LatencyText = "2.4 ms";
            LastOperationBanner = $"Drained & parked worker '{proc.Name}' (PID {proc.Pid}) into standby mode";
        }

        ApplyFilter();
    }

    private void SimulateLoadSpike()
    {
        CpuTargetLoad = 86.5;
        MemoryPoolCapGb = 52.8;
        NetworkBandwidthMbps = 920;

        foreach (var proc in _allProcesses.Take(4))
        {
            proc.CpuPercent = Math.Clamp(proc.CpuPercent + 24.0, 35.0, 94.0);
        }

        _allProcesses[1].Status = "Warning";
        _allProcesses[1].LatencyText = "11.6 ms";

        ApplyFilter();
        LastOperationBanner = "Synthetic traffic spike injected: 920 Mbps ingress burst across edge gateways";
    }

    private void OptimizeCluster()
    {
        AutoScaleClusters = true;
        CpuTargetLoad = 34.0;
        MemoryPoolCapGb = 28.4;
        NetworkBandwidthMbps = 540;

        foreach (var proc in _allProcesses)
        {
            if (proc.Status == "Warning")
            {
                proc.Status = "Active";
            }
            proc.CpuPercent = Math.Clamp(proc.CpuPercent * 0.58, 3.2, 42.0);
            proc.LatencyText = "0.6 ms";
        }

        ApplyFilter();
        LastOperationBanner = "Cluster optimization complete: healed degraded nodes & compacted heap buffers";
    }

    private void ResetPlayground()
    {
        SearchQuery = string.Empty;
        SelectedStatusFilter = "All";
        ShowAnomaliesOnly = false;
        AutoScaleClusters = true;
        ZeroTrustTelemetry = true;
        LiveStreamEnabled = true;
        CpuTargetLoad = 48.0;
        MemoryPoolCapGb = 36.4;
        NetworkBandwidthMbps = 685.0;

        LastOperationBanner = "Playground parameters reset to baseline production configuration";
    }
}

