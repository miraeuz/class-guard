using ClassroomGuard.Core.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

if (!OperatingSystem.IsLinux()) return 2;
if (args.Length > 0 && args is not ["--check"])
{
    Console.Error.WriteLine("Usage: ClassroomGuard.Agent.Linux [--check]");
    return 2;
}

var builder = Host.CreateApplicationBuilder(Array.Empty<string>());
builder.Services.AddSystemd();
if(args is ["--check"])builder.Services.AddHostedService<ReadinessService>();
else builder.Services.AddHostedService<LinuxAgent>();
using var host = builder.Build();
if (args is ["--check"])
{
    await host.StartAsync();
    await host.StopAsync();
    return 0;
}
await host.RunAsync();
return 0;

sealed class ReadinessService(ILogger<ReadinessService> log) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Validate an in-memory policy to catch an incompatible Core assembly.
        PolicyValidator.Validate(EnforcementState.FailClosedDefault());
        log.LogInformation("Unverified | Linux agent host ready. No listener, viewing or enforcement is active.");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        log.LogInformation("Linux agent host stopped.");
        return Task.CompletedTask;
    }
}
