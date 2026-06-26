using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WizeVision.Attendance.Agent.Api;
using WizeVision.Attendance.Agent.Configuration;
using WizeVision.Attendance.Agent.Data;
using WizeVision.Attendance.Agent.Logging;
using WizeVision.Attendance.Agent.Machine;
using WizeVision.Attendance.Agent.Security;
using WizeVision.Attendance.Agent.Services;
using WizeVision.Attendance.Agent.Workers;
using WizeVision.Attendance.Agent.ViewModels;
using WizeVision.Attendance.Agent.Views;
using WizeVision.Attendance.Agent.Tray;

namespace WizeVision.Attendance.Agent.Bootstrap;

public static class DependencyInjection
{
    public static IServiceCollection AddWizeVisionAgent(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var appOptions = BindRequired<AppOptions>(
            configuration,
            AppOptions.SectionName);

        var apiOptions = BindRequired<ApiOptions>(
            configuration,
            ApiOptions.SectionName);
        apiOptions.Validate();

        var attendanceOptions = BindRequired<AttendanceOptions>(
            configuration,
            AttendanceOptions.SectionName);
        attendanceOptions.Validate();

        var storageOptions = BindRequired<StorageOptions>(
            configuration,
            StorageOptions.SectionName);
        storageOptions.Validate();

        var diagnosticsOptions = BindRequired<DiagnosticsOptions>(
            configuration,
            DiagnosticsOptions.SectionName);
        diagnosticsOptions.Validate();

        services.AddSingleton(appOptions);
        services.AddSingleton(apiOptions);
        services.AddSingleton(attendanceOptions);
        services.AddSingleton(storageOptions);
        services.AddSingleton(diagnosticsOptions);

        services.AddSingleton<LogPaths>();

        services.AddSingleton<InMemoryLogSink>();
        services.AddSingleton<ILogBufferService>(
            provider => provider.GetRequiredService<InMemoryLogSink>());

        services.AddDbContextFactory<AppDbContext>(options =>
        {
            options.UseSqlite(storageOptions.GetSqliteConnectionString());
        });

        services.AddSingleton<IAppRepository, AppRepository>();

        services.AddSingleton<ISecureTokenStore, DpapiSecureTokenStore>();

        services.AddSingleton<IMachineIdentityService, MachineIdentityService>();
        services.AddSingleton<IIdleDetectionService, WindowsIdleDetectionService>();

        services.AddSingleton<IClockService, ClockService>();

        services.AddSingleton<ISessionService, SessionService>();
        services.AddSingleton<IOfflineQueueService, OfflineQueueService>();
        services.AddSingleton<IAppStateService, AppStateService>();
        services.AddSingleton<IScreenLockService, ScreenLockService>();

        // Tray
        services.AddSingleton<ITrayService, TrayService>();

        // ViewModels
        services.AddSingleton<LoginViewModel>();
        services.AddSingleton<LockViewModel>();
        services.AddSingleton<ResumeViewModel>();
        services.AddSingleton<AutoCheckoutWarningViewModel>();
        services.AddSingleton<TrayStatusViewModel>();
        services.AddSingleton<DiagnosticsViewModel>();

        // Windows
        services.AddSingleton<LoginWindow>();
        services.AddSingleton<LockWindow>();
        services.AddSingleton<ResumeWindow>();
        services.AddSingleton<AutoCheckoutWarningWindow>();
        services.AddSingleton<TrayStatusWindow>();
        services.AddSingleton<DiagnosticsWindow>();

        services.AddHttpClient<IApiClient, ApiClient>();

        services.AddHostedService<HeartbeatWorker>();
        services.AddHostedService<IdleMonitorWorker>();
        services.AddHostedService<SyncWorker>();
        services.AddHostedService<CleanupWorker>();


        return services;
    }

    private static T BindRequired<T>(
        IConfiguration configuration,
        string sectionName)
        where T : class, new()
    {
        var section = configuration.GetSection(sectionName);

        if (!section.Exists())
        {
            throw new InvalidOperationException(
                $"Configuration section '{sectionName}' is missing in appsettings.json.");
        }

        var value = section.Get<T>();

        if (value is null)
        {
            throw new InvalidOperationException(
                $"Configuration section '{sectionName}' could not be bound.");
        }

        return value;
    }
}