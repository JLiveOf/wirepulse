using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace WirePulse.WindowsSettings;

sealed class RecoveryWindow : Window
{
 public RecoveryWindow(string payload)
 {
  var data = JsonSerializer.Deserialize<Dictionary<string, string>>(Encoding.UTF8.GetString(Convert.FromBase64String(payload)))!;
  Title = "WirePulse";
  AppWindow.Resize(new Windows.Graphics.SizeInt32(650, 540));
  var rows = new StackPanel { Spacing = 12, Margin = new Thickness(24) };
  var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14 };
  var face = new TextBlock { Text = "😟", FontFamily = new FontFamily("Segoe UI Emoji"), FontSize = 46 };
  header.Children.Add(face);
  header.Children.Add(new TextBlock { Text = data["title"], FontSize = 22, TextWrapping = TextWrapping.Wrap, MaxWidth = 480, VerticalAlignment = VerticalAlignment.Center });
  rows.Children.Add(header);
  TextBlock Text(string key) => new() { Text = data[key], TextWrapping = TextWrapping.Wrap };
  rows.Children.Add(Text("description"));
  rows.Children.Add(Text("summary"));
  var copy = new Button { Content = data.GetValueOrDefault("copy", "Copy technical details") };
  copy.Click += (_, _) => {
   var package = new DataPackage();
   package.SetText(data["summary"] + Environment.NewLine + data["record"]);
   Clipboard.SetContent(package);
  };
  var details=new StackPanel{Spacing=8,Children={Text("record"),copy}};
  if(data.TryGetValue("log",out var log)&&File.Exists(log)){
   var openLog=new Button{Content=data["openLog"]};
   openLog.Click+=(_,_)=>Process.Start(new ProcessStartInfo(log){UseShellExecute=true});
   details.Children.Add(openLog);
  }
  rows.Children.Add(new Expander { Header = data["details"], Content = details, HorizontalAlignment = HorizontalAlignment.Stretch });
  rows.Children.Add(Text("privacy"));
  var report = new Button { Content = data["report"] };
  var logo=Path.Combine(AppContext.BaseDirectory,"..","Assets","support-github.png");
  if(File.Exists(logo))report.Content=new StackPanel { Orientation=Orientation.Horizontal,Spacing=8,Children={
   new Image { Width=16,Height=16,Source=new BitmapImage(new Uri(Path.GetFullPath(logo))) },Text("report")
  }};
  report.Click += (_, _) => Process.Start(new ProcessStartInfo(data["url"]) { UseShellExecute = true });
  rows.Children.Add(report);
  var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
  foreach (var (key, result) in new[] { ("close", 12), ("safe", 11), ("restart", 10) })
  {
   var button = new Button { Content = data[key] };
   button.Click += (_, _) => Environment.Exit(result);
   actions.Children.Add(button);
  }
  rows.Children.Add(actions);
  Closed += (_, _) => Environment.Exit(12);
  Content = new ScrollViewer { Content = rows };
 }
}
