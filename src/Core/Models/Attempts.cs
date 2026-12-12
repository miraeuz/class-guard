namespace ClassroomGuard.Core.Models;
public sealed class AttemptView
{
    public string Id {get;set;}="";
    public TestPackage Test {get;set;}=new();
    public int[] Answers {get;set;}=Array.Empty<int>();
    public DateTimeOffset? Deadline {get;set;}
    public bool Paused {get;set;}
    public double? RemainingSeconds {get;set;}
    public bool Finished {get;set;}
    public int Correct {get;set;}
    public string StudentName {get;set;}="";
    public bool TeacherReceived {get;set;}
    public DateTimeOffset? FinishedAt {get;set;}
    public string Delivery {get;set;}="Saved";
}
public sealed class StoredAttempt
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string OwnerSid {get;set;}="";
    public TestPackage Test {get;set;}=new();
    public int[] Answers {get;set;}=Array.Empty<int>();
    public DateTimeOffset Started {get;set;}=DateTimeOffset.UtcNow;
    public DateTimeOffset? Deadline {get;set;}
    public bool Paused {get;set;}
    public double? RemainingSeconds {get;set;}
    public bool Finished {get;set;}
    public int Correct {get;set;}
    public string StudentName {get;set;}="";
    public bool TeacherReceived {get;set;}
    public DateTimeOffset? FinishedAt {get;set;}
    public string Delivery {get;set;}="Saved";
    public List<string> TimingHistory {get;set;}=new();
    public AttemptView View()
    {
        var test=new TestPackage{Id=Test.Id,Title=Test.Title,ClassName=Test.ClassName,Subject=Test.Subject,TimeLimitMinutes=Test.TimeLimitMinutes,
            SingleAttempt=Test.SingleAttempt,ShowReviewAfterFinish=Test.ShowReviewAfterFinish,
            Questions=Test.Questions.Select(q=>q.Copy(Finished && Test.ShowReviewAfterFinish)).ToList()};
        return new(){StudentName=StudentName,FinishedAt=FinishedAt,TeacherReceived=TeacherReceived,Id=Id,Test=test,Answers=(int[])Answers.Clone(),Deadline=Deadline,Paused=Paused,RemainingSeconds=RemainingSeconds,Finished=Finished,Correct=Correct,Delivery=Delivery};
    }
}
