using System.Diagnostics; using System.IO; using System.Windows; using System.Windows.Controls; using System.Windows.Media; using System.Windows.Media.Imaging; using System.Windows.Threading;
// slow.exe вид(text|image|files|empty) мс_на_изменение лог [nopaste]
static class P { [STAThread] static void Main(string[] a) {
 var log=new StreamWriter(a[2]){AutoFlush=true}; int ms=int.Parse(a[1]); var sw=new Stopwatch(); int n=0; long last=0,gap=0;
 if(a[0]=="text"){var d=new DataObject();d.SetData(DataFormats.UnicodeText,"старый буфер");d.SetData(DataFormats.Html,"<b>old</b>");Clipboard.SetDataObject(d,true);}
 if(a[0]=="image")Clipboard.SetImage(BitmapSource.Create(40,30,96,96,PixelFormats.Bgr32,null,Enumerable.Repeat((byte)77,4800).ToArray(),160));
 if(a[0]=="files")Clipboard.SetFileDropList(new(){@"C:\windows\win.ini"});
 if(a[0]=="empty")Clipboard.Clear();
 var t=new TextBox{AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,FontSize=11}; var w=new Window{Title="slowbox",Width=900,Height=700,Content=t};
 if(a.Length>3)DataObject.AddPastingHandler(t,(_,e)=>e.CancelCommand());
 if(a.Length>3)t.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.V&&System.Windows.Input.Keyboard.Modifiers!=0)e.Handled=true;};
 DataObject.AddPastingHandler(t,(_,e)=>log.WriteLine("html: "+(e.SourceDataObject.GetDataPresent(DataFormats.Html)?e.SourceDataObject.GetData(DataFormats.Html):"нет")));
 t.TextChanged+=(_,_)=>{ if(!sw.IsRunning)sw.Start(); n++; gap=Math.Max(gap,sw.ElapsedMilliseconds-last); Thread.Sleep(ms); last=sw.ElapsedMilliseconds; };
 var q=new DispatcherTimer(DispatcherPriority.ApplicationIdle){Interval=TimeSpan.FromSeconds(4)}; int seen=-1;
 q.Tick+=(_,_)=>{ if(n==0||n!=seen){seen=n;return;} q.Stop(); string c; try{ c=Clipboard.ContainsImage()?"image "+Clipboard.GetImage().PixelWidth+"x"+Clipboard.GetImage().PixelHeight:Clipboard.ContainsFileDropList()?"files "+Clipboard.GetFileDropList()[0]:Clipboard.ContainsText()?"text "+Clipboard.GetText()+" html="+Clipboard.ContainsData(DataFormats.Html):"empty"; }catch(Exception e){c=e.Message;}
  File.WriteAllText(a[2]+".txt",t.Text); log.WriteLine($"символов {t.Text.Length}, изменений {n}, заняло {last} мс; буфер: {c}"); };
 w.Loaded+=(_,_)=>{t.Focus();q.Start();}; new Application().Run(w); } }
