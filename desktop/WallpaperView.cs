using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using System.Globalization;
namespace WirePulse;

/// Independent retained layers: static background and music text are not rebuilt at audio frame rate.
public sealed class WallpaperView : Panel, IDisposable
{
    readonly bool transparent,cardFillsBounds;SceneLayer? sceneLayer;readonly Settings settings; readonly Spectrum spectrum; readonly MediaService media; readonly VisualizerPainter painter = new(); readonly BackdropMedia mediaBackdrop;readonly Layer dimmer;readonly Layer backdrop, animation, card,clock,presentation;
    Action<SkiaSharp.SKSurface>? obsCapture;
    Action<SkiaSharp.SKSurface>? previewCapture;
    internal void CaptureSelection(HashSet<string>? ids)=>sceneLayer?.CaptureSelection(ids);
    internal void SetPreviewCapture(Action<SkiaSharp.SKSurface>? callback){
        previewCapture=callback;
        presentation.InvalidateVisual();
    }
    internal void SetObsCapture(Action<SkiaSharp.SKSurface>? capture)
    {
        obsCapture = capture;
        presentation.InvalidateVisual();
    }
    public WindowsLayeredPresenter? Presenter{get;private set;}
    public void UsePresenter(WindowsLayeredPresenter? presenter){if(presenter==null||Presenter!=null)return;Presenter=presenter;presentation.InvalidateVisual();}
    SceneItem? sceneVisual;
    DesktopSplash? splash;
    public bool SplashActive=>splash!=null;
    public void SetDesktopSplash(double? elapsed,string? caption=null)
    {
        if(elapsed.HasValue)
        {
            if(splash==null){splash=new(caption);Children.Insert(Children.IndexOf(presentation),splash);UpdateScene();}
            splash.Advance(elapsed.Value);
        }
        else if(splash!=null){Children.Remove(splash);splash.Dispose();splash=null;UpdateScene();}animation.InvalidateVisual();card.InvalidateVisual();clock.InvalidateVisual();
    }
    VisualizerOptions VisibleOptions()
    {
        if(splash==null)return options;
        double w=Bounds.Width,h=Bounds.Height,rad=h*options.Radius/100*(1+options.Pulse);
        var center=DesktopSplash.Area(Bounds.Size,splash.IsMessage);
        var orb=new Rect(w*options.X/100-rad,h*options.Y/100-rad,2*rad,2*rad);
        var spectrum=new Rect(w*options.SpectrumX/100,h*options.SpectrumY/100,w*options.SpectrumW/100,h*options.SpectrumH/100);
        return options with{Sphere=options.Sphere&&!orb.Intersects(center),Spectrum=options.Spectrum&&!spectrum.Intersects(center)};
    }
    VisualizerOptions options; Bitmap? cover; string artKey = ""; bool disposed,suspended; byte[]? artBytes; DateTime retryAt; CancellationTokenSource? artworkRequest; string measuredProvider = ""; double measuredTagSize, measuredTagWidth; int clockSecond=-1;string lastClock="",lastFont="",lastClockColor="";double lastClockSize,lastClockWidth;FormattedText? clockText;double cardAt; Track? previousTrack;
    readonly Dictionary<string, IBrush> brushes = []; readonly Dictionary<(string, double, bool, IBrush), FormattedText> textCache = [];
    static readonly HttpClient Http = new(new HttpClientHandler{AllowAutoRedirect=false}) { Timeout = TimeSpan.FromSeconds(8) };
    public bool HasAnimatedMedia=>!transparent&&mediaBackdrop.Animated;public string MediaBackdropStatus=>mediaBackdrop.Status;public long VideoFrames=>sceneLayer?.VideoFrames??mediaBackdrop.VideoFrames;
#if WINDOWS
    NativeVisualizationControl? native;
#endif
    public string EngineStatus {
        get {
            if(sceneLayer!=null)return sceneLayer.EngineStatus;
#if WINDOWS
            if(native!=null&&!RequiresSkia)return native.Status;
#endif
            return RenderEngines.Skia;
        }
    }
    internal object? ObjectStatistics => sceneLayer?.ObjectStatistics;
    internal bool MeasuresContinuousDrawing => sceneLayer?.MeasuresContinuousDrawing ?? (options.Sphere || options.Spectrum || options.Space?.Visible==true);
    public Settings Configuration => settings; public long Frames => Statistics.Frames; public RenderStatistics Statistics {
        get {
            if(sceneLayer!=null)return sceneLayer.Statistics;
#if WINDOWS
            if(native?.Ready==true&&!RequiresSkia)return native.Statistics;
#endif
            return painter.Statistics;
        }
    }
    public WallpaperView(Settings settings, Spectrum spectrum, MediaService media,bool transparent=false,bool cardFillsBounds=false,bool editorOverflow=false,WallpaperView? live=null)
    {
        this.transparent=transparent;this.cardFillsBounds=cardFillsBounds;this.settings = settings; this.spectrum = spectrum; this.media = media; options = VisualizerOptions.Read(settings); ClipToBounds = !editorOverflow;
        mediaBackdrop=new BackdropMedia(settings,!transparent&&settings.Scene==null);dimmer=new(c=>{if(settings.Scene==null&&settings.Text("backgroundimage").Length>0)c.FillRectangle(new SolidColorBrush(Color.FromArgb((byte)(255*settings.N("dim")/100),0,0,0)),new Rect(Bounds.Size));});backdrop = new(c => DrawBackground(c, Bounds.Width, Bounds.Height)); animation = new(c => c.Custom(new VisualizationOperation(painter, VisibleOptions(), AnimationAudio(), settings.Paused, new Rect(Bounds.Size)))); card = new(c => { if (settings.On("card") && (!settings.On("hideidle") || media.Current.Title.Length > 0)) Card(c, Bounds.Width, Bounds.Height); });
        presentation=new Layer(c=>{var bounds = new Rect(Bounds.Size); if(Presenter is{} output)c.Custom(new LayeredFrameOperation(output.Capture,bounds)); if(previewCapture is {} frame && splash==null && scenePreview==null)c.Custom(new LayeredFrameOperation(frame,bounds)); if(obsCapture is {} capture && splash == null && scenePreview == null)c.Custom(new LayeredFrameOperation(capture,bounds));});clock=new Layer(DrawClock);Children.Add(backdrop);if(!transparent){Children.Add(mediaBackdrop);Children.Add(dimmer);} Children.Add(animation);
#if WINDOWS
        if(!settings.Sharing && RenderEngines.Native && (options.Sphere||options.Spectrum||options.Space?.Visible==true)){native=new NativeVisualizationControl(()=>options,AnimationAudio);native.AvailabilityChanged+=UpdateNative;Children.Insert(Children.IndexOf(animation),native);}
#endif
        Children.Add(card);Children.Add(clock);Children.Add(presentation);if(editorOverflow)Borrow(live);UpdateScene(); settings.Changed += ConfigurationChanged;
    }
    IBrush Brush(string color) { if (!brushes.TryGetValue(color, out var brush)) { brush = new SolidColorBrush(Color.Parse(color)); brushes[color] = brush; } return brush; }
    bool RequiresSkia => options.Space?.Style=="Neko Rain" || splash!=null || options.WireGradient is {Enabled:true,Stops.Length:>=2} || options.Space?.Gradient is {Enabled:true,Stops.Length:>=2} || options.MinimalSpectrum.HasValue || options.SmoothSpectrumEdges || options.OrbTexture.Length > 0;
    internal void ConfigureSceneVisual(SceneItem item) { sceneVisual=item; ConfigurationChanged(); }
    VisualizerOptions ReadVisualOptions()
    {
        var result = VisualizerOptions.Read(settings);
        if (sceneVisual is { Kind: "orb", OrbMode: "image" } orb)
            return string.IsNullOrWhiteSpace(orb.Asset) ? result : result with { OrbTexture = orb.Asset, TextureOpacity = orb.Opacity };
        if (sceneVisual is { Kind: "spectrum", SpectrumMode: "minimal" } spec &&
            Color.TryParse(spec.Color, out var ink))
            return result with { Segmented = false, MinimalSpectrum = new(ink.R, ink.G, ink.B, ink.A) };
        return result with { SmoothSpectrumEdges = result.Segmented && sceneVisual is { Kind: "spectrum" } && Math.Abs(Math.IEEERemainder(sceneVisual.Rotation, 90)) > .01 };
    }
    SpectrumFrame AnimationAudio(){var audio=media.VisualAudio(spectrum.Snapshot(),channel:sceneVisual?.AudioChannel??"both");return media.ReactToMusic?audio:audio with{HitPulse=0,GridPulse=0,GridBpm=0};}
    public void Advance(double seconds) { if (disposed) return;if(!transparent&&settings.Scene==null)mediaBackdrop.Advance(seconds,settings.Paused); sceneLayer?.Advance(seconds);
#if WINDOWS
        if(!RequiresSkia)native?.Advance(seconds,settings.Paused);
#endif
        animation.InvalidateVisual();if(Presenter!=null||obsCapture!=null)presentation.InvalidateVisual();if(settings.On("clockshow")){int second=DateTime.Now.Second;if(second!=clockSecond||settings.Gradient("clockcolor").IsMoving&&!settings.Paused){clockSecond=second;if(settings.Gradient("clockcolor").IsMoving)clockText=null;clock.InvalidateVisual();}} if (settings.Gradient("accent").IsMoving&&!settings.Paused || seconds - cardAt >= .25 || !ReferenceEquals(previousTrack, media.Current)) { cardAt = seconds; previousTrack = media.Current; card.InvalidateVisual(); } }
    public void Suspend(bool value){if(suspended!=value){suspended=value;sceneLayer?.Suspend(value);}mediaBackdrop.Suspend(value);}
    public void SetFrameLimit(double target,bool independentClock=false){sceneLayer?.SetFrameLimit(target,independentClock);
#if WINDOWS
        native?.SetFrameLimit(target,independentClock);
#endif
    }
    public void Adapt(double target) {painter.Adapt(target);sceneLayer?.Adapt(target);
#if WINDOWS
        native?.Adapt(target);
#endif
    }
    void ConfigurationChanged() { if (disposed) return; options = ReadVisualOptions();if(!transparent)mediaBackdrop.SetSource(settings.Scene==null?settings.Text("backgroundimage"):"");dimmer.InvalidateVisual();UpdateScene(); textCache.Clear();clockText=null;clock.InvalidateVisual(); backdrop.InvalidateVisual(); animation.InvalidateVisual(); card.InvalidateVisual(); }
    // A scene has exactly one driver. Moving it keeps particle buffers, playback and native clocks.
    [ThreadStatic] internal static bool MovingScene;
    WallpaperView? owner;
    bool lent;
    void Borrow(WallpaperView? live)
    {
        if(live?.sceneLayer is not {} layer || live.lent || settings.Scene==null)return;
        MovingScene=true;
        try { live.Children.Remove(layer); } finally { MovingScene=false; }
        owner=live;live.lent=true;live.sceneLayer=null;
        sceneLayer=layer;
        Children.Insert(Children.IndexOf(presentation),layer);
        layer.Bind(settings,true,false);
    }
    internal void ReturnScene()
    {
        if(owner is not {} live)return;
        owner=null;live.lent=false;
        if(sceneLayer is {} layer && !live.disposed && live.settings.Scene!=null){
            MovingScene=true;
            try { Children.Remove(layer); } finally { MovingScene=false; }
            sceneLayer=null;live.sceneLayer=layer;
            live.Children.Insert(live.Children.IndexOf((Control?)live.splash??live.presentation),layer);
            layer.Bind(live.settings,false,live.suspended);
        }
        if(!live.disposed)live.UpdateScene();
    }
    Settings? scenePreview;
    internal void SetScenePreview(Settings? draft)
    {
        if (ReferenceEquals(scenePreview,draft)) return;
        if(scenePreview!=null)scenePreview.Changed-=UpdateScene;
        if(sceneLayer!=null){Children.Remove(sceneLayer);sceneLayer.Dispose();sceneLayer=null;}
        scenePreview=draft;
        if(scenePreview!=null)scenePreview.Changed+=UpdateScene;
        UpdateScene();
    }
    internal void UpdateScene()
    {
        if(lent)return;
        var sceneSettings=scenePreview??settings;
        bool active=sceneSettings.Scene!=null;
        animation.IsVisible=card.IsVisible=clock.IsVisible=!active;
        if(active){
            if(sceneLayer==null){
                sceneLayer=new SceneLayer(sceneSettings,spectrum,media,!ClipToBounds);
                Children.Insert(Children.IndexOf((Control?)splash??presentation),sceneLayer);
                sceneLayer.Suspend(suspended);
            }else sceneLayer.Refresh();
            sceneLayer.SplashVisibility(splash!=null,splash?.IsMessage==true);
        }else if(sceneLayer!=null){Children.Remove(sceneLayer);sceneLayer.Dispose();sceneLayer=null;}
        UpdateNative();
    }
    void UpdateNative(){
#if WINDOWS
        if(native!=null){native.IsVisible=sceneLayer==null&&!RequiresSkia;animation.IsVisible=sceneLayer==null&&(!native.Ready || RequiresSkia);}
#endif
    }
    void DrawBackground(DrawingContext c, double w, double h)
    {
        if(transparent)return; c.FillRectangle(settings.Gradient("backgroundcolor").Brush(settings.Text("backgroundcolor"),new Size(w,h)), new Rect(0, 0, w, h));
    }
    void Text(DrawingContext c, string text, double x, double y, double width, double size, IBrush? color = null, bool bold = false, bool right = false) { var ink = color ?? Brush("#ffffff"); var key = (text, size, bold, ink); if (!textCache.TryGetValue(key, out var formatted)) { if (textCache.Count > 40) textCache.Clear(); formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Inter", FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal), size, ink); textCache[key] = formatted; } using (c.PushClip(new Rect(x, y, Math.Max(0, width), size * 1.6))) c.DrawText(formatted, new Point(right ? x + width - formatted.Width : x, y)); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { base.OnDetachedFromVisualTree(e); if(!MovingScene)Dispose(); }
    public void Dispose() { if (disposed) return; ReturnScene();disposed = true; settings.Changed -= ConfigurationChanged;if(scenePreview!=null)scenePreview.Changed-=UpdateScene; painter.Dispose();mediaBackdrop.Dispose();sceneLayer?.Dispose();splash?.Dispose();Presenter?.Dispose(); artworkRequest?.Cancel();artworkRequest=null; cover?.Dispose();
#if WINDOWS
        native?.Dispose();
#endif
     }
    sealed class Layer(Action<DrawingContext> draw) : Control { public override void Render(DrawingContext context) { base.Render(context); if (Bounds.Width > 0 && Bounds.Height > 0) draw(context); } }
    void DrawClock(DrawingContext context)
    {
        if (!settings.On("clockshow")) return;
        var now = DateTime.Now;
        bool blink = settings.On("clockblink") && now.Second % 2 != 0;
        string value = ClockText.Format(now, settings.On("clock24"), seconds: settings.On("clockseconds"));
        string font = settings.ClockFont, color = settings.Text("clockcolor");
        double size = settings.N("clocksize");
        if (clockText == null || value != lastClock || font != lastFont || size != lastClockSize ||
            color != lastClockColor || Bounds.Width != lastClockWidth)
        {
            lastClockWidth = Bounds.Width;
            lastClock = value;
            lastFont = font;
            lastClockSize = size;
            lastClockColor = color;
            var brush = settings.Gradient("clockcolor").Brush(color, Bounds.Size);
            FormattedText Format(double fontSize) => new(value, CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight, font == "System" ? Typeface.Default : new Typeface(font), fontSize, brush);
            clockText = Format(size);
            if (transparent && clockText.Width > Bounds.Width && Bounds.Width > 1)
                clockText = Format(size * Bounds.Width / clockText.Width);
        }

        double x = Math.Clamp(Bounds.Width * settings.N("clockX") / 100 - clockText.Width / 2, 0,
            Math.Max(0, Bounds.Width - clockText.Width));
        double y = Math.Clamp(Bounds.Height * settings.N("clockY") / 100 - clockText.Height / 2, 0,
            Math.Max(0, Bounds.Height - clockText.Height));
        var origin = new Point(x, y);
        if (splash != null && new Rect(x, y, clockText.Width, clockText.Height).Intersects(DesktopSplash.Area(Bounds.Size,splash.IsMessage))) return;

        if (blink)
        {
            string separator = CultureInfo.CurrentCulture.DateTimeFormat.TimeSeparator;
            if (separator.Length > 0)
            {
                // Clip the separator cells out after shaping; all digits keep one brush and layout.
                Geometry clip = new RectangleGeometry(new Rect(Bounds.Size));
                for (int index = value.IndexOf(separator, StringComparison.Ordinal); index >= 0;
                     index = value.IndexOf(separator, index + separator.Length, StringComparison.Ordinal))
                {
                    if (clockText.BuildHighlightGeometry(origin, index, separator.Length) is { } hidden)
                        clip = new CombinedGeometry(GeometryCombineMode.Exclude, clip, hidden);
                }
                using (context.PushGeometryClip(clip)) context.DrawText(clockText, origin);
                return;
            }
        }
        context.DrawText(clockText, origin);
    }
    double ProviderWidth(string provider, double size) { if (measuredProvider != provider || measuredTagSize != size) { measuredProvider = provider; measuredTagSize = size; measuredTagWidth = new FormattedText(provider, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Inter"), size, Brush("#ffffff")).Width; } return measuredTagWidth; }
    int lastCardTempo;
    string cardTempo="";
    string CardBpm(Track track){
        if(!OperatingSystem.IsWindows() || (!track.Playing && track.Title.Length>0))return "";
        double exact=PlaybackTempo.FromCider(track);
        int value=(int)Math.Round(exact);
        if(value==0){
            var frame=spectrum.Snapshot();
            if(frame.Age>=.5 || frame.BeatConfidence<.45 || spectrum.Analysis.Rms==0)return "";
            value=-(int)Math.Round(PlaybackTempo.Valid(frame.Bpm));
        }
        if(lastCardTempo!=value){
            lastCardTempo=value;
            cardTempo=value==0?"":(value<0?"≈":"")+Math.Abs(value)+" BPM";
        }
        return cardTempo;
    }
    void ProviderTag(DrawingContext c,string text,Rect bounds,double size,string bpm){
        if(bpm.Length>0){
            var area=new Rect(bounds.X,bounds.Bottom+2,bounds.Width,size*1.35);
            TagLabel(c,bpm,area,Math.Min(size,bounds.Width/5.6));
        }
        c.DrawRectangle(Brush("#22ffffff"),null,bounds,6,6);TagLabel(c,text,bounds,size);
    }
    void TagLabel(DrawingContext c,string text,Rect bounds,double size){var key=(text,size,false,Brush("#ffffff"));if(!textCache.TryGetValue(key,out var label)){label=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Inter"),size,key.Item4);textCache[key]=label;}using(c.PushClip(bounds))c.DrawText(label,new Point(bounds.X+(bounds.Width-label.Width)/2,bounds.Y+(bounds.Height-label.Height)/2));}
    void Card(DrawingContext c, double w, double h)
    {
        if(cardFillsBounds){CardFlexible(c,w,h);return;}CardLegacy(c,w,h,false);}
    void CardFlexible(DrawingContext c,double w,double h){
        if(w<16||h<16)return;var t=media.Current;var bpm=h>=42?CardBpm(t):"";double pad=Math.Max(3,h*.09),art=h*.53,font=Math.Max(7,h*.105),tagFont=Math.Max(6,h*.09),tagW=Math.Min(w*.3,Math.Max(bpm.Length>0?tagFont*5.6:0,ProviderWidth(t.Provider,tagFont)+14)),textX=pad+art+pad,textW=Math.Max(1,w-textX-pad-tagW-8);
        c.DrawRectangle(Brush("#ee1d2024"),new Pen(Brush("#55ffffff"),1),new Rect(0,0,w,h),h*.12,h*.12);UpdateArtwork(t);var imageRect=new Rect(pad,pad,art,art);if(cover!=null){using(c.PushClip(new RoundedRect(imageRect,art*.18)))DrawCover(c,cover,imageRect);}else{c.DrawRectangle(Brush("#554a3d50"),null,imageRect,art*.18,art*.18);Text(c,"♫",pad+art*.25,pad+art*.12,art,art*.5);}
        Text(c,t.Title.Length>0?t.Title:L10n.Text("Audio del sistema"),textX,pad,textW,Math.Max(8,h*.14),bold:true);Text(c,t.Artist,textX,pad+h*.18,textW,font,Brush("#ccffffff"));Text(c,t.Album,textX,pad+h*.34,bpm.Length>0?textW:Math.Max(1,w-textX-pad),font*.9,Brush("#99ffffff"));ProviderTag(c,t.Provider=="Audio del sistema"?L10n.Text(t.Provider):t.Provider,new Rect(w-pad-tagW,pad+art*.25,tagW,Math.Max(12,h*.18)),tagFont,bpm);
        double lineY=h*.76,lineW=Math.Max(1,w-pad*2),progress=t.Duration>0?Math.Clamp(t.Elapsed/t.Duration,0,1):0,lineH=Math.Max(2,h*.025);c.DrawRectangle(Brush("#44ffffff"),null,new Rect(pad,lineY,lineW,lineH),2,2);if(progress>0)c.DrawRectangle(settings.Gradient("accent").Brush(settings.Text("accent"),new Size(w,h)),null,new Rect(pad,lineY,lineW*progress,lineH),2,2);string Stamp(double a)=>$"{(int)Math.Max(0,a)/60}:{(int)Math.Max(0,a)%60:00}";Text(c,Stamp(t.Elapsed),pad,lineY+lineH+3,lineW/2,font,Brush("#99ffffff"));Text(c,t.Duration>0?"−"+Stamp(t.Duration-t.Elapsed):"—",pad+lineW/2,lineY+lineH+3,lineW/2,font,Brush("#99ffffff"),right:true);
    }
    void CardLegacy(DrawingContext c,double w,double h,bool local){
        var t = media.Current; var scale = settings.N("cardscale"); double width = Math.Min(850, Math.Max(260, w * .44)) * scale, height = Math.Max(130, h * .21) * scale, x = settings.TopCentered ? (w - width) / 2 : w * settings.N("cardX") / 100, y = settings.TopCentered ? h * settings.TopMargin / 100 : h - h * settings.N("cardY") / 100 - height, pad = Math.Max(12, w * .015 * scale), art = Math.Max(46, h * .10 * scale);if(local){x=0;y=0;} if(splash!=null&&new Rect(x,y,width,height).Intersects(DesktopSplash.Area(Bounds.Size,splash.IsMessage)))return; c.DrawRectangle(Brush("#ee1d2024"), new Pen(Brush("#55ffffff"), 1), new Rect(x, y, width, height), h * .033 * scale, h * .033 * scale);
        UpdateArtwork(t); var imageRect = new Rect(x + pad, y + pad, art, art); if (cover != null) { using (c.PushClip(new RoundedRect(imageRect, art * .2))) DrawCover(c, cover, imageRect); } else { c.DrawRectangle(Brush("#554a3d50"), null, imageRect, art * .2, art * .2); Text(c, "♫", imageRect.X + art * .3, imageRect.Y + art * .1, art, art * .5); }
        var bpm=CardBpm(t);double textX = x + pad + art + pad, gap = pad, tagWidth = Math.Min(width * .34, Math.Max(50, ProviderWidth(t.Provider, Math.Max(9, h * .016 * scale)) + 18)); Text(c, t.Title.Length > 0 ? t.Title : L10n.Text("Audio del sistema"), textX, y + pad, width - (textX - x) - tagWidth - pad * 2, Math.Max(13, h * .027 * scale), bold: true); Text(c, t.Artist.Length > 0 ? t.Artist : "WirePulse", textX, y + pad + h * .033 * scale, width - (textX - x) - tagWidth - pad * 2, Math.Max(11, h * .0225 * scale), Brush("#ccffffff")); Text(c, t.Album, textX, y + pad + h * .063 * scale, width - (textX - x) - pad - (bpm.Length>0?tagWidth+pad:0), Math.Max(10, h * .019 * scale), Brush("#99ffffff")); ProviderTag(c,t.Provider=="Audio del sistema"?L10n.Text(t.Provider):t.Provider,new Rect(x+width-pad-tagWidth,y+pad+art*.3,tagWidth,Math.Max(20,h*.028*scale)),Math.Max(9,h*.016*scale),bpm);
        double lineY = y + height - pad - Math.Max(13, h * .019 * scale) - 12, lineW = width - pad * 2; var progress = t.Duration > 0 ? t.Elapsed / t.Duration : 0; c.DrawRectangle(Brush("#44ffffff"), null, new Rect(x + pad, lineY, lineW, 4 * scale), 2, 2); if (progress > 0) c.DrawRectangle(settings.Gradient("accent").Brush(settings.Text("accent"),new Size(w,h)), null, new Rect(x + pad, lineY, lineW * progress, 4 * scale), 2, 2); string Stamp(double a) => $"{(int)Math.Max(0, a) / 60}:{(int)Math.Max(0, a) % 60:00}"; Text(c, Stamp(t.Elapsed), x + pad, lineY + 8, lineW / 2, Math.Max(10, h * .019 * scale), Brush("#99ffffff")); Text(c, t.Duration > 0 ? "−" + Stamp(t.Duration - t.Elapsed) : "—", x + pad + lineW / 2, lineY + 8, lineW / 2, Math.Max(10, h * .019 * scale), Brush("#99ffffff"), right:true);
    }
    static void DrawCover(DrawingContext c, Bitmap image, Rect rect) { var sz = image.Size; double f = Math.Max(rect.Width / sz.Width, rect.Height / sz.Height), sw = rect.Width / f, sh = rect.Height / f; c.DrawImage(image, new Rect((sz.Width - sw) / 2, (sz.Height - sh) / 2, sw, sh), rect); }
    void UpdateArtwork(Track track)
    {
        string key = string.Join('|', track.Provider, track.Title, track.Artist, track.Album, track.Artwork);
        if (key == artKey && ReferenceEquals(artBytes, track.ImageBytes) && (cover != null || artworkRequest != null || DateTime.UtcNow < retryAt)) return;
        artworkRequest?.Cancel(); artworkRequest=null;
        artKey = key; artBytes = track.ImageBytes; cover?.Dispose(); cover = null; retryAt = DateTime.UtcNow.AddSeconds(5);
        if (track.ImageBytes is { Length: > 0 }) { try { using var stream = new MemoryStream(track.ImageBytes); cover = Bitmap.DecodeToWidth(stream, 512); } catch { } return; }
        if (track.Artwork.Length == 0) return;
        var request = artworkRequest = new CancellationTokenSource();
        request.CancelAfter(TimeSpan.FromSeconds(8));
        _ = Task.Run(async () => { Bitmap? image = null; try { request.Token.ThrowIfCancellationRequested(); if (Uri.TryCreate(track.Artwork,UriKind.Absolute,out var url) && !url.IsUnc) {
            const int limit=20*1024*1024;
            if(url.IsFile&&url.Host.Length==0){
                string path=url.LocalPath;
                if(path.StartsWith(@"\\",StringComparison.Ordinal))return;
                if(OperatingSystem.IsWindows()&&new DriveInfo(Path.GetPathRoot(path)!).DriveType==DriveType.Network)return;
                using var input=File.OpenRead(path);
                if(input.Length<=limit){using var data=new MemoryStream();BoundedCopy.Copy(input,data,limit);data.Position=0;image=Bitmap.DecodeToWidth(data,512);}
            }else if(url.Scheme==Uri.UriSchemeHttps){
                var timeout=request;
                using var response=await Http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,timeout.Token);
                if(response.IsSuccessStatusCode&&response.Content.Headers.ContentLength is null or <=limit){
                    using var input=await response.Content.ReadAsStreamAsync(timeout.Token);
                    using var data=new MemoryStream();
                    await BoundedCopy.CopyAsync(input,data,limit,timeout.Token);
                    data.Position=0;image=Bitmap.DecodeToWidth(data,512);
                }
            }
        } } catch (OperationCanceledException) { }
        catch (Exception ex) { System.Diagnostics.Trace.WriteLine("Artwork: "+ex.GetType().Name); }
        finally {
            await Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() => {
                if (ReferenceEquals(artworkRequest,request)) {
                    artworkRequest=null;
                    if(!disposed && !request.IsCancellationRequested){cover=image;card.InvalidateVisual();}
                    else image?.Dispose();
                } else image?.Dispose();
                request.Dispose();
            });
        } });
    }
}
