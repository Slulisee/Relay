using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;
using static Relay.Ui;

namespace Relay
{
    public sealed partial class MainWindow
    {
        Button reviewImport;
        bool reportOpen;
        Grid ImportActivity(Grid activity){
            reviewImport=Btn("Review import",OpenImportReport,null,GoldDim,Gold);
            reviewImport.Height=30;
            Ui.Show(reviewImport,false);
            return Split(activity,reviewImport);
        }
        void UpdateImportActivity(){
            if(reviewImport!=null)Ui.Show(reviewImport,!reportOpen&&!app.ExportPending&&app.LastImport?.Issues.Length>0);
        }
        void AddImportLink(StackPanel panel){
            if(app.LastImport!=null)Add(panel,Btn("Import report",OpenImportReport,"arrow"));
        }
        static FrameworkElement ImportTotals(ImportReport report){
            var figures=Columns(-1,-1,-1);
            var track=Columns(-1,-1,-1);
            track.Height=4;
            int[] counts={report.Added,report.Duplicates,report.Issues.Length};
            string[] labels={"Added","Duplicates","Failed"};
            string[] colors={Mint,Lilac,Gold};
            for(int i=0;i<3;i++){
                string color=counts[i]==0?Muted:colors[i];
                var amount=T(counts[i].ToString("N0"),23,color,true);
                var caption=Note(labels[i],Muted,12);
                Put(figures,Col(amount,caption),i);
                track.ColumnDefinitions[i].Width=new GridLength(counts[i],GridUnitType.Star);
                if(counts[i]>0)Put(track,new Border{Background=B(color),Margin=new Thickness(0,0,i==2?0:2,0)},i);
            }
            return Col(figures,Space(track,0,9));
        }

        void OpenImportReport(){
            var report=app.LastImport;
            if(report==null){OpenActivity();return;}
            var panel=PanelView("Import report");
            reportOpen=true;UpdateImportActivity();
            panelCleanup=()=>{reportOpen=false;UpdateImportActivity();};
            var dest=Loc.Raw(report.Board,14,Ink,true);dest.ToolTip=report.Board;
            var top=Columns(0,-1);
            Put(top,Space(Icon("board",Muted,15),0,0,7));Put(top,dest,1);
            Add(panel,top,1);
            Add(panel,ImportTotals(report),9);
            if(report.Skipped>0)Add(panel,Note(report.Skipped+" skipped during folder scans",Muted,12),6);
            bool original=app.CanRetryHere(report);
            string board=null;
            bool failed=report.Issues.Length!=0;
            var clear=Btn("Dismiss",()=>{app.DismissImport(report);ClosePanel();});
            var all=Btn("Retry failed files",()=>app.RetryImport(report,null,null,board),null,Ink,Bg);
            var content=Col();
            var progress=Note("",Gold);Ui.LiveRegion(progress);
            Add(panel,progress,5);
            if(failed&&!original){
                Add(panel,Note("The destination changed. Choose a board and retry.",Gold));
                Add(panel,Pick("Board",app.Boards.ToList(),"Choose a board",value=>{
                    board=value;all.IsEnabled=!Live.Busy&&app.Boards.Contains(board);
                }));
            }
            if(failed){
                const int size=8;
                var issues=report.Issues;
                var list=Col();
                int start=0;
                void Page(int offset,bool focus){
                    list.Children.Clear();start=offset;
                    if(report.Issues.Length>size){
                        var prev=Btn("Previous",()=>Page(Math.Max(0,start-size),true));
                        var next=Btn("Next",()=>Page(start+size,true));
                        prev.IsEnabled=start>0;next.IsEnabled=start+size<issues.Length;
                        string range=issues.Length==0?"0":(start+1)+"–"+Math.Min(start+size,issues.Length)+" / "+issues.Length;
                        var counter=T(range,12,Muted,true);
                        counter.HorizontalAlignment=HorizontalAlignment.Center;
                        var pager=Columns(-1,103,-1);
                        Put(pager,prev);Put(pager,counter,1);Put(pager,next,2);
                        Add(list,pager,8);
                    }
                    if(issues.Length==0)Add(list,Note("No files match this search."));
                    foreach(var issue in issues.Skip(start).Take(size)){
                        Add(list,new Border{Height=1,Background=B(Line)},14);
                        string name=String.IsNullOrEmpty(issue.Name)?Loc.Text("Unknown file"):issue.Name;
                        var title=Loc.Raw(name,15,Ink,true);
                        string folder;
                        try{folder=Path.GetDirectoryName(issue.Path);}
                        catch(ArgumentException){folder="";}
                        var path=Loc.Raw(folder,12,Muted);path.FlowDirection=FlowDirection.LeftToRight;
                        var info=Col(title,Space(path,0,2));info.ToolTip=issue.Path;
                        var row=Columns(-1,0);Put(row,Space(info,0,0,5));
                        if(original){
                            var retry=Btn("",()=>app.RetryImport(report,issue),"retry",Tile,Ink,"Retry file");
                            var findFile=Btn("",()=>{
                                var picker=new OpenFileDialog{Title=Loc.Text("Choose another file"),Filter=AudioFilter};
                                if(picker.ShowDialog(this)==true)app.RetryImport(report,issue,picker.FileName);
                            },"search",Tile,Ink,"Choose another file");
                            foreach(var b in new[]{retry,findFile}){
                                string label=b==retry?"Retry file":"Choose another file";
                                AutomationProperties.SetName(b,Loc.Text(label)+" · "+issue.Path);
                                AutomationProperties.SetHelpText(b,Loc.Text(issue.Reason));
                            }
                            Put(row,Row(issue.Folder?null:Space(findFile,0,0,6),retry),1);
                        }
                        Add(list,row,11);
                        Add(list,Note(issue.Reason,Gold),5);
                    }
                    if(focus){panelScroll.ScrollToTop();panelTitle.Focus();}
                }
                if(issues.Length>size){
                    var search=Entry("","Filter by name or folder");
                    search.TextChanged+=(s,e)=>{
                        string term=search.Text.Trim();
                        issues=term.Length==0?report.Issues:report.Issues.Where(x=>x.Path.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                        Page(0,false);
                    };
                    Add(content,Labeled("Filter by name or folder",Field(search)),6);
                }
                Page(0,false);Add(content,list,0);
                Footer(Pair(clear,all,8));
            }else{
                Add(content,Note("Nothing left to retry.",Mint),8);
                Footer(clear);
            }
            Add(panel,content,0);
            void Update(){
                if(report!=app.LastImport||original!=app.CanRetryHere(report)){
                    OpenImportReport();return;
                }
                bool busy=Live.Busy;
                if(content.IsEnabled==busy){
                    clear.IsEnabled=content.IsEnabled=!busy;
                    all.IsEnabled=!busy&&(original||board!=null&&app.Boards.Contains(board));
                }
                Ui.Show(progress,busy);
                if(busy&&progress.Text!=Loc.Text(Live.Activity))progress.Text=Live.Activity??"";
            }
            all.IsEnabled=original;
            panelTick=Update;Update();
        }
    }
}
