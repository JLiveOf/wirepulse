using SkiaSharp;
namespace WirePulse;

internal static class GifPreview {
 internal static void Create(string folder,int width,int height){
  var files=Directory.GetFiles(folder,"*.jpg").Order().ToArray();
  using var b=new BinaryWriter(File.Create(Path.Combine(folder,"preview.gif")));
  b.Write("GIF89a"u8);b.Write((ushort)width);b.Write((ushort)height);b.Write((byte)112);b.Write((ushort)0);
  b.Write(new byte[]{33,255,11});b.Write("NETSCAPE2.0"u8);b.Write(new byte[]{3,1,0,0,0});
  int Time(int index)=>index==files.Length?300:int.Parse(Path.GetFileNameWithoutExtension(files[index]))/10;
  for(int frame=0;frame<files.Length;frame++){
   using var image=SKBitmap.Decode(files[frame]);
   var pixels=image.Pixels;
   var histogram=new int[32768];
   static int Key(SKColor c)=>(c.Red>>3)<<10|(c.Green>>3)<<5|(c.Blue>>3);
   foreach(var c in pixels)histogram[Key(c)]++;
   var palette=new List<SKColor>();
   for(int i=0;i<64;i++)palette.Add(new((byte)((i>>4)*85),(byte)(((i>>2)&3)*85),(byte)((i&3)*85)));
   foreach(int k in Enumerable.Range(0,32768).OrderByDescending(i=>histogram[i]).Take(192))
    palette.Add(new((byte)((k>>10)*8+4),(byte)(((k>>5)&31)*8+4),(byte)((k&31)*8+4)));
   b.Write(new byte[]{33,249,4,0});b.Write((ushort)Math.Max(1,Time(frame+1)-Time(frame)));b.Write((ushort)0);
   b.Write((byte)44);b.Write(0);b.Write((ushort)width);b.Write((ushort)height);b.Write((byte)135);
   foreach(var color in palette){b.Write(color.Red);b.Write(color.Green);b.Write(color.Blue);}
   b.Write((byte)8);
   Array.Fill(histogram,-1);
   var block=new byte[255];int n=0,buffer=0,bits=0;
   void Emit(int code){
    buffer|=code<<bits;bits+=9;
    while(bits>=8){
     block[n++]=(byte)buffer;buffer>>=8;bits-=8;
     if(n==255){b.Write((byte)n);b.Write(block);n=0;}
    }
   }
   var table=new Dictionary<int,int>(256);
   int prefix=-1;Emit(256);
   foreach(var c in pixels){
    int k=Key(c),index=histogram[k];
    if(index<0){
     int best=int.MaxValue;
     for(int j=0;j<256;j++){
      var p=palette[j];int r=p.Red-c.Red,g=p.Green-c.Green,blue=p.Blue-c.Blue;
      int d=r*r+g*g+blue*blue;
      if(d<best){best=d;index=j;}
     }
     histogram[k]=index;
    }
    if(prefix<0){prefix=index;continue;}
    int key=(prefix<<8)|index;
    if(table.TryGetValue(key,out var code)){prefix=code;continue;}
    Emit(prefix);
    if(table.Count==250){Emit(256);table.Clear();}
    else table[key]=258+table.Count;
    prefix=index;
   }
   Emit(prefix);Emit(257);
   if(bits>0)block[n++]=(byte)buffer;
   if(n!=0){b.Write((byte)n);b.Write(block,0,n);}b.Write((byte)0);
  }
  b.Write((byte)59);
 }
}