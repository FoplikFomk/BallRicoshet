using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace BallRicoshet.UI.Battle;

/// <summary>Редактор карты. ЛКМ — рисовать выбранной кистью, ПКМ — стереть. Рамка 2 клетки защищена.</summary>
public sealed class MapEditorWindow : Window
{
    private const int Cols = BattleWorld.Cols, Rows = BattleWorld.Rows, Px = 20;
    private const string DevDir = @"C:\Users\timoh\Desktop\BallRicoshet\BallRicoshet.Core\assets\maps\";
    private readonly TextBox _id = new() { Text = "duel1", Width = 110 };
    private readonly TextBox _name = new() { Text = "Новая карта", Width = 170 };
    private string FilePath => Path.Combine(DevDir, _id.Text!.Trim() + ".map");

    private readonly char[,] _g = new char[Cols, Rows];
    private char _brush = '#';
    private bool _mirror = true;
    private readonly GridView _view;
    private readonly TextBlock _status = new()
    {
        Foreground = Brushes.White,
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(12, 0)
    };

    public MapEditorWindow()
    {
        Title = "Редактор карты";
        Width = Cols * Px + 20;
        Height = Rows * Px + 90;
        Background = new SolidColorBrush(Color.FromRgb(12, 14, 20));

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(6) };
        foreach (var (ch, name) in new[]
        {
            ('#', "Стена"), ('.', "Пол"), ('~', "Вода"), ('b', "Куст"),
            ('P', "Спавн игрока"), ('E', "Спавн бота"), ('n', "Малый NPC"), ('N', "Большой NPC"),
        })
        {
            var c = ch; var n = name;
            var btn = new Button { Content = name };
            btn.Click += (_, _) => { _brush = c; _status.Text = $"Кисть: {n}"; };
            bar.Children.Add(btn);
        }

        var mir = new CheckBox { Content = "Зеркало", IsChecked = true, Foreground = Brushes.White };
        mir.IsCheckedChanged += (_, _) => _mirror = mir.IsChecked == true;
        bar.Children.Add(mir);

        var save = new Button { Content = "Сохранить" };
        save.Click += (_, _) => Save();
        var load = new Button { Content = "Загрузить" };
        load.Click += (_, _) => { Load(); _view.InvalidateVisual(); };
        var clear = new Button { Content = "Очистить" };
        clear.Click += (_, _) => { Fill(ArenaMap.DefaultLines()); _view.InvalidateVisual(); };
        bar.Children.Add(save); bar.Children.Add(load); bar.Children.Add(clear);
        bar.Children.Add(new TextBlock { Text = "Файл:", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
        bar.Children.Add(_id);
        bar.Children.Add(new TextBlock { Text = "Название:", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
        bar.Children.Add(_name);
        bar.Children.Add(_status);

        _view = new GridView(this);
        var root = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        root.Children.Add(bar);
        root.Children.Add(_view);
        Content = root;

        Load();
        _status.Text = "Кисть: Стена";
    }

    private void Fill(string[] lines)
    {
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
                _g[x, y] = y < lines.Length && x < lines[y].Length ? lines[y][x] : '.';
    }
    private void Load()
    {
        string id = _id.Text!.Trim();
        var raw = File.Exists(FilePath) ? File.ReadAllLines(FilePath) : ArenaMap.ReadRaw(id);
        Fill(ArenaMap.ParseGrid(raw, out var nm));
        _name.Text = nm ?? id;
        _status.Text = "Загружено: " + id;
    }

    private void Save()
    {
        string id = _id.Text!.Trim();
        bool okId = id.Length > 0;
        foreach (char ch in id) if (!(char.IsAsciiLetterOrDigit(ch) || ch == '_')) okId = false;
        if (!okId) { _status.Text = "Файл: только латиница, цифры, _"; return; }

        bool p = false, e = false;
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Cols; x++)
            {
                if (_g[x, y] == 'P') p = true;
                if (_g[x, y] == 'E') e = true;
            }
        if (!p || !e) { _status.Text = "Нужны спавны игрока (P) и бота (E)!"; return; }

        var lines = new string[Rows + 1];
        lines[0] = "@name=" + _name.Text!.Trim();
        for (int y = 0; y < Rows; y++)
        {
            var row = new char[Cols];
            for (int x = 0; x < Cols; x++) row[x] = _g[x, y];
            lines[y + 1] = new string(row);
        }
        Directory.CreateDirectory(DevDir);
        File.WriteAllLines(FilePath, lines);
        _status.Text = $"Сохранено: {id}. Пересобери игру.";
    }

    private void Set(int x, int y, char ch)
    {
        if (ch == 'P' || ch == 'E')
            for (int j = 0; j < Rows; j++)
                for (int i = 0; i < Cols; i++)
                    if (_g[i, j] == ch) _g[i, j] = '.';
        _g[x, y] = ch;
    }

    private void Paint(int x, int y, char ch)
    {
        if (x < 2 || y < 2 || x >= Cols - 2 || y >= Rows - 2) return;
        Set(x, y, ch);
        if (_mirror)
        {
            int mx = Cols - 1 - x;
            char mc = ch == 'P' ? 'E' : ch == 'E' ? 'P' : ch;
            if (mx != x) Set(mx, y, mc);
        }
    }

    private static readonly SolidColorBrush BFloor = new(Color.FromRgb(18, 22, 31));
    private static readonly SolidColorBrush BWall = new(Color.FromRgb(62, 72, 98));
    private static readonly SolidColorBrush BWater = new(Color.FromRgb(40, 110, 190));
    private static readonly SolidColorBrush BBush = new(Color.FromRgb(50, 150, 70));
    private static readonly SolidColorBrush BP = new(Color.FromRgb(90, 200, 255));
    private static readonly SolidColorBrush BE = new(Color.FromRgb(255, 90, 100));
    private static readonly SolidColorBrush BSmall = new(Color.FromRgb(230, 170, 60));
    private static readonly SolidColorBrush BBig = new(Color.FromRgb(200, 80, 200));
    private static readonly Pen GridPen = new(new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), 1);
    private static readonly Typeface Face = new(FontFamily.Default, FontStyle.Normal, FontWeight.Bold);

    private sealed class GridView : Control
    {
        private readonly MapEditorWindow _w;
        private int _lx = -1, _ly = -1;

        public GridView(MapEditorWindow w)
        {
            _w = w;
            Width = Cols * Px;
            Height = Rows * Px;
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            _lx = _ly = -1;
            Act(e);
            e.Pointer.Capture(this);
        }

        protected override void OnPointerMoved(PointerEventArgs e)
        {
            var pr = e.GetCurrentPoint(this).Properties;
            if (pr.IsLeftButtonPressed || pr.IsRightButtonPressed) Act(e);
        }

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            _lx = _ly = -1;
            e.Pointer.Capture(null);
        }

        private void Act(PointerEventArgs e)
        {
            var pt = e.GetCurrentPoint(this);
            int x = (int)(pt.Position.X / Px), y = (int)(pt.Position.Y / Px);
            char ch = pt.Properties.IsRightButtonPressed ? '.' : _w._brush;
            if (_lx < 0) { _lx = x; _ly = y; }
            int steps = Math.Max(Math.Abs(x - _lx), Math.Abs(y - _ly));
            for (int i = 1; i <= Math.Max(1, steps); i++)
            {
                int cx = steps == 0 ? x : _lx + (int)Math.Round((x - _lx) * (double)i / steps);
                int cy = steps == 0 ? y : _ly + (int)Math.Round((y - _ly) * (double)i / steps);
                if (cx >= 0 && cy >= 0 && cx < Cols && cy < Rows) _w.Paint(cx, cy, ch);
            }
            _lx = x; _ly = y;
            InvalidateVisual();
        }

        public override void Render(DrawingContext ctx)
        {
            ctx.DrawRectangle(BFloor, null, new Rect(0, 0, Cols * Px, Rows * Px));
            for (int y = 0; y < Rows; y++)
                for (int x = 0; x < Cols; x++)
                {
                    char c = _w._g[x, y];
                    if (c == '.') continue;
                    var br = c switch
                    {
                        '#' => BWall,
                        '~' => BWater,
                        'b' => BBush,
                        'P' => BP,
                        'E' => BE,
                        'n' => BSmall,
                        'N' => BBig,
                        _ => BFloor
                    };
                    ctx.DrawRectangle(br, null, new Rect(x * Px, y * Px, Px, Px));
                    if (c == 'P' || c == 'E' || c == 'n' || c == 'N')
                    {
                        var ft = new FormattedText(c.ToString(), System.Globalization.CultureInfo.InvariantCulture,
                            FlowDirection.LeftToRight, Face, 14, Brushes.Black);
                        ctx.DrawText(ft, new Point(x * Px + (Px - ft.Width) / 2, y * Px + (Px - ft.Height) / 2));
                    }
                }
            for (int x = 0; x <= Cols; x++) ctx.DrawLine(GridPen, new Point(x * Px, 0), new Point(x * Px, Rows * Px));
            for (int y = 0; y <= Rows; y++) ctx.DrawLine(GridPen, new Point(0, y * Px), new Point(Cols * Px, y * Px));
        }
    }
}