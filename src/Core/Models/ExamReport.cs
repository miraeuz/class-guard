using System.Text.Json.Serialization;
namespace ClassroomGuard.Core.Models;

// Only sent over the authenticated management channel. No student SID is exported.
public sealed record ExamReport(string Id,string MachineId,string Pc,string StudentName,
    DateTimeOffset Started,DateTimeOffset? FinishedAt,TestPackage Test,int[] Answers)
{
    [JsonIgnore] public int Correct => Answers.Where((a,i)=>a==Test.Questions[i].CorrectIndex).Count();
    [JsonIgnore] public int Skipped => Answers.Count(a=>a<0);
    public void Validate(string expectedDevice)
    {
        if(!Guid.TryParseExact(Id,"N",out _) || string.IsNullOrWhiteSpace(MachineId) || MachineId!=expectedDevice ||
            MachineId.Length>128 || string.IsNullOrWhiteSpace(Pc) || Pc.Length>128 || StudentName is null ||
            StudentName.Length>80 || StudentName.Any(char.IsControl) || Started==default)
            throw new InvalidDataException("Hisobot manbasi yoki identifikatori noto‘g‘ri.");
        var policy=EnforcementState.FailClosedDefault();
        policy.Tests.Add(Test);
        PolicyValidator.Validate(policy);
        if(Answers is null || Answers.Length!=Test.Questions.Count || Answers.Where((n,i)=>n< -1||n>=Test.Questions[i].Options.Count).Any())
            throw new InvalidDataException("Javoblar savollarga mos emas.");
    }
}
