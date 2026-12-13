using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Text;
using System.Text.Json;

namespace WirePulse.WindowsSettings;

sealed partial class SettingsWindow
{
    Window? legalWindow;
    sealed record Document(string es, string en, string language, string body)
    {
        public override string ToString() => L10n.Language == "es" ? es : en;
    }

    async void ShowLegal()
    {
        if (legalWindow != null) { legalWindow.Activate(); return; }
        var window = legalWindow = new Window { Title = L10n.Text("Privacidad y licencias") + " · WirePulse" };
        window.AppWindow.Resize(new Windows.Graphics.SizeInt32(980, 710));
        window.Closed += (_, _) => legalWindow = null;
        var grid = new Grid { Padding = new Thickness(18), ColumnSpacing = 24 };
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(2, GridUnitType.Star) });
        var nav = new Grid { RowSpacing = 12 };
        nav.RowDefinitions.Add(new() { Height = GridLength.Auto });
        nav.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        nav.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var filter = new TextBox { PlaceholderText = L10n.Text("Buscar documento") };
        var list = new ListView();
        var folder = Button("Abrir archivos originales", () => _ = Apply(Command("open-legal")));
        Grid.SetRow(list, 1); Grid.SetRow(folder, 2);
        nav.Children.Add(filter); nav.Children.Add(list); nav.Children.Add(folder);
        var page = new StackPanel { Spacing = 16, Margin = new Thickness(0, 6, 16, 20) };
        var title = new TextBlock { FontSize = 23, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        var body = new TextBlock { FontSize = 15, LineHeight = 23, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        page.Children.Add(title); page.Children.Add(body);
        var scroll = new ScrollViewer { Content = page, HorizontalScrollMode = ScrollMode.Disabled };
        Grid.SetColumn(scroll, 1); grid.Children.Add(nav); grid.Children.Add(scroll);
        window.Content = grid;
        window.Activate();
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "..", "Legal", "reader.json");
            var docs = await Task.Run(() => JsonSerializer.Deserialize<Document[]>(File.ReadAllText(path))!
                .Where(d => d.language == "" || d.language == L10n.Language).ToArray());
            if (legalWindow != window) return;
            Document[] visible = [];
            list.SelectionChanged += (_, _) => {
                int index = list.SelectedIndex;
                var doc = index >= 0 && index < visible.Length ? visible[index] : null;
                title.Text = doc?.ToString() ?? "";
                body.Text = doc?.body ?? "";
                scroll.ChangeView(null, 0, null, true);
            };
            void RefreshList()
            {
                visible = docs.Where(d => d.ToString().Contains(filter.Text, StringComparison.OrdinalIgnoreCase)).ToArray();
                list.ItemsSource = visible.Select(d => d.ToString()).ToArray();
                if (list.Items.Count > 0) list.SelectedIndex = 0;
            }
            filter.TextChanged += (_, _) => RefreshList();
            RefreshList();
        }
        catch (Exception) { if (legalWindow == window) body.Text = L10n.Text("No se pudo leer la documentación."); }
    }

    static string ReadTail()
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WirePulse", "session.log");
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var offset = Math.Max(0, file.Length - 16384);
        file.Position = offset;
        using var reader = new StreamReader(file, Encoding.UTF8);
        if (offset > 0) reader.ReadLine();
        return reader.ReadToEnd().TrimEnd();
    }

    static Expander LiveLog()
    {
        var text = new TextBlock { IsTextSelectionEnabled = true, FontFamily = new FontFamily("Consolas"),
            FontSize = 12, TextWrapping = TextWrapping.Wrap };
        var view = new ScrollViewer { Height = 210, Content = text };
        var panel = new Expander { Header = L10n.Text("Registro en directo"), Content = view,
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch };
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        bool reading = false;
        async void Refresh()
        {
            if (reading || !panel.IsExpanded || !panel.IsLoaded) return;
            reading = true;
            try
            {
                string value;
                try { value = await Task.Run(ReadTail); }
                catch (Exception) { value = ""; }
                if (!panel.IsExpanded || !panel.IsLoaded) return;
                if (value.Length == 0) value = L10n.Text("Esperando registros…");
                if (value == text.Text || text.SelectedText.Length != 0) return;
                bool follow = view.ScrollableHeight - view.VerticalOffset < 4;
                text.Text = value;
                if (follow) { view.UpdateLayout(); view.ChangeView(null, view.ScrollableHeight, null, true); }
            }
            finally { reading = false; }
        }
        timer.Tick += (_, _) => Refresh();
        panel.Expanding += (_, _) => { timer.Start(); panel.DispatcherQueue.TryEnqueue(Refresh); };
        panel.Collapsed += (_, _) => timer.Stop();
        panel.Unloaded += (_, _) => timer.Stop();
        panel.Loaded += (_, _) => { if (panel.IsExpanded) timer.Start(); };
        return panel;
    }
}
