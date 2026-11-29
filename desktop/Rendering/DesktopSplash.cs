using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using System.Globalization;

namespace WirePulse;

internal sealed class DesktopSplash : Control, IDisposable
{
    readonly Bitmap logo = new(Path.Combine(AppContext.BaseDirectory,"Assets","WirePulse.png"));
    double elapsed;
    public DesktopSplash() => IsHitTestVisible=false;

    internal static Rect Area(Size viewport)
    {
        double logoSize=Math.Min(148,Math.Min(viewport.Width,viewport.Height)*.22);
        return new Rect((viewport.Width-logoSize*2.5)/2,(viewport.Height-logoSize*1.8)/2,logoSize*2.5,logoSize*1.8);
    }

    public void Advance(double seconds){elapsed=seconds;InvalidateVisual();}

    public override void Render(DrawingContext canvas)
    {
        var area=Area(Bounds.Size);
        if(area.Width<1)return;
        double size=area.Width/2.5;
        double reveal=Math.Clamp(elapsed/(WelcomeWindow.IntroDuration*.5),0,1);
        double opacity=Math.Clamp(elapsed/.32,0,1)*Math.Clamp((WelcomeWindow.IntroDuration-elapsed)/.35,0,1);
        using var fade=canvas.PushOpacity(opacity);
        canvas.DrawImage(logo,new Rect(area.Center.X-size/2,area.Y+size*.04,size,size));
        var title=new FormattedText("WirePulse",CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
            new Typeface("Inter",FontStyle.Normal,FontWeight.Bold),size*.325,Brushes.White);
        var pos=new Point(area.Center.X-title.Width/2,area.Y+size*1.24);
        if(reveal>=1){canvas.DrawText(title,pos);return;}
        if(reveal<=0)return;
        double edge=reveal*1.4-.2;
        var mask=new LinearGradientBrush{
            StartPoint=new RelativePoint(0,.5,RelativeUnit.Relative),EndPoint=new RelativePoint(1,.5,RelativeUnit.Relative),
            GradientStops=new(){new(Colors.White,0),new(Colors.White,Math.Clamp(edge-.2,0,1)),
                new(Colors.Transparent,Math.Clamp(edge+.2,0,1)),new(Colors.Transparent,1)}
        };
        using var revealMask=canvas.PushOpacityMask(mask,new Rect(pos,new Size(title.Width,title.Height)));
        canvas.DrawText(title,pos);
    }

    public void Dispose()=>logo.Dispose();
}
