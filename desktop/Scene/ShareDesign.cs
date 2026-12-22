using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;
using SkiaSharp;
namespace WirePulse;

internal sealed class ShareDesign : Window
{
    readonly ComboBox purpose=new(){ItemsSource=new[]{"Uso personal","Compartir con la comunidad"},SelectedIndex=0,MinWidth=290};
    readonly ComboBox preview=new(){ItemsSource=new[]{"Solo diseño","Captura PNG","GIF animado · 3 s","Vídeo AVI · 3 s"},SelectedIndex=0,MinWidth=290};
    readonly TextBox title=new(){PlaceholderText="Nombre",MaxLength=100};
    readonly TextBox description=new(){PlaceholderText="Descripción",MaxLength=600};
    readonly TextBox tags=new(){PlaceholderText="Etiquetas separadas por comas",MaxLength=180};
    readonly TextBlock details=new(){TextWrapping=TextWrapping.Wrap};
    readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap};
    readonly CheckBox consent=new(){Content="He revisado los recursos y tengo permiso para compartirlos."};
    readonly Button save=new(){Content="Exportar…"};
    readonly LayoutPackage source;
    readonly Size viewport;
    bool running;
    public ShareDesign(LayoutPackage package,Size size){
        source=package;viewport=size;
        Title="WirePulse · Exportar diseño";Width=540;Height=660;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        var panel=new StackPanel{Spacing=13,Margin=new Thickness(24)};
        panel.Children.Add(new TextBlock{Text="¿Para qué quieres el diseño?",FontSize=21,FontWeight=FontWeight.SemiBold});
        panel.Children.Add(purpose);
        title.Text=package.Title;description.Text=package.Description;tags.Text=package.Tags;
        panel.Children.Add(title);panel.Children.Add(description);panel.Children.Add(tags);panel.Children.Add(preview);panel.Children.Add(details);panel.Children.Add(consent);
        panel.Children.Add(save);panel.Children.Add(status);Content=new ScrollViewer{Content=panel};
        purpose.SelectionChanged+=(_,_)=>Describe();
        save.Click+=async(_,_)=>await Export();
        Closing+=(_,e)=>{if(running)e.Cancel=true;};
        Describe();
    }
    LayoutPackage Snapshot(bool community){
        var p=JsonSerializer.Deserialize<LayoutPackage>(JsonSerializer.Serialize(source,LayoutPackage.Json),LayoutPackage.Json)!;
        p.Title=title.Text;p.Description=description.Text;p.Tags=tags.Text;
        if(!community)return p;
        p.Scene.Items.RemoveAll(i=>i.Kind is "text" or "widget" || i.BackgroundMode=="desktop"&&i.IsBackground);
        foreach(var i in p.Scene.Items){i.Name=i.Kind;i.Text="";i.Id=Guid.NewGuid().ToString("N");}
        return p;
    }
    void Describe(){
        var shared=purpose.SelectedIndex==1;
        preview.IsVisible=consent.IsVisible=shared;consent.IsChecked=false;
        var p=Snapshot(shared);
        var files=p.Scene.Items.Where(i=>i.Kind is "image" or "orb" or "widget"||i.IsBackground&&i.BackgroundMode=="media")
            .Select(i=>i.Asset).Append(p.Background.Asset).Where(s=>!string.IsNullOrEmpty(s)).Distinct().ToList();
        details.Text=$"{p.Scene.Items.Count} objetos · {files.Count} recursos. "+string.Join(", ",files.Select(s=>Path.GetFileName(s)))+
            "\nSin credenciales, ubicación de Gaia ni archivos de avatares. "+
            (shared?"Se omiten nombres, textos, widgets y fondo del sistema. Los medios conservan su contenido y metadatos. Revisa su privacidad y licencias. La vista previa omite avatar, letras, carátula y reproducción privada. Para Discord, comparte los archivos manualmente.":"Incluye los medios y las carpetas de los widgets. Guarda el archivo en un lugar privado.");
    }
    async Task Export(){
        var shared=purpose.SelectedIndex==1;
        if(shared&&consent.IsChecked!=true){status.Text="Confirma los permisos antes de compartir.";return;}
        int mode=shared?preview.SelectedIndex:0;
        var file=await StorageProvider.SaveFilePickerAsync(new(){DefaultExtension="wirepulse",SuggestedFileName="WirePulse.wirepulse"});
        if(file?.TryGetLocalPath() is not string path)return;
        if(!path.EndsWith(".wirepulse",StringComparison.OrdinalIgnoreCase)){status.Text="Usa la extensión .wirepulse.";return;}
        running=true;purpose.IsEnabled=preview.IsEnabled=save.IsEnabled=false;
        var saved=false;
        try{
            status.Text="Guardando el diseño…";
            var p=Snapshot(shared);
            await Task.Run(()=>LayoutPackage.Export(path,p,shared));
            saved=true;
            if(mode>0){
                status.Text="Preparando la vista previa…";
                string output=Path.ChangeExtension(path,new[]{"","png","gif","avi"}[mode]);
                if(File.Exists(output))output=Path.ChangeExtension(path,Guid.NewGuid().ToString("N")[..6]+Path.GetExtension(output));
                await Capture(p,mode,output);
                status.Text="Diseño y vista previa guardados junto a "+Path.GetFileName(path);
            }else status.Text="Diseño guardado.";
        }catch(Exception e){status.Text=(saved?"Diseño guardado. No se pudo crear la vista previa. ":"")+e.Message;}
        finally{running=false;purpose.IsEnabled=preview.IsEnabled=save.IsEnabled=true;}
    }
    async Task Capture(LayoutPackage p,int mode,string path){
        p.Scene.Items.RemoveAll(i=>i.Kind is "avatar" or "card" or "lyrics" || i.IsBackground&&i.BackgroundMode=="cover");
        var settings=new Settings("community-"+Guid.NewGuid()).Preview();
        settings.Sharing=true;p.Apply(settings);
        double ratio=viewport.Width>0&&viewport.Height>0?viewport.Width/viewport.Height:16d/9;
        int span=mode==1?1280:480;
        int w=Math.Max(2,2*(int)(span*Math.Min(1,ratio)/2)),h=Math.Max(2,2*(int)(span/Math.Max(1,ratio)/2));
        using var view=new WallpaperView(settings,new Spectrum(),new MediaService(settings));
        view.Measure(new Size(w,h));view.Arrange(new Rect(0,0,w,h));
        using var image=new RenderTargetBitmap(new PixelSize(w,h));
        var frames=new List<byte[]>();
        for(int i=-8;i<(mode==1?1:30);i++){
            view.Advance((i+10)*.1);
            await Task.Delay(100);
            if(i<0)continue;
            image.Render(view);
            var data=new byte[w*h*4];
            var pin=GCHandle.Alloc(data,GCHandleType.Pinned);
            try{image.CopyPixels(new PixelRect(0,0,w,h),pin.AddrOfPinnedObject(),data.Length,4*w);}
            finally{pin.Free();}
            frames.Add(data);
        }
        await Task.Run(()=>PreviewWriter.Write(path,mode,w,h,frames));
    }
}

internal static class PreviewWriter
{
    public static void Write(string path,int mode,int w,int h,List<byte[]> frames){
        string temp=path+"."+Guid.NewGuid()+".tmp";
        try{
            using(var output=File.Create(temp))
            using(var writer=new BinaryWriter(output,Encoding.ASCII,true)){
                if(mode==1){
                    using var bitmap=new SKBitmap(w,h,SKColorType.Bgra8888,SKAlphaType.Premul);
                    Marshal.Copy(frames[0],0,bitmap.GetPixels(),frames[0].Length);
                    using var data=bitmap.Encode(SKEncodedImageFormat.Png,100);data.SaveTo(output);
                }else if(mode==2)Gif(writer,w,h,frames);
                else Avi(writer,w,h,frames);
            }
            File.Move(temp,path);
        }finally{File.Delete(temp);}
    }
    static void Gif(BinaryWriter b,int w,int h,List<byte[]> frames){
        b.Write("GIF89a"u8);b.Write((ushort)w);b.Write((ushort)h);b.Write((byte)247);b.Write((ushort)0);
        for(int i=0;i<256;i++){b.Write((byte)((i>>5)*255/7));b.Write((byte)(((i>>2)&7)*255/7));b.Write((byte)((i&3)*85));}
        b.Write(new byte[]{33,255,11});b.Write("NETSCAPE2.0"u8);b.Write(new byte[]{3,1,0,0,0});
        foreach(var pixels in frames){
            b.Write(new byte[]{33,249,4,0,10,0,0,0,44});b.Write(0);b.Write((ushort)w);b.Write((ushort)h);b.Write((byte)0);b.Write((byte)8);
            // Reset the LZW dictionary before a code can require ten bits.
            var block=new byte[255];int n=0,buffer=0,bits=0;
            void Emit(int code){
                buffer|=code<<bits;bits+=9;
                while(bits>=8){
                    block[n++]=(byte)buffer;buffer>>=8;bits-=8;
                    if(n==255){b.Write((byte)n);b.Write(block);n=0;}
                }
            }
            for(int i=0;i<pixels.Length;i+=4){
                if(i%1000==0)Emit(256);
                Emit((pixels[i+2]&224)|((pixels[i+1]>>3)&28)|(pixels[i]>>6));
            }
            Emit(257);if(bits!=0)Emit(0);
            if(n!=0){b.Write((byte)n);b.Write(block,0,n);}b.Write((byte)0);
        }
        b.Write((byte)59);
    }
    static void Avi(BinaryWriter b,int w,int h,List<byte[]> frames){
        // Uncompressed bottom-up 32-bit DIB stream, ten frames per second.
        int bytes=w*h*4,count=frames.Count;
        void Id(string id)=>b.Write(Encoding.ASCII.GetBytes(id));
        void Ints(params int[] values){foreach(int v in values)b.Write(v);}
        Id("RIFF");Ints(216+(8+bytes)*count);Id("AVI ");
        Id("LIST");Ints(192);Id("hdrl");Id("avih");Ints(56,100000,bytes*10,0,0,count,0,1,bytes,w,h,0,0,0,0);
        Id("LIST");Ints(116);Id("strl");Id("strh");Ints(56);Id("vids");Id("DIB ");
        Ints(0,0,0,1,10,0,count,bytes,-1,0,0,w|(h<<16));
        Id("strf");Ints(40,40,w,h,1|(32<<16),0,bytes,0,0,0,0);
        Id("LIST");Ints(4+(8+bytes)*count);Id("movi");
        foreach(var f in frames){Id("00db");Ints(bytes);for(int y=h-1;y>=0;y--)b.Write(f,y*w*4,w*4);}
    }
}
