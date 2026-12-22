using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using System.Text.Json;
namespace WirePulse;

internal sealed partial class DesignShelf : Window
{
    internal record Box(string Id,string Kind,double X,double Y,double W,double H,bool Visible);
    internal record Revision(Guid Key,DateTimeOffset Date,List<Box> Boxes);
    internal record Entry(Guid Id,string Name,Revision Current,List<Revision> History);
    static readonly string Root=Path.Combine(Settings.Folder,"Designs");
    static string Index(Guid id)=>Path.Combine(Root,id+".json");
    static string FileOf(Revision rev)=>Path.Combine(Root,rev.Key+".wirepulse");
    static List<Box> Geometry(LayoutPackage p)=>p.Scene.Items.Select(i=>new Box(i.Id,i.Kind,i.X,i.Y,i.Width,i.Height,i.Visible)).ToList();
    static void Commit(Entry entry){
        Directory.CreateDirectory(Root);
        var path=Index(entry.Id);
        var tmp=path+"."+Guid.NewGuid()+".tmp";
        try{
            using(var output=File.Create(tmp)){JsonSerializer.Serialize(output,entry);output.Flush(true);}
            File.Move(tmp,path,true);
        }finally{File.Delete(tmp);}
    }
    static bool Moved(Revision a,Revision b)=>!a.Boxes.OrderBy(x=>x.Id).Select(x=>(x.Id,x.X,x.Y))
        .SequenceEqual(b.Boxes.OrderBy(x=>x.Id).Select(x=>(x.Id,x.X,x.Y)));
    static void Replace(Entry e,Revision next,List<Revision> history){
        var updated=e with{Current=next,History=history.Take(5).ToList()};
        Commit(updated);
        var keep=updated.History.Append(next).Select(x=>x.Key).ToHashSet();
        foreach(var old in e.History.Append(e.Current).Where(x=>!keep.Contains(x.Key)))
            try{File.Delete(FileOf(old));}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static Entry Store(string name,LayoutPackage package,Entry? previous=null){
        var rev=new Revision(Guid.NewGuid(),DateTimeOffset.Now,Geometry(package));
        LayoutPackage.Export(FileOf(rev),package);
        try{
            if(previous==null){var created=new Entry(Guid.NewGuid(),name,rev,[]);Commit(created);return created;}
            var history=new List<Revision>(previous.History);
            if(Moved(previous.Current,rev))history.Insert(0,previous.Current);
            Replace(previous,rev,history);
            return previous with{Current=rev,History=history.Take(5).ToList()};
        }catch{File.Delete(FileOf(rev));throw;}
    }
    static readonly SemaphoreSlim Writes=new(1,1);
    internal static async Task Record(Settings settings,Size size){
        if(settings.ActiveDesign is not Guid id)return;
        var snapshot=LayoutPackage.Create(settings,size);
        await Writes.WaitAsync();
        try{
            await Task.Run(()=>{
                if(!File.Exists(Index(id)))return;
                var e=JsonSerializer.Deserialize<Entry>(File.ReadAllBytes(Index(id)))!;
                Store(e.Name,snapshot,e);
            });
            current?.RefreshRows();
        }catch(Exception ex){
            Open(settings,size,()=>false);
            current!.status.Text="Escritorio guardado. TimePulse no pudo guardar esta versión. "+ex.Message;
        }finally{Writes.Release();}
    }
    static void Copy(Entry e){
        var rev=e.Current with {Key=Guid.NewGuid(),Date=DateTimeOffset.Now};
        File.Copy(FileOf(e.Current),FileOf(rev));
        Commit(new(Guid.NewGuid(),e.Name+" · copia",rev,[]));
    }
    readonly Settings target;
    readonly Size viewport;
    readonly Func<bool> editing;
    readonly StackPanel rows=new(){Spacing=12};
    readonly TextBox name=new(){PlaceholderText="Nombre del diseño",Width=270,MaxLength=90};
    readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};
    static DesignShelf? current;
    public static void Open(Settings source,Size size,Func<bool> editing){
        if(current!=null){if(ReferenceEquals(current.target,source)||current.busy){current.Activate();return;}current.Close();}
        current=new(source,size,editing);
        current.Closed+=(_,_)=>current=null;
        current.Show();
    }
    DesignShelf(Settings source,Size size,Func<bool> editing){
        target=source;viewport=size;this.editing=editing;
        Width=820;Height=620;MinWidth=650;MinHeight=420;Title="WirePulse · Biblioteca de diseños";
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var panel=new DockPanel{Margin=new Thickness(22)};
        var header=new StackPanel{Spacing=10,Margin=new Thickness(0,0,0,14)};
        header.Children.Add(new TextBlock{Text="Biblioteca de diseños",FontSize=24,FontWeight=FontWeight.SemiBold});
        var tools=Line();tools.Children.Add(name);
        tools.Children.Add(ActionButton("Guardar y vincular",async()=>{
            if(editing())throw new InvalidOperationException("Cierra el editor antes de guardar.");
            var label=Label();var p=LayoutPackage.Create(target,viewport);
            target.ActiveDesign=(await Task.Run(()=>Store(label,p))).Id;target.Save();name.Text="";
        }));
        tools.Children.Add(ActionButton("Actualizar lista",()=>Task.CompletedTask));
        header.Children.Add(tools);header.Children.Add(status);
        DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
        panel.Children.Add(new ScrollViewer{Content=rows});Content=panel;
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
        RefreshRows();
    }
    string Label()=>!string.IsNullOrWhiteSpace(name.Text)?name.Text.Trim():throw new InvalidOperationException("Escribe un nombre arriba.");
    static StackPanel Line()=>new(){Orientation=Orientation.Horizontal,Spacing=7};
    Button ActionButton(string title,Func<Task> run){
        var b=new Button{Content=title};
        b.Click+=async(_,_)=>{
            if(busy)return;
            busy=true;status.Text="";await Writes.WaitAsync();try{await run();RefreshRows();}
            catch(Exception e){status.Text=e.Message;}finally{Writes.Release();busy=false;}
        };
        return b;
    }
    bool busy;
    async Task<bool> Confirm(string text,string verb){
        var w=new Window{Title=Title,Width=430,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,CanResize=false};
        var stack=new StackPanel{Spacing=15,Margin=new Thickness(22)};
        stack.Children.Add(new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap});
        var tools=Line();var cancel=new Button{Content="Cancelar",IsDefault=true,IsCancel=true};
        var ok=new Button{Content=verb};cancel.Click+=(_,_)=>w.Close(false);ok.Click+=(_,_)=>w.Close(true);
        tools.Children.Add(cancel);tools.Children.Add(ok);stack.Children.Add(tools);w.Content=stack;
        return await w.ShowDialog<bool>(this);
    }
    static Canvas Preview(Revision rev){
        var c=new Canvas{Width=142,Height=80,Background=Brush.Parse("#131D2F"),ClipToBounds=true};
        foreach(var box in rev.Boxes.Where(b=>b.Visible&&b.Kind!="background")){
            var shape=new Border{Width=Math.Clamp(box.W*142,2,710),Height=Math.Clamp(box.H*80,2,400),
                BorderBrush=Brush.Parse("#65D7FF"),BorderThickness=new Thickness(1),Background=Brush.Parse("#2235AAFF")};
            Canvas.SetLeft(shape,box.X*142);Canvas.SetTop(shape,box.Y*80);c.Children.Add(shape);
        }
        return c;
    }
    void RefreshRows(){
        Directory.CreateDirectory(Root);rows.Children.Clear();
        foreach(var file in Directory.EnumerateFiles(Root,"*.json").OrderByDescending(File.GetLastWriteTimeUtc)){
            try{
                var e=JsonSerializer.Deserialize<Entry>(File.ReadAllBytes(file))!;
                if(Index(e.Id)!=file)continue;
                var card=new StackPanel{Spacing=7,Margin=new Thickness(12)};
                var info=Line();info.Children.Add(Preview(e.Current));
                var details=new StackPanel{Spacing=4};
                details.Children.Add(new TextBlock{Text=e.Name,FontSize=17,FontWeight=FontWeight.SemiBold});
                details.Children.Add(new TextBlock{Text=$"{e.Current.Date.LocalDateTime:g} · {e.Current.Boxes.Count} objetos · {new FileInfo(FileOf(e.Current)).Length/1048576d:0.##} MB"});
                details.Children.Add(new TextBlock{Text=string.Join(" · ",e.Current.Boxes.Select(b=>b.Kind).Distinct())});
                info.Children.Add(details);card.Children.Add(info);
                var actions=Line();
                actions.Children.Add(ActionButton("Cargar",async()=>{
                    if(!await Confirm($"¿Sustituir el escritorio activo por «{e.Name}»?","Cargar"))return;
                    var p=await Task.Run(()=>LayoutPackage.Import(FileOf(e.Current)));
                    if(editing())throw new InvalidOperationException("Cierra el editor antes de cargar.");
                    p.Apply(target);target.ActiveDesign=e.Id;target.Save();status.Text="Diseño cargado.";
                }));
                actions.Children.Add(ActionButton("Renombrar",async()=>{
                    var label=Label();if(await Confirm($"¿Cambiar «{e.Name}» por «{label}»?","Renombrar")){Commit(e with{Name=label});name.Text="";}
                }));
                actions.Children.Add(ActionButton("Duplicar",()=>Task.Run(()=>Copy(e))));
                actions.Children.Add(ActionButton("Exportar",async()=>{
                    var temp=Path.Combine(Path.GetTempPath(),"wp-"+Guid.NewGuid());
                    try{
                        var p=await Task.Run(()=>LayoutPackage.Import(FileOf(e.Current),temp));
                        await new ShareDesign(p,viewport).ShowDialog(this);
                    }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
                }));
                actions.Children.Add(ActionButton("Eliminar",async()=>{
                    if(!await Confirm($"¿Eliminar «{e.Name}» y su historial de la biblioteca? El escritorio activo se conservará.","Eliminar"))return;
                    if(target.ActiveDesign==e.Id){target.ActiveDesign=null;target.Save();}File.Delete(Index(e.Id));foreach(var v in e.History.Append(e.Current))File.Delete(FileOf(v));
                }));
                card.Children.Add(actions);
                if(target.ActiveDesign==e.Id)card.Children.Add(new TextBlock{Text="Vinculado · Guardar en el editor actualiza esta copia."});
                var history=new StackPanel{Spacing=8};
                history.Children.Add(new TextBlock{Text="Hasta cinco versiones. Solo se crea una al mover, añadir o quitar objetos."});
                foreach(var rev in e.History){
                    var line=Line();line.Children.Add(Preview(rev));
                    line.Children.Add(new TextBlock{Text=rev.Date.LocalDateTime.ToString("G"),VerticalAlignment=VerticalAlignment.Center});
                    line.Children.Add(ActionButton("Restaurar",async()=>{
                        if(!await Confirm($"¿Restaurar «{e.Name}» del {rev.Date.LocalDateTime:G}? La versión actual pasará al historial. El escritorio no cambiará hasta cargar el diseño.","Restaurar"))return;
                        await Task.Run(()=>{
                            var temp=Path.Combine(Path.GetTempPath(),"wp-"+Guid.NewGuid());
                            try{LayoutPackage.Import(FileOf(rev),temp);}
                            finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
                            Replace(e,rev,e.History.Where(r=>r.Key!=rev.Key).Prepend(e.Current).ToList());
                        });
                        if(target.ActiveDesign==e.Id){target.ActiveDesign=null;target.Save();}
                    }));
                    history.Children.Add(line);
                }
                if(e.History.Count>0)history.Children.Add(ActionButton("Borrar historial",async()=>{
                    if(await Confirm($"¿Eliminar el historial de «{e.Name}»? Se conservará la versión actual.","Borrar historial"))Replace(e,e.Current,[]);
                }));
                card.Children.Add(new Expander{Header=$"TimePulse · {e.History.Count}/5",Content=history});
                rows.Children.Add(new Border{Child=card,CornerRadius=new CornerRadius(8),Background=Brush.Parse("#12808080")});
            }catch(Exception ex){status.Text="No se pudo leer un diseño. "+ex.Message;}
        }
        if(rows.Children.Count==0)rows.Children.Add(new TextBlock{Text="Guarda tu primer diseño para verlo aquí."});
    }
}
