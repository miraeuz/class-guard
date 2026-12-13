using System.Text.Json;
using ClassroomGuard.Admin.Services;
using ClassroomGuard.Core.Net;
using ClassroomGuard.Core.Security;

internal static class LinuxServiceChecks
{
    // Only launched by tests/install-linux.sh in a disposable runner with a generated classroom.
    public static async Task<int> Run(string operation,string folder)
    {
        if(!OperatingSystem.IsLinux() || Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true")
            throw new InvalidOperationException("Use a disposable hosted Ubuntu runner.");
        var secret=Environment.GetEnvironmentVariable("CG_SAMPLE_PASSPHRASE")??throw new ArgumentException("Missing test configuration");
        using var identity=OperatorProfile.Open(folder,"SAMPLE-"+secret);
        if(operation=="issue")return 0;
        var enrollment=JsonSerializer.Deserialize<DeviceEnrollment>(File.ReadAllText(Path.Combine(folder,"device.json")))!;
        var device=new MachineInfo { Ip="127.0.0.1",Port=8787,Name="SAMPLE",MachineId=enrollment.MachineId };
        var transport=new AdminClient(OperatorProfile.Classroom(secret),
            new Dictionary<string,string>{{device.MachineId,enrollment.CertificateSha256}},identity);
        var status=await transport.SendAsync(device,new(){Command=NetCommand.GetStatus});
        if(operation=="revoked")
        {
            if(status.Ok || !status.Message.Contains("enrollment rejected"))throw new Exception("Revocation was not confirmed.");
            Console.WriteLine("PASS revoked test controller rejected by installed Linux service");
            return 0;
        }
        if(!status.Ok || status.Machine?.MachineId!=device.MachineId || status.Health==null)
            throw new Exception("Agent did not return authenticated device status. "+status.Message);
        var declined=await transport.SendAsync(device,new(){Command=NetCommand.Announce,Announcement="SAMPLE"});
        if(declined.Ok || declined.Message!="Desktop offline")throw new Exception("Missing desktop must be explicit. "+declined.Message);
        Console.WriteLine("PASS installed Linux TLS service and desktop-offline receipt");
        return 0;
    }
}
