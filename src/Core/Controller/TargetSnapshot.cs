using ClassroomGuard.Core.Net;
namespace ClassroomGuard.Admin.Services;

public sealed record TargetSnapshot(string Scope, MachineInfo[] Devices, int Excluded)
{
    public static TargetSnapshot Freeze(string scope, IEnumerable<MachineInfo> candidates,
        Func<MachineInfo, bool> eligible)
    {
        var all = candidates.ToArray();
        var devices = all.Where(m=>!string.IsNullOrWhiteSpace(m.MachineId)).GroupBy(m => m.MachineId).Where(g => g.Count() == 1)
            .Select(g => g.Single()).Where(eligible).Select(m => m.Snapshot()).ToArray();
        return new(scope, devices, all.Length - devices.Length);
    }

    public string Summary => $"{Scope} · {Devices.Length} ta qurilma · {Excluded} ta o‘tkaziladi";
}
