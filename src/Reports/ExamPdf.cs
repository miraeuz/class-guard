using System.IO;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using ClassroomGuard.Core.Models;
namespace ClassroomGuard.Admin.Services;

internal static class ExamPdf
{
    private sealed class Fonts:IFontResolver
    {
        public byte[] GetFont(string faceName)=>File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory,"Fonts",faceName+".ttf"));
        public FontResolverInfo ResolveTypeface(string familyName,bool bold,bool italic)=>new(bold?"DejaVuSans-Bold":"DejaVuSans");
    }
    static ExamPdf()=>GlobalFontSettings.FontResolver=new Fonts();
    private static XSolidBrush Ink(int r,int g,int b)=>new(XColor.FromArgb(r,g,b));
    public static void Write(ExamReport r,string student,Stream output)
    {
        using var doc=new PdfDocument();
        doc.Info.Title=r.Test.Title+" · "+student;
        doc.Info.Author="Muhammadiev Jahongirxon";
        XGraphics g=null!;
        var navy=Ink(23,34,65);var sub=Ink(75,87,113);var violet=Ink(89,64,207);var green=Ink(5,117,89);var red=Ink(177,53,64);
        XFont Font(double n,bool bold=false)=>new("DejaVu Sans",n,bold?XFontStyleEx.Bold:XFontStyleEx.Regular);
        var tiny=Font(8);var body=Font(10);var bold=Font(10,true);var title=Font(18,true);
        double y=0;
        void Text(string s,XFont font,XBrush ink,double x,double top)=>g.DrawString(s,font,ink,x,top,XStringFormats.TopLeft);
        void Page()
        {
            g?.Dispose();
            var page=doc.AddPage();page.Width=XUnit.FromPoint(595);page.Height=XUnit.FromPoint(842);
            g=XGraphics.FromPdfPage(page);
            g.DrawRectangle(violet,36,32,6,14);
            Text("ClassroomGuard    /    TEST NATIJASI",bold,navy,51,33);
            Text((r.FinishedAt??r.Started).ToLocalTime().ToString("dd.MM.yyyy    HH:mm"),body,sub,451,33);
            g.DrawLine(new XPen(Ink(218,222,235).Color),36,791,559,791);
            Text("Muhammadiev Jahongirxon    /    "+r.Id,tiny,sub,36,803);
            Text($"{doc.PageCount} - bet",tiny,sub,514,803);y=66;
        }
        void Room(double height){if(y+height>778)Page();}
        void Lines(string value,XFont f,XBrush color,int offset=0,double step=15)
        {
            foreach(var paragraph in value.Replace("\r","").Replace("\t","    ").Split('\n'))
            {
                var part=paragraph;
                do
                {
                    Room(step);
                    int lo=1,hi=Math.Min(part.Length,220);
                    while(lo<hi)
                    {
                        int mid=(lo+hi+1)/2;
                        if(g.MeasureString(part[..mid],f).Width<=522-offset)lo=mid;else hi=mid-1;
                    }
                    int take=part.Length==0?0:lo;
                    if(take<part.Length)
                    {
                        var space=part.LastIndexOf(' ',take-1);
                        if(space>take/2)take=space+1;
                        if(take>1 && char.IsHighSurrogate(part[take-1]))take--;
                    }
                    Text(part[..take],f,color,36+offset,y);y+=step;part=part[take..];
                }while(part.Length>0);
            }
        }
        Page();
        Lines(r.Test.Title,title,navy,0,24);y+=4;
        Lines(student+"   /   "+r.Pc,bold,violet);
        Lines(string.Join("   ·   ",new[]{r.Test.ClassName,r.Test.Subject,r.FinishedAt is null?"Arxiv · boshlanish sanasi":$"Boshlanish {r.Started.ToLocalTime():HH:mm}   ·   Yakun {r.FinishedAt.Value.ToLocalTime():HH:mm}"}.Where(s=>s.Length>0)),body,sub);
        y+=10;Room(100);
        g.DrawRectangle(Ink(241,242,252),36,y,523,64);
        var values=new[]{$"{100d*r.Correct/r.Answers.Length:0.#}%",$"{r.Correct} / {r.Answers.Length}",(r.Answers.Length-r.Correct-r.Skipped).ToString(),r.Skipped.ToString()};
        for(int i=0;i<4;i++)
        {
            Text(new[]{"NATIJA","TO‘G‘RI","XATO","JAVOBSIZ"}[i],tiny,sub,52+130*i,y+10);
            Text(values[i],title,new[]{violet,green,red,navy}[i],52+130*i,y+25);
        }
        y+=84;Lines("Savollar bo‘yicha tahlil",Font(13,true),navy,0,21);
        for(int i=0;i<r.Answers.Length;i++)
        {
            var q=r.Test.Questions[i];int a=r.Answers[i];bool ok=a==q.CorrectIndex;
            Room(80);y+=6;
            Lines($"{i+1:00}    {(ok?"To‘g‘ri":a<0?"Javobsiz":"Xato")}    {q.Topic}",bold,ok?green:a<0?sub:red);
            Lines(q.Text,body,navy,14);
            if(q.Code.Length>0)Lines(q.Code,Font(9),sub,14,13);
            if(q.Latex.Length>0)Lines(q.Latex,body,sub,14);
            string Choice(int n)=>n<0?"—":$"{(char)(65+n)}. {q.Options[n]}";
            Lines("Javob    "+Choice(a),body,ok?green:sub,14);
            if(!ok)Lines("To‘g‘ri javob    "+Choice(q.CorrectIndex),body,green,14);
            y+=6;
        }
        g.Dispose();doc.Save(output,false);
    }
}
