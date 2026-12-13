using ClassroomGuard.Core.Persistence;
using Microsoft.Extensions.Logging;

namespace ClassroomGuard.Core.Sessions;

public sealed record Lease(string Kind, string Owner, string Teacher, string Id, DateTimeOffset Deadline, int Seconds);
public sealed record SessionNotice(string Kind, string Teacher, DateTimeOffset Deadline, int RemainingSeconds);

/// <summary>Write the undo record before applying. Keep it until restoration succeeds.
/// An agent restart always rolls back the previous process's leases.</summary>
public sealed class SessionCoordinator
{
    private readonly AtomicJsonStore<List<Lease>> journal;
    private readonly TimeProvider clock;
    private readonly Dictionary<string, Lease> active = new();
    private readonly Dictionary<string, (long Start, long Last, TimeSpan Limit)> times = new();
    private readonly Action<Lease> undo;

    public SessionCoordinator(string path, ILogger logger, Action<Lease> restore, TimeProvider? time = null)
    {
        journal = new(path, () => new(), logger);
        clock = time ?? TimeProvider.System;
        undo = restore;
        if (File.Exists(path))
            foreach (var lease in journal.Load()) active.Add(lease.Kind, lease);
        foreach (var lease in active.Values.ToArray()) Release(lease);
    }

    public Lease? Find(string kind) => active.GetValueOrDefault(kind);
    public List<string> Ids(string owner) => active.Values.Where(l=>l.Owner==owner).Select(l=>l.Id).ToList();
    public bool Any => active.Count != 0;

    public void Start(Lease lease, Action apply)
    {
        Expire();
        if (string.IsNullOrWhiteSpace(lease.Owner) || string.IsNullOrWhiteSpace(lease.Id)
            || lease.Seconds is < 30 or > 300 || lease.Deadline <= clock.GetUtcNow()
            || lease.Deadline > clock.GetUtcNow().AddHours(8))
            throw new ArgumentException("Invalid restriction lifetime");
        if (active.TryGetValue(lease.Kind, out var prior))
        {
            if (prior.Owner == lease.Owner && prior.Id == lease.Id) return;
            throw new InvalidOperationException("Restriction is already owned");
        }
        journal.Save(active.Values.Append(lease).ToList());
        active.Add(lease.Kind, lease);
        var tick = clock.GetTimestamp();
        times[lease.Kind] = (tick, tick, lease.Deadline - clock.GetUtcNow());
        try { apply(); }
        catch { Release(lease); throw; }
    }

    public void Heartbeat(string owner, IReadOnlyCollection<string> ids)
    {
        Expire();
        foreach (var lease in active.Values.Where(l => l.Owner == owner && ids.Contains(l.Id)))
        {
            var stamp = times[lease.Kind];
            times[lease.Kind] = (stamp.Start, clock.GetTimestamp(), stamp.Limit);
        }
    }

    public bool Stop(string kind, string owner, string? id = null)
    {
        if (!active.TryGetValue(kind, out var lease)) return false;
        if (lease.Owner != owner || (id != null && id != lease.Id))
            throw new UnauthorizedAccessException("Restriction belongs to a different session");
        Release(lease);
        return true;
    }

    public int StopOwned(string owner, IReadOnlyCollection<string> snapshot)
    {
        var matches = active.Values.Where(l => l.Owner == owner && snapshot.Contains(l.Id)).ToArray();
        foreach (var lease in matches) Release(lease);
        return matches.Length;
    }

    public void Expire()
    {
        foreach (var lease in active.Values.ToArray())
            if (Remaining(lease) <= 0) Release(lease);
    }

    private int Remaining(Lease lease)
    {
        var stamp = times[lease.Kind];
        var absolute = (lease.Deadline - clock.GetUtcNow()).TotalSeconds;
        var duration = (stamp.Limit - clock.GetElapsedTime(stamp.Start)).TotalSeconds;
        var heartbeat = lease.Seconds - clock.GetElapsedTime(stamp.Last).TotalSeconds;
        return Math.Max(0, (int)Math.Ceiling(Math.Min(absolute, Math.Min(duration, heartbeat))));
    }

    public List<SessionNotice> Notices() => active.Values.Select(l =>
        new SessionNotice(l.Kind, l.Teacher, l.Deadline, Remaining(l))).ToList();

    private void Release(Lease lease)
    {
        undo(lease);
        journal.Save(active.Values.Where(l => l.Kind != lease.Kind).ToList());
        active.Remove(lease.Kind);
        times.Remove(lease.Kind);
    }
}
