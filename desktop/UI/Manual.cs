using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using static Relay.Ui;

namespace Relay
{
    internal sealed class Article {
        internal string Page,Title,Body;
        internal static List<Article> Read(string path){
            var articles=new List<Article>();
            var file=new FileInfo(path);
            if(!file.Exists||file.Length>2000000)return articles;
            string page="",heading="";
            var body=new StringBuilder();
            Action flush=()=>{
                string text=body.ToString().Trim();body.Clear();
                if(text.Length==0)return;
                articles.Add(new Article{Page=page,Title=heading,Body=text});
            };
            foreach(string line in File.ReadLines(path)){
                if(line.StartsWith("# ")||line.StartsWith("## ")){
                    flush();heading=line.TrimStart('#',' ');
                    if(line.StartsWith("# "))page=heading;
                }else if(line!="---"&&!line.StartsWith("~~~")&&!line.StartsWith("```")){
                    var clean=Regex.Replace(line,@"\[([^\]]+)\]\([^)]+\)","$1");
                    if(clean.StartsWith("|")){
                        if(clean.Trim('|',' ','-',':')=="")continue;
                        clean=clean.Trim('|').Trim().Replace(" | ","   →   ");
                    }
                    body.AppendLine(clean.TrimStart().Replace("**","").Replace("`","").Replace("### ",""));
                }
            }
            flush();return articles;
        }
        internal int Rank(string[] terms){
            int score=0;
            foreach(string term in terms){
                if(Title.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)score+=5;
                else if(Body.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)score++;
                else if(Page.IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)return -1;
            }
            return score;
        }
    }

    public sealed partial class MainWindow
    {
        void OpenManual(){
            var panel=PanelView("Search handbook");
            List<Article> articles;
            try{articles=Article.Read(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Handbook.md"));}
            catch(IOException){articles=new List<Article>();}
            catch(UnauthorizedAccessException){articles=new List<Article>();}
            if(articles.Count==0){Add(panel,Note("Handbook.md"));Footer(Btn("Quick guide",OpenGuide));return;}
            var search=Entry("","Search handbook");search.MaxLength=100;
            var results=Col();

            Action refresh=()=>{
                var terms=search.Text.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries);
                results.Children.Clear();panelScroll.ScrollToTop();
                var matches=articles.Select(x=>new{Item=x,Rank=x.Rank(terms)})
                    .Where(x=>x.Rank>=0).OrderByDescending(x=>x.Rank)
                    .ThenByDescending(x=>x.Item.Page==Loc.Text("Relay handbook")).Select(x=>x.Item).ToList();
                if(matches.Count==0){Add(results,Note("No results"));return;}
                foreach(var item in matches){
                    var article=item;
                    var text=Loc.Raw(article.Title,14,Ink,true);text.TextWrapping=TextWrapping.Wrap;
                    var box=Col(text);
                    if(article.Title!=article.Page)box.Children.Add(Loc.Raw(article.Page,12,Muted));
                    var body=Loc.Raw("",14,Ink);body.TextWrapping=TextWrapping.Wrap;
                    body.LineHeight=21;body.Margin=new Thickness(4,8,7,10);
                    Ui.Show(body,false);
                    var b=Btn("",()=>{bool open=body.Visibility!=Visibility.Visible;body.Text=open?article.Body:"";Ui.Show(body,open);},null,Tile,Ink);
                    b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Height=Double.NaN;
                    b.MinHeight=42;b.Padding=new Thickness(10,8,10,8);
                    b.Content=Split(box,Space(Icon("down",Muted,14),4));Ui.Name(b,article.Title);
                    Add(results,b,5);Add(results,body,0);
                }
            };
            search.TextChanged+=(s,e)=>refresh();
            Add(panel,Field(search),0);Add(panel,results);refresh();
            Footer(Btn("Quick guide",OpenGuide));
            // The input can first receive focus after WPF lays out the new panel.
            int version=panelGeneration;
            search.Loaded+=(s,e)=>{
                if(version==panelGeneration&&IsActive&&panelTitle.IsKeyboardFocused)search.Focus();
            };
        }
    }
}
