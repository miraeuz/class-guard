using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ClassroomGuard.Core.Models;
namespace ClassroomGuard.StudentShell;
public partial class MainWindow
{
    private void NextBlank(object sender,RoutedEventArgs e)=>JumpTo(i=>_answers[i]<0);
    private void NextStar(object sender,RoutedEventArgs e)=>JumpTo(i=>_flagged.Contains(i));
    private void JumpTo(Func<int,bool> match)
    {
        for(int n=1;n<=_answers.Length;n++)
        {
            var i=(_qIndex+n)%_answers.Length;
            if(match(i)){_qIndex=i;RenderQuestion();DashboardScroll.ScrollToTop();return;}
        }
    }
    private void UpdateQuestionPalette()
    {
        if(_currentTest is null)return;
        BlankButton.IsEnabled=_answers.Any(a=>a<0);StarButton.IsEnabled=_flagged.Count>0;
        TestPalette.Children.Clear();
        for(int i=0;i<_answers.Length;i++)
        {
            var index=i;
            var button=new Button {Content=$"{i+1}"+(_flagged.Contains(i)?"★":""),MinWidth=42,Height=38,Margin=new Thickness(3),Padding=new Thickness(4),Style=(Style)FindResource("BtnGhost"),FontWeight=i==_qIndex?FontWeights.Bold:FontWeights.Normal,ToolTip=$"Savol {i+1}: "+(_answers[i]>=0?"javob berilgan":"javobsiz")};
            if(i==_qIndex) button.Style=(Style)FindResource("BtnPrimary");
            else {
                button.SetResourceReference(Control.BackgroundProperty,_answers[i]>=0?"SuccessSoft":"BgInput");
                button.SetResourceReference(Control.ForegroundProperty,_answers[i]>=0?"Success":"Text");
            }
            button.Click+=(_,_)=>{_qIndex=index;RenderQuestion();DashboardScroll.ScrollToTop();};TestPalette.Children.Add(button);
        }
        TestCompletion.Maximum=_answers.Length;TestCompletion.Value=_answers.Count(x=>x>=0);
        TestFlagButton.Content=_flagged.Contains(_qIndex)?"★ Belgilangan":"☆ Belgilash";
        TestProgressText.Text=$"Savol {_qIndex+1}/{_answers.Length} · Javob berilgan: {_answers.Count(x=>x>=0)} · Javobsiz: {_answers.Count(x=>x<0)} · ★ {_flagged.Count}";
    }
    private void OnFlagQuestion(object sender,RoutedEventArgs e){if(!_flagged.Add(_qIndex))_flagged.Remove(_qIndex);UpdateQuestionPalette();}
    private async void OnClearAnswer(object sender,RoutedEventArgs e)
    {
        if(_attempt is null || _attempt.Finished || _attempt.Paused || _finishing)return;
        _answers[_qIndex]=-1;RenderQuestion();await SaveAnswersAsync();
    }
    private void BuildTestReview(AttemptView view)
    {
        TestReviewPanel.Children.Clear();
        if(!view.Test.ShowReviewAfterFinish)return;
        TestReviewPanel.Children.Add(new TextBlock{Text="Javoblar tahlili",FontSize=20,FontWeight=FontWeights.Bold,Margin=new Thickness(0,0,0,12)});
        for(int i=0;i<view.Test.Questions.Count;i++)
        {
            var q=view.Test.Questions[i];if(q.CorrectIndex<0 || q.CorrectIndex>=q.Options.Count)continue;
            var answer=view.Answers[i];var selected=answer>=0 && answer<q.Options.Count?q.Options[answer]:"Javob berilmagan";
            var row=new TextBlock{Text=$"{i+1}. {q.Text}\nSizning javobingiz: {selected}\nTo‘g‘ri javob: {q.Options[q.CorrectIndex]}\n{q.Explanation}",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,18)};
            row.SetResourceReference(TextBlock.ForegroundProperty,answer==q.CorrectIndex?"Success":"Text");
            TestReviewPanel.Children.Add(row);
        }
    }
}
