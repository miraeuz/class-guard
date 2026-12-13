using ClassroomGuard.Core.Net;
using System.Collections.Concurrent;

namespace ClassroomGuard.Admin.Services;

public sealed class LeaseClient : IAdminClient, IDisposable
{
    private readonly IAdminClient client;
    private readonly ConcurrentDictionary<(string Device, NetCommand Command), (MachineInfo Device, string Id)> active = new();
    private readonly CancellationTokenSource lifetime = new();
    public int Seconds { get; set; } = 90;

    public LeaseClient(IAdminClient client)
    {
        this.client = client;
        _ = RenewAsync(lifetime.Token);
    }

    private async Task RenewAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(stop))
            {
                var groups = active.Values.GroupBy(v => v.Device.MachineId);
                await Task.WhenAll(groups.Select(async group =>
                {
                    var request = new NetRequest { Command = NetCommand.Heartbeat, Renew = group.Select(x => x.Id).ToList() };
                    if (stop.IsCancellationRequested) return;
                    NetResponse response;
                    try { response=await client.SendAsync(group.First().Device, request, 4200); }
                    catch (Exception) { return; } // A failed PC must not end renewal for other PCs.
                    if (response.Ok)
                        foreach (var key in active.Keys.Where(k => k.Device == group.Key))
                            if (active.TryGetValue(key, out var current) && request.Renew.Contains(current.Id)
                                && !response.ActiveIds.Contains(current.Id))
                                active.TryRemove(new(key, current));
                }));
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }

    public async Task<NetResponse> SendAsync(MachineInfo machine, NetRequest request, int timeoutMs=10000)
    {
        var device=machine.Snapshot();
        request.LeaseSeconds=Math.Clamp(Seconds,30,300);
        var response=await client.SendAsync(device,request,timeoutMs);
        if (response.Ok && response.ActiveIds.Contains(request.OperationId))
            active[(device.MachineId,request.Command)]=(device,request.OperationId);
        return response;
    }

    public IReadOnlyList<(MachineInfo Device, string[] Ids)> Owned() =>
        active.Values.GroupBy(entry=>entry.Device.MachineId)
            .Select(group=>(group.First().Device.Snapshot(),group.Select(entry=>entry.Id).Distinct().ToArray())).ToList();

    // Once Stop is requested, never renew that frozen set even if a PC is offline.
    public void StopRenewing(string deviceId, string[] ids)
    {
        foreach(var entry in active.Where(p=>p.Key.Device==deviceId && ids.Contains(p.Value.Id)))
            active.TryRemove(entry);
    }

    public void Dispose() { lifetime.Cancel(); lifetime.Dispose(); }
}
